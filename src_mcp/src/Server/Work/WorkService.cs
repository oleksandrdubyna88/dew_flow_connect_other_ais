using System.Globalization;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>
/// What the three work tools do (epoch 3 E5 s5 t4; SPEC section D): <see cref="StartAsync"/> checks the request (t2), takes the claim of the branch and makes the job of the role <c>work</c>; <see cref="StatusAsync"/> reads the run's files; <see cref="CancelAsync"/> is the cancel of E1 for the run's job.
/// Every answer is the JSON string the tool returns; every refusal is <c>{"error": ...}</c>.
/// </summary>
/// <remarks>
/// <para><b>A fast start.</b> The start reads git, takes the claim, makes the job and answers: it never waits for the runner. When the claim belongs to a run that is DEAD, <see cref="WorkRecovery"/> runs first, under the same lock (R11), and the start is accepted only after it, or refused with the name of the step that failed (R12).</para>
/// <para><b>A status that reads the files.</b> The state of the run, the outcome, the integration head, each task's state and reason, the open pending resolutions, the resolution records and the slots held come from the run's own files and the ledger, so a new client gets the same answer after a restart (P2, line 6 of "clean") — also for a run that is lost. For a run that is dead and still
/// holds its claim, the recovery runs first and the answer shows the interrupted tasks. It never starts a model and writes nothing but what E1's look at a job writes (a dead runner's job closed <c>lost</c>).</para>
/// <para><b>The cancel</b> is <c>role_cancel</c>'s: the run cancels its live coder jobs and resolver jobs first (<see cref="WorkRunLoop"/>) when it sees its cancel file. Only the id of a work run is taken: an unknown id and the id of a job of another role are refused by name.</para>
/// </remarks>
internal sealed class WorkService(string dataDir, Func<string, string?> settings, Serilog.ILogger log, Func<ServerNotice, bool> notice, RoleJobService jobs, SessionStore sessions)
{
    /// <summary>The most <c>work_status</c> may wait for the run to end, in seconds: the same as <c>role_status</c>.</summary>
    public const int MostWaitSeconds = RoleJobService.MostWaitSeconds;

    /// <summary>The most tasks that run at the same time.</summary>
    public const int MostParallel = 3;

    internal TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>How long the cancel of E1 waits for a runner that listens before it stops the tree, inside a recovery; a test shortens it.</summary>
    internal TimeSpan CancelGrace { get; init; } = RoleJobLimits.CancelGrace;

    private RoleJobStore Store() => new(dataDir, Clock, log, RoleJobProjection.For(dataDir, log));

    // ---------- start_work ----------

    public async Task<string> StartAsync(string repoPath, string scopeFile, int? maxParallel, int? timeoutMinutes, CancellationToken ct = default)
    {
        var (parallel, refusal) = Parallel(maxParallel);
        if (refusal.Length > 0)
        {
            return RoleJobAnswers.Refused(refusal);
        }

        var launcher = new ProcessLauncher();
        var candidates = new CandidateGit(launcher);
        var checkedRequest = await new WorkRunRequest(candidates, new GitHistory(launcher), sessions, settings).CheckAsync(repoPath, scopeFile, ct);
        if (checkedRequest is not WorkRunCheck.Planned { Plan: var plan })
        {
            return RoleJobAnswers.Refused(((WorkRunCheck.Refused)checkedRequest).Sentence);
        }

        var minutes = timeoutMinutes ?? RoleJobLimits.DefaultWorkTimeoutMinutes;
        if (minutes is < 1 or > RoleRequestChecks.MostTimeoutMinutes)
        {
            return RoleJobAnswers.Refused($"timeoutMinutes must be from 1 to {RoleRequestChecks.MostTimeoutMinutes} (the default is {RoleJobLimits.DefaultWorkTimeoutMinutes})");
        }

        var jobId = RoleJobIds.New(Clock);
        var claim = new BranchClaim(plan.CommonGitDir, Clock);
        var taken = await claim.TakeAsync(plan.Branch, dataDir, jobId, Judge(launcher), ct);
        if (taken is ClaimTake.Refused refused)
        {
            return RoleJobAnswers.Refused(refused.Sentence);
        }

        // The claim is written; the job is made now, and a start that could not make it removes the claim.
        var made = await MadeAsync(candidates, plan, parallel, minutes, jobId, ct);
        if (IsRefusal(made))
        {
            await claim.ReleaseAsync(plan.Branch, jobId, null, CancellationToken.None);
        }

        return made;
    }

