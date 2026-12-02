using System.Collections;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Slots;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// What the three role tools do (spec A): <see cref="StartAsync"/> makes a job and launches its detached runner; <see cref="StatusAsync"/> reads it (and, on the way, closes a dead runner's job as
/// <c>lost</c> and notices a stall); <see cref="CancelAsync"/> stops it. Every answer is the JSON string the tool returns; every refusal is <c>{"error": ...}</c>.
/// </summary>
/// <remarks>
/// <para><b>Starting is fast and does not wait.</b> The job is made, its environment written, the runner launched (about 15 ms by <c>systemd-run</c>) and the answer returned — it never waits for the
/// runner to start, so <c>start_role</c> answers in well under the two seconds the spec allows, and the server does not track the runner as a child: it owns its CLI child and the lease.</para>
/// <para><b>Never queued.</b> At the cap (<c>COAI_ROLE_JOBS_MAX</c>, 3, and 2 on WSL) a start is REFUSED, naming the live jobs. The count is taken under a lock file together with the creation of
/// the job, so two starts at the cap cannot both pass; and a job whose runner is dead is closed as lost first, so a crashed runner never holds a slot. <b>The cap counts the live jobs of every role but <c>coder</c> and <c>work</c></b> (epoch 3 E5): a coder is admitted by a heavy slot and its
/// RAM reservation, looked at first (<see cref="HeavyRoles.LookAsync"/>) and taken by its runner.</para>
/// <para><b>A role without a descriptor is refused</b> before any folder is made (<see cref="RoleDescriptors"/>).</para>
/// </remarks>
internal sealed class RoleJobService(string dataDir, Func<string, string?> settings, Serilog.ILogger log, Func<ServerNotice, bool> notice)
{
    /// <summary>The longest <c>role_status</c> may wait for a job to end — the spec's 0 to 50 seconds, inside a tool call's patience.</summary>
    public const int MostWaitSeconds = 50;

    /// <summary>How often a waiting <c>role_status</c> looks again.</summary>
    internal static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(500);

    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    internal IReadOnlyList<RoleDescriptor> Descriptors { get; init; } = RoleDescriptors.Shipped;

    internal DetachedLauncher Launcher { get; init; } = new(new ProcessLauncher());

    /// <summary>How to start this binary again; a test points it at the built binary.</summary>
    internal (string Executable, IReadOnlyList<string> Prefix) Runner { get; init; } = LocalRuntime.SelfInvocation();

    internal TimeSpan CancelGrace { get; init; } = RoleJobLimits.CancelGrace;

    internal bool OnWsl { get; init; } = RoleJobSettings.OnWsl;

    /// <summary>The reading of <c>MemAvailable</c> the start's look at the heavy slots uses (epoch 3 E5): the host's own; a test hands a fake.</summary>
    internal MemInfo SlotMemory { get; init; } = MemInfo.Current;

    /// <summary>The vendors a coder start may route to (epoch 3 E3 s8 t1): the product's set, or one a test injects with its own table.</summary>
    internal CoaiMcp.Runners.Consultation.CoderVendorSet CoderSet { get; init; } = CoaiMcp.Runners.Consultation.CoderVendors.Shipped;

    /// <summary>The process environment the runner's <c>env.json</c> is taken from.</summary>
    internal IDictionary EnvironmentSource { get; init; } = Environment.GetEnvironmentVariables();

    /// <summary>The review sessions a coder's start reads the plan it is started under from; the server hands over its own store, a bare service reads the data directory's.</summary>
    internal SessionStore? Sessions { get; init; }

    private RoleJobStore Store() => new(dataDir, Clock, log, RoleJobProjection.For(dataDir, log));

    private RoleJobKeeper Keeper(RoleJobStore store) => new(store, notice, log);

