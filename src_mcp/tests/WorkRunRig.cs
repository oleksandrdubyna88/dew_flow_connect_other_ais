using Xunit;
using System.Collections.Concurrent;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>The coder jobs of a test of the loop (epoch 3 E5 s5 t3): a start makes a real commit on a branch of the made-up repository, as a coder would, and the job ends the way the test says. Nothing is a model.</summary>
internal sealed class FakeCoders(WorkRunRig rig) : ICoderJobs
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<CoderJobView>> _jobs = new();

    private readonly ConcurrentDictionary<string, string> _nodes = new();

    private int _live;

    private int _most;

    /// <summary>Every start, in order: the task node, the job id, the base the job was started at and what was live at that moment.</summary>
    public ConcurrentQueue<(string Node, string JobId, string Base, int LiveBefore, DateTime At)> Starts { get; } = new();

    public ConcurrentQueue<string> Cancelled { get; } = new();

    /// <summary>What the job of a task does: null makes it green after <see cref="Delay"/>; else the view the job ends with (the commit is made first for a succeeded one).</summary>
    public Func<string, int, CoderJobView?>? End { get; set; }

    /// <summary>Whether the green round of a job had no excused step and no flaky test (<see cref="CoderJobView.CleanGreen"/>).</summary>
    public bool CleanGreen { get; set; } = true;

    /// <summary>The answer of a start before the job is made: by default <see cref="CoderStart.Started"/>.</summary>
    public Func<string, int, CoderStart?>? Refusal { get; set; }

    /// <summary>Whether the job never ends by itself (the test cancels the run).</summary>
    public Func<string, bool> Hangs { get; set; } = _ => false;

    public TimeSpan Delay { get; set; } = TimeSpan.FromMilliseconds(60);

    public Func<string, string, Task>? OnStart { get; set; }

    public int MostLive => Volatile.Read(ref _most);

    public int Live => Volatile.Read(ref _live);

    private readonly ConcurrentDictionary<string, int> _tries = new();

    public async Task<CoderStart> StartAsync(string repoPath, string taskFile, string baseSha, string jobId, CancellationToken ct)
    {
        var node = rig.Graph.Stories.First(task => taskFile.EndsWith(task.Path, StringComparison.Ordinal)).Node;
        var tries = _tries.AddOrUpdate(node, 1, (_, was) => was + 1);
        if (Refusal?.Invoke(node, tries) is { } refused)
        {
            return refused;
        }

        Starts.Enqueue((node, jobId, baseSha, Live, DateTime.UtcNow));
        var now = Interlocked.Increment(ref _live);
        int seen;
        while ((seen = Volatile.Read(ref _most)) < now && Interlocked.CompareExchange(ref _most, now, seen) != seen)
        {
        }

        _nodes[jobId] = node;
        var source = new TaskCompletionSource<CoderJobView>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobs[jobId] = source;
        if (OnStart is not null)
        {
            await OnStart(node, jobId);
        }

        if (!Hangs(node))
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(Delay, CancellationToken.None);
                try
                {
                    source.TrySetResult(await EndedAsync(node, jobId, baseSha, tries));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // A job that could not be made ENDS (failed, with the reason): left unanswered, the run would read it as running for ever and the test would hang instead of failing.
                    Interlocked.Decrement(ref _live);
                    source.TrySetResult(new CoderJobView(false, RoleJobStates.Failed, "fake-coder-error", e.GetType().Name + ": " + e.Message, string.Empty, string.Empty, string.Empty, false));
                }
            }, CancellationToken.None);
        }

        return new CoderStart.Started(jobId);
    }

    private async Task<CoderJobView> EndedAsync(string node, string jobId, string baseSha, int tries)
    {
        var view = End?.Invoke(node, tries);
        if (view is not null)
        {
            Interlocked.Decrement(ref _live);

            return view;
        }

        var id = node[(node.LastIndexOf('/') + 1)..];
        var branch = "task-" + id + "-" + jobId[^8..];
        var head = await rig.Integration.Bed.CommitAsync(branch, baseSha, "task " + id, ("src/" + id + ".txt", "func " + id.Replace('-', '_') + "\n"));
        await rig.Integration.Bed.Repo.GitAsync("update-ref", $"refs/heads/coder/{jobId}", head);
        Interlocked.Decrement(ref _live);

        return new CoderJobView(false, RoleJobStates.Succeeded, string.Empty, string.Empty, $"coder/{jobId}", head, baseSha, CleanGreen);
    }

    public Task<CoderJobView> ReadAsync(string jobId, CancellationToken ct) =>
        Task.FromResult(_jobs.TryGetValue(jobId, out var source) ? source.Task.IsCompletedSuccessfully ? source.Task.Result : new CoderJobView(true, RoleJobStates.Running, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, false) : CoderJobView.NotThere("no such job"));

    public Task CancelAsync(string jobId, CancellationToken ct)
    {
        Cancelled.Enqueue(jobId);
        if (_jobs.TryGetValue(jobId, out var source) && source.TrySetResult(new CoderJobView(false, RoleJobStates.Cancelled, "cancelled", "cancelled by the test", string.Empty, string.Empty, string.Empty, false)))
        {
            Interlocked.Decrement(ref _live);
        }

        return Task.CompletedTask;
    }

    /// <summary>The job of a task by its node, or null.</summary>
    public string? JobOf(string node) => _nodes.FirstOrDefault(pair => pair.Value == node).Key;
}