    private async Task<string> MadeAsync(CandidateGit candidates, WorkRunPlanned plan, int parallel, int minutes, string jobId, CancellationToken ct)
    {
        if (await new WorkRunRequest(candidates, new GitHistory(new ProcessLauncher()), sessions, settings).MakeBranchAsync(plan, ct) is { Length: > 0 } notMade)
        {
            return RoleJobAnswers.Refused(notMade);
        }

        var state = WorkRunState.Start(plan.Graph, plan.Merged, plan.StartCommit);
        var run = new WorkRunRecord(
            jobId, plan.RepoPath, plan.RepositoryId, plan.FeatureFolder, plan.ScopeFile, plan.ScopeNode, plan.Branch, plan.StartCommit, parallel, minutes, dataDir, Clock.GetUtcNow().ToString("O", CultureInfo.InvariantCulture),
            plan.StartCommit, string.Empty, string.Empty, [.. plan.Merged.Where(node => !plan.Graph.Contains(node)).Order(StringComparer.Ordinal)]);
        var started = await jobs.StartWorkAsync(plan.RepoPath, plan.ScopeFile, minutes, jobId, folder => new WorkRunStore(folder.Location).WriteStart(run, state.Tasks.Select(WorkTaskRecord.Of)), ct);
        if (IsRefusal(started))
        {
            return started;
        }

        using var answer = JsonDocument.Parse(started);

        return Json(json =>
        {
            json.WriteString("workId", jobId);
            json.WriteString("state", answer.RootElement.TryGetProperty("state", out var word) ? word.GetString() : RoleJobStates.Queued);
            json.WriteString("branch", plan.Branch);
            json.WriteString("startCommit", plan.StartCommit);
            json.WriteNumber("maxParallel", parallel);
            json.WriteNumber("timeoutMinutes", minutes);
            json.WriteString("launcher", answer.RootElement.TryGetProperty("launcher", out var launcher) ? launcher.GetString() : string.Empty);
            WriteTasks(json, [.. state.Tasks.Select(WorkTaskRecord.Of)]);
        });
    }

    /// <summary>The default and the cap of <c>maxParallel</c>: the heavy slots of this host (1 to 3), the value the caller gave when it is from 1 to 3.</summary>
    private (int Parallel, string Refusal) Parallel(int? maxParallel)
    {
        if (maxParallel is < 1 or > MostParallel)
        {
            return (0, $"maxParallel must be from 1 to {MostParallel}");
        }

        var read = RoleJobSettings.Read(settings, RoleJobSettings.OnWsl);

        return read.Settings is { } config ? (maxParallel ?? Math.Clamp(config.HeavySlots, 1, MostParallel), string.Empty) : (0, read.Refusal);
    }

    private static bool IsRefusal(string answer)
    {
        using var document = JsonDocument.Parse(answer);

        return document.RootElement.TryGetProperty("error", out _);
    }

    // ---------- the recovery ----------

    /// <summary>The judge of a claim, with the product's recovery behind it: the slot broker and the candidate worktrees of this host's settings.</summary>
    private ClaimJudge Judge(ProcessLauncher launcher)
    {
        var (broker, _) = HeavyRoles.BrokerFor(settings, RoleJobSettings.OnWsl, MemInfo.Current, Clock);
        var worktrees = new CandidateWorktree(launcher, CoderWorktree.DefaultIn(settings, said => log.Warning("work recovery: {Said}", said)));
        var recovery = new WorkRecovery(Clock, log, notice, worktrees, broker) { CancelGrace = CancelGrace };

        return new ClaimJudge(Clock, log, recovery.RecoverAsync);
    }

    // ---------- work_status ----------

    public async Task<string> StatusAsync(string workId, int maxSeconds = 0, CancellationToken ct = default)
    {
        if (maxSeconds is < 0 or > MostWaitSeconds)
        {
            return RoleJobAnswers.Refused($"maxSeconds must be from 0 to {MostWaitSeconds}");
        }

        var (store, job, refusal) = WorkRunOf(workId);
        if (job is null)
        {
            return RoleJobAnswers.Refused(refusal);
        }

        var until = Clock.GetTimestamp() + (maxSeconds * Clock.TimestampFrequency);
        while (true)
        {
            await RecoveredIfDeadAsync(store, workId, ct);
            if (store.Read(workId) is not { } now)
            {
                return RoleJobAnswers.Refused($"there is no work run '{workId}' on this data directory (a finished run's folder is removed after 30 days)");
            }

            if (now.Terminal || Clock.GetTimestamp() >= until)
            {
                return Answer(store, now);
            }

            await Task.Delay(RoleJobService.LookEvery, Clock, ct);
        }
    }