    public Task<string> StartAsync(string role, string repoPath, string? taskFile, string? brief, string? model, int? timeoutMinutes, string? workItem, CancellationToken ct = default) =>
        StartAsync(role, repoPath, taskFile, brief, model, timeoutMinutes, workItem, null, ct);

    /// <param name="baseSha">The commit a coder's worktree starts at (a full 40-character id); empty or null for the HEAD of <paramref name="repoPath"/> at this call. A role other than the coder has no base and refuses one (<see cref="CoderBase"/>).</param>
    public Task<string> StartAsync(string role, string repoPath, string? taskFile, string? brief, string? model, int? timeoutMinutes, string? workItem, string? baseSha, CancellationToken ct = default) =>
        StartCoreAsync(role, repoPath, taskFile, brief, model, timeoutMinutes, workItem, baseSha, null, null, ct);

    /// <summary>
    /// The start road of a job whose id the CALLER chose (epoch 3 E5 s5 t3): the loop of a run writes the id of a child job into the run's record BEFORE it starts the job, so a process that dies between the two leaves a record that names the job. The id is of the strict shape (<see cref="RoleJobIds"/>) and its
    /// folder is not there yet; the road is the same one as <see cref="StartAsync(string, string, string?, string?, string?, int?, string?, string?, CancellationToken)"/>.
    /// </summary>
    internal Task<string> StartWithIdAsync(string role, string repoPath, string? taskFile, string? brief, string? model, int? timeoutMinutes, string? workItem, string? baseSha, string jobId, CancellationToken ct = default) =>
        StartCoreAsync(role, repoPath, taskFile, brief, model, timeoutMinutes, workItem, baseSha, jobId, null, ct);

    /// <summary>
    /// The start of a RUN (role <c>work</c>), made only by <c>start_work</c> (<see cref="Work.WorkService"/>): the same road, with the id the claim of the branch was written for, and <paramref name="prepare"/> called with the job's folder after the job is made and before its runner is launched (it writes <c>work/run.json</c>).
    /// </summary>
    internal Task<string> StartWorkAsync(string repoPath, string scopeFile, int? timeoutMinutes, string jobId, Action<RoleJobFolder> prepare, CancellationToken ct = default) =>
        StartCoreAsync(RoleDescriptors.Work, repoPath, scopeFile, null, null, timeoutMinutes, null, null, jobId, prepare, ct);