/// <summary>The gate of a test of the loop: a round answers what the test says (by default: the stage advanced, and the tree is the one the job's branch has now); every call is kept.</summary>
internal sealed class FakeRounds(WorkRunRig rig) : IRoundGate
{
    public ConcurrentQueue<TaskGateRequest> Calls { get; } = new();

    public Func<TaskGateRequest, int, Task<TaskGateAnswer?>>? Script { get; set; }

    public Func<IReadOnlyList<TaskGateFinding>, IReadOnlySet<string>, TaskGateNext>? After { get; set; }

    private int _calls;

    public async Task<TaskGateAnswer> RunRoundAsync(TaskGateRequest request, CancellationToken ct = default)
    {
        Calls.Enqueue(request);
        var number = Interlocked.Increment(ref _calls);
        if (Script is not null && await Script(request, number) is { } scripted)
        {
            return scripted;
        }

        var branch = $"refs/heads/coder/{request.JobId}";
        var commit = await rig.Integration.Bed.RefAsync(branch);
        var tree = await rig.Integration.Bed.GitAsync("rev-parse", $"{commit}^{{tree}}");

        return new TaskGateAnswer(false, string.Empty, "s1", 1, commit, tree, "proceed", [], false, false);
    }

    public Task<TaskGateNext> AfterResolveAsync(string repoPath, string jobId, IReadOnlyList<TaskGateFinding> findings, IReadOnlySet<string> acceptedIds, TaskGateRequest next, CancellationToken ct) =>
        Task.FromResult(After?.Invoke(findings, acceptedIds) ?? new TaskGateNext.Advanced("PlanReview"));
}

/// <summary>The resolution of a test of the loop: a step answers what the test says; the pending file is on the disk when it is asked (P3).</summary>
internal sealed class FakeResolving : ISelfResolving
{
    public Func<string, int, CancellationToken, Task<SelfStep>>? Script { get; set; }

    public ConcurrentQueue<(string Task, bool PendingFileThere)> Calls { get; } = new();

    public Func<string, bool> PendingFileThere { get; set; } = _ => false;

    private int _calls;

    public async Task<SelfStep> RunAsync(string task, CancellationToken ct)
    {
        Calls.Enqueue((task, PendingFileThere(task)));

        return Script is null ? new SelfStep.Gone() : await Script(task, Interlocked.Increment(ref _calls), ct);
    }
}

/// <summary>The resolver jobs of a test: only the cancel is used by the loop.</summary>
internal sealed class FakeResolverJobs : IResolverJobs
{
    public ConcurrentQueue<string> Cancelled { get; } = new();

    public Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct) => Task.FromResult<ResolverStart>(new ResolverStart.Refused("not in this test"));

    public Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct) => Task.FromResult(new ResolverJobView(true, false, string.Empty, string.Empty, string.Empty));

    public Task CancelAsync(string jobId, CancellationToken ct)
    {
        Cancelled.Enqueue(jobId);

        return Task.CompletedTask;
    }
}

/// <summary>
/// One run for the tests of the loop (epoch 3 E5 s5 t3): the made-up repository, integration branch and lane of the integrator suite (real git, real merge, real green records), a run job with a real lease and its folder, the real files, the real fence and the real claim; and the doubles of the coder jobs, the gate and the resolution.
/// </summary>
internal sealed class WorkRunRig : IAsyncDisposable
{
    private readonly RoleJobWorld _jobs = new();

    private WorkRunRig(IntegratorRig integration, WorkRunPlan plan, string scope)
    {
        Integration = integration;
        Graph = plan.Graph(scope);
    }

    public IntegratorRig Integration { get; }

    public WorkGraph Graph { get; }

    public FakeCoders Coders { get; private set; } = null!;

    public FakeRounds Rounds { get; private set; } = null!;

    public FakeResolving Resolving { get; } = new();

    public FakeResolverJobs ResolverJobs { get; } = new();

    public ConcurrentQueue<ServerNotice> Notices { get; } = new();

    public RoleJobRecord Job { get; private set; } = null!;

    public RoleLease Lease { get; private set; } = null!;

    public WorkFence Fence { get; private set; } = null!;