    /// <summary>A run that is dead and still holds its claim is recovered first, under the lock of the repository (R11); a dead run with no claim is closed <c>lost</c> by E1's look. A recovery that fails is not hidden: the files still show what they show, and the claim stays.</summary>
    private async Task RecoveredIfDeadAsync(RoleJobStore store, string workId, CancellationToken ct)
    {
        var folder = store.FolderOf(workId)!;
        if (new WorkRunStore(folder.Location).Read() is WorkRunRead.Found { Run: var run })
        {
            var launcher = new ProcessLauncher();
            var common = await new CandidateGit(launcher).CommonGitDirAsync(run.RepoPath, ct);
            if (common.Ok)
            {
                var claim = new BranchClaim(common.Value, Clock);
                if (claim.Read(run.Branch) is ClaimRead.Found { Claim.JobId: var holder } && holder == workId)
                {
                    await claim.ClearDeadAsync(run.Branch, Judge(launcher), ct);

                    return;
                }
            }
        }

        await new RoleJobKeeper(store, notice, log).InspectAsync(workId, ct);
    }

    private (RoleJobStore Store, RoleJobRecord? Job, string Refusal) WorkRunOf(string workId)
    {
        var store = Store();
        if (!RoleJobIds.IsValid(workId))
        {
            return (store, null, $"'{workId}' is not a work run id (r, fourteen digits, a dash, eight hex digits)");
        }

        if (store.Read(workId) is not { } job)
        {
            return (store, null, $"there is no work run '{workId}' on this data directory");
        }

        return job.Role == RoleDescriptors.Work
            ? (store, job, string.Empty)
            : (store, null, $"'{workId}' is a job of the role '{job.Role}', not a work run: read it with role_status");
    }

    private string Answer(RoleJobStore store, RoleJobRecord job)
    {
        var folder = store.FolderOf(job.JobId)!;
        var files = new WorkRunStore(folder.Location).Read();
        var pending = new PendingResolutions(folder.Location, Clock);
        var open = pending.List(removeResolved: false);
        var records = pending.Resolved();

        return Json(json =>
        {
            json.WriteString("workId", job.JobId);
            json.WriteString("state", job.State);
            json.WriteNumber("generation", job.Generation);
            json.WriteString("stop", job.Stop);
            json.WriteString("reason", job.Reason);
            if (files is WorkRunRead.Found found)
            {
                json.WriteString("outcome", OutcomeOf(found, job));
                json.WriteString("branch", found.Run.Branch);
                json.WriteString("startCommit", found.Run.StartCommit);
                json.WriteString("head", found.Run.Head);
                json.WriteNumber("maxParallel", found.Run.MaxParallel);
                WriteTasks(json, found.Tasks);
            }
            else
            {
                json.WriteString("outcome", "unknown");
                json.WriteString("filesProblem", files is WorkRunRead.Unreadable bad ? $"{bad.Name}: {bad.Why}" : "work/run.json is not there");
                WriteTasks(json, []);
            }

            WritePending(json, open, records);
            WriteSlots(json, job, files);
            json.WritePropertyName("result");
            WriteResult(json, folder.ReadResult());
        });
    }

    /// <summary>The outcome as the files say it: the end of the run when it has one, else <c>running</c> until every task is at an end, then <c>done</c> or <c>partial</c>; a job that ended <c>lost</c> is <c>lost</c>.</summary>
    private static string OutcomeOf(WorkRunRead.Found found, RoleJobRecord job)
    {
        if (found.Run.End.Length > 0)
        {
            return found.Run.End;
        }

        if (job.State == RoleJobStates.Lost)
        {
            return "lost";
        }

        return found.Tasks.Any(task => !WorkTaskStates.IsEnd(task.State)) ? "running" : found.Tasks.All(task => task.State == WorkTaskStates.Merged) ? "done" : "partial";
    }