    private async Task<string> StartCoreAsync(string role, string repoPath, string? taskFile, string? brief, string? model, int? timeoutMinutes, string? workItem, string? baseSha, string? jobId, Action<RoleJobFolder>? prepare, CancellationToken ct)
    {
        if (role == RoleDescriptors.Work && prepare is null)
        {
            return RoleJobAnswers.Refused("the role work is not started by start_role: it is started by start_work(repoPath, scopeFile, maxParallel?, timeoutMinutes?), which checks the request, takes the claim of the integration branch and then makes the job");
        }

        if (jobId is not null && (!RoleJobIds.IsValid(jobId) || Store().FolderOf(jobId) is { Exists: true }))
        {
            return RoleJobAnswers.Refused($"the job id '{jobId}' is not the id of a job that can be made: it is not of the strict shape, or its folder is there already");
        }

        var (checkedRequest, refusal) = Checked(role, repoPath, taskFile, brief, model, timeoutMinutes, workItem);
        if (refusal.Length > 0)
        {
            return RoleJobAnswers.Refused(refusal);
        }

        var (request, baseRefusal) = await CoderBase.SettledAsync(checkedRequest, baseSha, ct);
        if (baseRefusal.Length > 0)
        {
            return RoleJobAnswers.Refused(baseRefusal);
        }

        var read = RoleJobSettings.Read(settings, OnWsl);
        if (read.Settings is not { } config)
        {
            return RoleJobAnswers.Refused(read.Refusal);
        }

        // The router first, before anything is made: a role whose list is empty, or a model the task may not take, is refused here with the setting that fixes it — no folder, no runner.
        var (plan, routeRefusal) = RoleRouting.Plan(RoleDescriptors.Find(Descriptors, role)!, request, settings, CoderSet);
        if (plan is null)
        {
            return RoleJobAnswers.Refused(routeRefusal);
        }

        // The claude key pool, before any folder is made and without waiting (KEY_POOL_SPEC.md sections 5 and 6): a route of claude models only is refused when the pool is empty (and the device switch not set) or no key can be used now; a route with another vendor starts.
        if (RoleKeyRoad.For(dataDir, Clock, notice, settings).StartRefusal([.. plan.Route.Select(RoleRoute.Parse).OfType<CoaiMcp.Core.Roles.ModelRef>()]) is { Length: > 0 } noKey)
        {
            return RoleJobAnswers.Refused(noKey);
        }

        // A coder looks at the heavy slots first, before any folder is made and without taking one (epoch 3 E5 section C): no free slot, or no memory for it, is a refusal that names the holders. The runner takes the slot for real.
        if (HeavyRoles.HoldsASlot(request.Role) && await HeavyRoles.LookAsync(settings, OnWsl, SlotMemory, Clock, request.RepoPath, request.BaseSha, ct) is { Length: > 0 } noRoom)
        {
            return RoleJobAnswers.Refused(noRoom);
        }

        var store = Store();
        var keeper = Keeper(store);
        await keeper.SweepAsync(ct);
        RoleJobRetention.Apply(store, log, settings);
        var link = request.Role == RoleDescriptors.Coder ? await CoderPlanBinding.CaptureAsync(Sessions ?? new SessionStore(dataDir), request, ct) : null;

        return await MadeAsync(store, request with { JobId = jobId ?? string.Empty }, plan, link, config, prepare, ct);
    }

    private async Task<string> MadeAsync(RoleJobStore store, RoleJobRequest request, RoleJobPlan plan, CoderPlanLink? link, RoleJobSettings config, Action<RoleJobFolder>? prepare, CancellationToken ct)
    {
        Directory.CreateDirectory(store.JobsRoot);
        using var capLock = await CapLockAsync(store.JobsRoot, ct);
        if (capLock is null)
        {
            return RoleJobAnswers.Refused("another role start is in progress on this data directory; try again in a moment");
        }

        if (HeavyRoles.CountsForTheCap(request.Role) && LiveJobs(store) is { Count: > 0 } live && live.Count >= config.MaxLiveJobs)
        {
            return RoleJobAnswers.Refused(
                $"{live.Count} role jobs are already running here and the cap is {config.MaxLiveJobs} ({RoleJobSettings.JobsMaxKey}); the cap counts the live jobs of every role but coder and work, which hold a heavy slot instead; a start is refused, never queued. Running: {string.Join(", ", live)}. "
                + "Wait for one to end, or stop one with role_cancel.");
        }

        var made = request with { JobId = request.JobId.Length > 0 ? request.JobId : RoleJobIds.New(Clock) };
        var job = store.Create(made, plan, link);
        if (prepare is not null && Prepared(store, job, prepare) is { Length: > 0 } notPrepared)
        {
            return RoleJobAnswers.Refused(notPrepared, job.JobId);
        }

        store.FolderOf(made.JobId)!.WriteEnvironment(RoleRunEnvironment.Capture(EnvironmentSource));

        return await LaunchedAsync(store, job, config, ct);
    }

    /// <summary>Calls what the start of a run prepares in the job's folder; a failure closes the job (it was never launched) and answers the sentence.</summary>
    private string Prepared(RoleJobStore store, RoleJobRecord job, Action<RoleJobFolder> prepare)
    {
        try
        {
            prepare(store.FolderOf(job.JobId)!);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            var now = Clock.GetUtcNow().UtcDateTime;
            store.Change(job.JobId, current => current with { State = RoleJobStates.Failed, Stop = "launch-failed", Reason = "the files of the run could not be written", EndedUtc = now });

            return $"the files of the run could not be written: {e.GetType().Name}: {e.Message}";
        }
    }