    public WorkRunStore Store { get; private set; } = null!;

    public PendingResolutions Pending { get; private set; } = null!;

    public BranchClaim Claim { get; private set; } = null!;

    public WorkRunLoop Loop { get; private set; } = null!;

    public WorkRunParts Parts { get; private set; } = null!;

    public string Repo => Integration.Bed.Repo.Path;

    public RoleJobStore Jobs => _jobs.Store;

    public string DataDir => _jobs.DataDir;

    public bool TimedOut { get; set; }

    public static async Task<WorkRunRig> CreateAsync(WorkRunPlan plan, string scope = WorkRunPlan.Epoch, int maxParallel = 2, bool withBaseCheck = false, Func<WorkRunParts, WorkRunParts>? change = null)
    {
        var rig = new WorkRunRig(await IntegratorRig.CreateAsync(), plan, scope);
        await rig.StartAsync(maxParallel, withBaseCheck, change);

        return rig;
    }

    private async Task StartAsync(int maxParallel, bool withBaseCheck, Func<WorkRunParts, WorkRunParts>? change)
    {
        Coders = new FakeCoders(this);
        Rounds = new FakeRounds(this);
        Job = _jobs.NewJob(role: "work");
        Lease = _jobs.Store.TryTake(Job.JobId)!;
        Fence = WorkFence.For(Lease);
        var folder = _jobs.Store.FolderOf(Job.JobId)!.Location;
        Folder = folder;
        Store = new WorkRunStore(folder);
        Pending = new PendingResolutions(folder, TimeProvider.System) { Fence = Fence };
        Resolving.PendingFileThere = task => File.Exists(Pending.PendingFile(task));
        var common = await Integration.Bed.Git.CommonGitDirAsync(Repo);
        Claim = new BranchClaim(common.Value, TimeProvider.System);
        (await Claim.TakeAsync(IntegratorRig.Branch, DataDir, Job.JobId, new Holds(), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();
        var run = new WorkRunRecord(Job.JobId, Repo, IntegratorRig.RepositoryId, "plan", "plan/epoch-1/epoch.yaml", Graph.Scope, IntegratorRig.Branch, Integration.B0, maxParallel, 480, DataDir, "2026-12-01T10:00:00.0000000+00:00", Integration.B0, string.Empty, string.Empty, []);
        var state = WorkRunState.Start(Graph, new HashSet<string>(), Integration.B0);
        Store.WriteStart(run, state.Tasks.Select(WorkTaskRecord.Of));
        var parts = new WorkRunParts(
            run, Graph, state, state.Tasks.Select(WorkTaskRecord.Of).ToList(), Store, Fence, Pending, Coders, ResolverJobs, Rounds, Resolving, Integration.Bed.Git, Integration.Checker, Integration.Trees,
            (repo, head, baseSha, ct) => Integration.Ids.InputsOfAsync(repo, head, baseSha, ct),
            withBaseCheck ? new BaseCheck(Integration.Bed.Git, Integration.Checker, Integration.Trees) : null,
            (baseSha, taskFile) => Task.FromResult(new TaskScopeText("scope of " + taskFile, string.Empty)),
            Claim,
            notice =>
            {
                Notices.Enqueue(notice);

                return true;
            },
            TimeProvider.System)
        {
            PollEvery = TimeSpan.FromMilliseconds(15),
            TimedOut = () => TimedOut,
        };
        Parts = change?.Invoke(parts) ?? parts;
        Loop = new WorkRunLoop(Parts);
    }

    /// <summary>The claim's judge in these tests: the run is always alive.</summary>
    private sealed class Holds : IClaimJudge
    {
        public ClaimView Judge(BranchClaimRecord claim) => new ClaimView.Live("a test");

        public Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct) => Task.FromResult(string.Empty);
    }

    /// <summary>The loop to its end.</summary>
    public Task<RoleWorkOutcome> RunAsync(CancellationToken ct = default) => Loop.RunAsync(ct);

    /// <summary>The first-parent merges of coai on the integration branch, oldest first, as task nodes.</summary>
    public async Task<IReadOnlyList<string>> MergedAsync() =>
        (await Integration.Bed.Git.MergedTasksAsync(Repo, IntegratorRig.Branch)) is MergedTasksOutcome.Found found ? [.. found.Tasks.Select(WorkRunRequest.NodeOf)] : [];

    public async Task<string> BranchAsync() => await Integration.BranchAsync();

    public string Folder { get; private set; } = string.Empty;

    /// <summary>The run's files as a new process reads them.</summary>
    public WorkRunRead.Found Read() => (WorkRunRead.Found)new WorkRunStore(Folder).Read();

    public async ValueTask DisposeAsync()
    {
        Lease.Dispose();
        await Integration.DisposeAsync();
        _jobs.Dispose();
    }
}