    private static void WriteTasks(Utf8JsonWriter json, IReadOnlyList<WorkTaskRecord> tasks)
    {
        json.WriteStartArray("tasks");
        foreach (var task in tasks)
        {
            json.WriteStartObject();
            json.WriteString("node", task.Node);
            json.WriteString("state", task.State);
            json.WriteString("reason", task.Reason);
            json.WriteString("stop", task.Stop);
            json.WriteString("candidate", task.Candidate);
            json.WriteString("childJobId", task.ChildJobId);
            json.WriteString("lastChildState", task.LastChildState);
            json.WriteString("blockedBy", task.Root);
            json.WriteStartArray("notes");
            foreach (var note in task.Notes)
            {
                json.WriteStringValue(note);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WritePending(Utf8JsonWriter json, PendingList open, ResolvedList records)
    {
        json.WriteStartArray("pending");
        foreach (var round in open.Pending)
        {
            json.WriteStartObject();
            json.WriteString("task", round.Task);
            json.WriteString("branch", round.Branch);
            json.WriteString("commit", round.Commit);
            json.WriteString("session", round.Session);
            json.WriteNumber("round", round.Round);
            json.WriteString("verdict", round.Verdict);
            json.WriteString("at", round.At);
            json.WriteStartArray("findings");
            foreach (var finding in round.Findings)
            {
                json.WriteStartObject();
                json.WriteString("id", finding.Id);
                json.WriteString("severity", finding.Severity);
                json.WriteString("title", finding.Title);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartObject("resolver");
            json.WriteNumber("attempts", round.Resolver.Attempts.Count);
            json.WriteString("firstAskedAt", round.Resolver.FirstAskedAt);
            json.WriteString("lastAnswer", round.Resolver.LastAnswer);
            json.WriteEndObject();
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("resolved");
        foreach (var record in records.Resolved)
        {
            json.WriteStartObject();
            json.WriteString("task", record.Task);
            json.WriteNumber("round", record.Round);
            json.WriteString("by", record.By);
            json.WriteString("at", record.At);
            json.WriteStartArray("decisions");
            foreach (var decision in record.Decisions)
            {
                json.WriteStartObject();
                json.WriteString("id", decision.Id);
                json.WriteString("decision", decision.Decision);
                json.WriteString("reason", decision.Reason);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("open");
            foreach (var finding in record.Open)
            {
                json.WriteStartObject();
                json.WriteString("id", finding.Id);
                json.WriteString("severity", finding.Severity);
                json.WriteString("title", finding.Title);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("unreadable");
        foreach (var name in open.NotReadable.Concat(records.NotReadable))
        {
            json.WriteStringValue(name);
        }

        json.WriteEndArray();
    }

    /// <summary>The heavy slots held now by the run itself (a round of checks of a candidate) or by one of its coder jobs.</summary>
    private void WriteSlots(Utf8JsonWriter json, RoleJobRecord job, WorkRunRead files)
    {
        var mine = new HashSet<string>(StringComparer.Ordinal) { job.JobId };
        if (files is WorkRunRead.Found found)
        {
            mine.UnionWith(found.Tasks.Where(task => task.ChildJobId.Length > 0).Select(task => task.ChildJobId));
        }

        var (broker, _) = HeavyRoles.BrokerFor(settings, RoleJobSettings.OnWsl, MemInfo.Current, Clock);
        json.WriteStartArray("slots");
        foreach (var holder in (broker?.Holders() ?? []).Where(holder => mine.Contains(holder.Holder)))
        {
            json.WriteStartObject();
            json.WriteString("slot", holder.Slot);
            json.WriteString("holder", holder.Holder);
            json.WriteNumber("mb", holder.Mb);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteResult(Utf8JsonWriter json, string resultJson)
    {
        if (resultJson.Length == 0)
        {
            json.WriteNullValue();

            return;
        }

        try
        {
            using var document = JsonDocument.Parse(resultJson);
            document.RootElement.WriteTo(json);
        }
        catch (JsonException)
        {
            json.WriteStringValue(resultJson);
        }
    }

    // ---------- work_cancel ----------

    public async Task<string> CancelAsync(string workId, CancellationToken ct = default)
    {
        var (_, job, refusal) = WorkRunOf(workId);
        if (job is null)
        {
            return RoleJobAnswers.Refused(refusal);
        }

        return await jobs.CancelAsync(job.JobId, ct);
    }

    private static string Json(Action<Utf8JsonWriter> body)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            body(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