    private async Task<string> LaunchedAsync(RoleJobStore store, RoleJobRecord job, RoleJobSettings config, CancellationToken ct)
    {
        var folder = store.FolderOf(job.JobId)!;
        var spec = new DetachSpec(
            Runner.Executable,
            [.. Runner.Prefix, .. RoleRunMode.ArgumentsFor(job.JobId, dataDir)],
            folder.Location,
            RoleJobIds.UnitOf(job.JobId),
            config.MemoryMegabytes);
        var launched = await Launcher.StartAsync(spec, config.Launcher, ct);
        if (launched.Started)
        {
            var recorded = store.Change(job.JobId, current => current with { Launcher = launched.Launcher });

            return RoleJobAnswers.Started(recorded is RoleJobWrite.Written written ? written.Job : job with { Launcher = launched.Launcher });
        }

        RoleJobFolder.DeleteQuietly(folder.EnvFile);
        var now = Clock.GetUtcNow().UtcDateTime;
        store.Change(job.JobId, current => current with { State = RoleJobStates.Failed, Stop = "launch-failed", Reason = launched.Detail, EndedUtc = now });

        return RoleJobAnswers.Refused($"the runner could not be started: {launched.Detail}", job.JobId);
    }

    /// <summary>The ids of the jobs that are not over and that count against the cap — every role but <c>coder</c> and <c>work</c> — after a sweep closed the dead ones. Called under the cap lock.</summary>
    private static List<string> LiveJobs(RoleJobStore store) =>
        [.. store.JobIds().Where(id => store.Read(id) is { Terminal: false } job && HeavyRoles.CountsForTheCap(job.Role))];

    /// <summary>The lock that makes "count the live jobs, then make one" a single step, held open exclusively like every lock here; null when it could not be had.</summary>
    private async Task<FileStream?> CapLockAsync(string jobsRoot, CancellationToken ct)
    {
        var file = Path.Combine(Path.GetDirectoryName(jobsRoot)!, "cap.lock");
        var until = Clock.GetTimestamp() + (2 * Clock.TimestampFrequency);
        while (true)
        {
            if (HeldFile.TryHold(file) is { } held)
            {
                return held;
            }

            if (Clock.GetTimestamp() >= until)
            {
                return null;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), Clock, ct);
        }
    }

    private (RoleJobRequest Request, string Refusal) Checked(string role, string repoPath, string? taskFile, string? brief, string? model, int? timeoutMinutes, string? workItem)
    {
        var none = new RoleJobRequest();
        if (RoleDescriptors.Find(Descriptors, role) is null)
        {
            return (none, $"role '{role}' has no descriptor in this build, so it cannot be started. Roles that can be started: {string.Join(", ", Descriptors.Select(descriptor => descriptor.Role))}");
        }

        if (string.IsNullOrWhiteSpace(repoPath) || !Directory.Exists(repoPath))
        {
            return (none, $"repoPath '{repoPath}' is not a folder on this machine");
        }

        var (file, fileRefusal) = RoleRequestChecks.RelativeFile(taskFile, "taskFile");
        var text = brief ?? string.Empty;
        var inputRefusal = fileRefusal.Length > 0 ? fileRefusal : RoleRequestChecks.InputRefusal(RoleDescriptors.Find(Descriptors, role)!, file, text);
        if (inputRefusal.Length > 0)
        {
            return (none, inputRefusal);
        }

        var (request, bounded) = Bounded(none with { Role = role, RepoPath = Path.GetFullPath(repoPath), TaskFile = file, Brief = text }, model, timeoutMinutes, workItem);

        // The role's own look at the request, before the router and before any folder: the BA refuses an epic that already has a story.
        return bounded.Length == 0 && RoleDescriptors.Find(Descriptors, role)!.Check?.Invoke(request) is { Length: > 0 } unfit ? (none, unfit) : (request, bounded);
    }

    private static (RoleJobRequest Request, string Refusal) Bounded(RoleJobRequest request, string? model, int? timeoutMinutes, string? workItem)
    {
        var minutes = timeoutMinutes ?? RoleJobLimits.DefaultTimeoutOf(request.Role);
        if (minutes is < 1 or > RoleRequestChecks.MostTimeoutMinutes)
        {
            return (request, $"timeoutMinutes must be from 1 to {RoleRequestChecks.MostTimeoutMinutes} (the default is {RoleJobLimits.DefaultTimeoutOf(request.Role)})");
        }

        if (RoleRequestChecks.ModelRefusal(model) is { Length: > 0 } modelRefusal)
        {
            return (request, modelRefusal);
        }

        var (item, itemRefusal) = WorkItems.Check(workItem);

        return itemRefusal.Length > 0
            ? (request, itemRefusal)
            : (request with { Model = model ?? string.Empty, TimeoutMinutes = minutes, WorkItem = item }, string.Empty);
    }

    public async Task<string> StatusAsync(string jobId, int maxSeconds = 0, CancellationToken ct = default)
    {
        if (maxSeconds is < 0 or > MostWaitSeconds)
        {
            return RoleJobAnswers.Refused($"maxSeconds must be from 0 to {MostWaitSeconds}");
        }

        if (!RoleJobIds.IsValid(jobId))
        {
            return RoleJobAnswers.Refused($"'{jobId}' is not a role job id");
        }

        var store = Store();
        var keeper = Keeper(store);
        var until = Clock.GetTimestamp() + (maxSeconds * Clock.TimestampFrequency);
        while (true)
        {
            if (await keeper.InspectAsync(jobId, ct) is not { } seen)
            {
                return RoleJobAnswers.Refused($"there is no role job '{jobId}' on this data directory (a finished job's folder is removed after 30 days)");
            }

            if (seen.Job.Terminal || Clock.GetTimestamp() >= until)
            {
                return RoleJobAnswers.Status(seen, store.FolderOf(jobId)!.ReadResult());
            }

            await Task.Delay(LookEvery, Clock, ct);
        }
    }

    public async Task<string> CancelAsync(string jobId, CancellationToken ct = default)
    {
        if (!RoleJobIds.IsValid(jobId))
        {
            return RoleJobAnswers.Refused($"'{jobId}' is not a role job id");
        }

        var store = Store();
        var before = store.Read(jobId);
        if (before is null)
        {
            return RoleJobAnswers.Refused($"there is no role job '{jobId}' on this data directory");
        }

        var after = await Keeper(store).CancelAsync(jobId, CancelGrace, ct) ?? store.Read(jobId) ?? before;

        return RoleJobAnswers.Cancelled(after, before.Terminal);
    }

    /// <summary>The start-up sweep: every job that is not over gets one look (a dead runner's is closed as lost, its child stopped), then the retention runs.</summary>
    public async Task SweepAsync(CancellationToken ct = default)
    {
        var store = Store();
        await Keeper(store).SweepAsync(ct);
        RoleJobRetention.Apply(store, log, settings);
        SweepBaStaging(store);
    }

    /// <summary>A BA job that ended — killed between its first write and the rename, or after — leaves no staging folder in its epic (spec E.2): the sweep removes the one each ended BA job could have left.</summary>
    private void SweepBaStaging(RoleJobStore store)
    {
        foreach (var id in store.JobIds())
        {
            if (store.Read(id) is { Role: RoleDescriptors.Ba, Terminal: true } job && job.TaskFile.Length > 0 && Path.GetDirectoryName(Path.Combine(job.Repo, job.TaskFile)) is { Length: > 0 } epicFolder)
            {
                BaStaging.RemoveOf(epicFolder, id);
            }
        }
    }
}
