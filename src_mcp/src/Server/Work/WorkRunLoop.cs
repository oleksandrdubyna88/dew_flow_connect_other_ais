using System.Globalization;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Server.Work;

/// <summary>
/// Everything the loop of a run is made of (epoch 3 E5 s5 t3): the run's record and graph, its files and fence, the doors of the coder jobs and the resolver jobs, the gate and the resolution, git and the lane's parts. The product's are made by <see cref="WorkRunWork"/>; a test of the loop brings its own,
/// and the real git, the real files, the real fence and the real lane stay real.
/// </summary>
internal sealed record WorkRunParts(
    WorkRunRecord Run,
    WorkGraph Graph,
    WorkRunState Initial,
    IReadOnlyList<WorkTaskRecord> InitialRecords,
    WorkRunStore Store,
    WorkFence Fence,
    PendingResolutions Pending,
    ICoderJobs Coders,
    IResolverJobs Resolvers,
    IRoundGate Rounds,
    ISelfResolving Resolving,
    CandidateGit Candidates,
    ICandidateChecker Checker,
    GreenTrees Trees,
    Func<string, string, string, CancellationToken, Task<CheckIdInputs?>> InputsOf,
    BaseCheck? BaseCheck,
    Func<string, string, Task<TaskScopeText>> ScopeAt,
    BranchClaim? Claim,
    Func<ServerNotice, bool> Notice,
    TimeProvider Clock)
{
    /// <summary>How often the loop looks again at its jobs and its start decisions.</summary>
    public TimeSpan PollEvery { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>The heavy slots that are free now (R1: <see cref="WorkRunState.Next"/> takes it); the start of a coder looks at the real slots again, so a number that is too high only costs a refusal that is waited for.</summary>
    public Func<int> FreeSlots { get; init; } = () => int.MaxValue;

    /// <summary>Whether the run's own clock (<c>timeoutMinutes</c>) has ended: tells a timeout from a cancel when the token of the work fires (R9).</summary>
    public Func<bool> TimedOut { get; init; } = () => false;

    /// <summary>What the heartbeat reports (<see cref="IRoleRun.Phase"/>).</summary>
    public Action<string, int> Phase { get; init; } = (_, _) => { };
}

/// <summary>
/// The loop of a run: from the graph to the merge (epoch 3 E5 s5 t3; SPEC section D, E and F). It starts a coder job for each task <see cref="WorkRunState.Next"/> names — only through <see cref="ICoderJobs"/>, which is <c>RoleJobService.StartAsync</c> — with <c>baseSha</c> the integration head at that moment, and the id of the
/// child job in the task's file BEFORE the job is started; it reads each job to its end; a green job goes to the code round of <see cref="IRoundGate"/>, then to the resolution of its findings (<see cref="ISelfResolving"/>), then to the lane of the <see cref="Integrator"/>. Another end ends the task with the job's stop word.
/// </summary>
/// <remarks>
/// <para><b>The state is <see cref="WorkRunState"/>, and every change of it is one write.</b> <see cref="CommitAsync"/> applies an event, writes each task file that changed and <c>run.json</c> (through the fence of t2) and only then adopts the new state: a write the fence refuses leaves the old state, and the loop stops
/// writing anything (it lost its lease). The tasks run as pipelines at the same time; the state changes one at a time.</para>
/// <para><b>A task that does not merge blocks only its dependants</b> (R2, in the state) and the run goes on; when every task is at an end the run ends <c>done</c> or <c>partial</c> and the job succeeds (R3). A cancel cancels the live coder jobs and the live resolver jobs FIRST, frees the claim and ends <c>cancelled</c> (R6); the run's clock ends it
/// <c>timeout</c> the same way (R9), and the tasks that were not at an end are <c>not-started</c>.</para>
/// <para><b>What the resolution says</b> (E5-S44): a <see cref="SelfStep.Closed"/> whose <see cref="TaskGateNext"/> is <see cref="TaskGateNext.NotApplied"/> means the run COULD NOT TELL what became of the round (the session is at another round). It is never read as "go on to the lane": the task ends <c>gate-refused</c> with the sentence, and the stop word
/// <c>gate-unknown</c> says a new gate round is needed. A <see cref="SelfStep.Failed"/> is tried again three times and then ends the task <c>failed</c> with its sentence.</para>
/// <para><b>The round-checked doors only</b> (E5-S43): the loop reads the round of a pending file with <see cref="TaskGate.RoundOf"/> through <see cref="SelfResolution"/>, which uses the overload of <c>ResolveOnlyAsync</c> that takes the round; no product caller uses the doors without it.</para>
/// </remarks>
internal sealed class WorkRunLoop
{
    /// <summary>How many times a <see cref="SelfStep.Failed"/> is looked at again before the task ends.</summary>
    internal const int ResolutionTries = 3;

    private readonly WorkRunParts _p;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, WorkTaskRecord> _records;
    private readonly Dictionary<string, Task> _pipelines = new(StringComparer.Ordinal);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TaskContext> _contexts = new(StringComparer.Ordinal);
    private readonly List<string> _notes = [];
    private readonly Integrator _integrator;
    private readonly LaneGate _laneGate;
    private WorkRunState _state;
    private DateTimeOffset _retryAt = DateTimeOffset.MinValue;
    private int _candidateNumber = BaseCheck.Number;
    private BaseCheckAnswer? _baseCheck;
    private CancellationTokenSource? _linked;
    private string _stopReason = string.Empty;

    public WorkRunLoop(WorkRunParts parts)
    {
        _p = parts;
        _state = parts.Initial;
        _records = parts.InitialRecords.ToDictionary(record => record.Node, StringComparer.Ordinal);
        _laneGate = new LaneGate(this);
        _integrator = new Integrator(parts.Candidates, parts.Checker, parts.Trees, parts.Fence, _laneGate);
    }

    /// <summary>The state as the loop holds it now.</summary>
    public WorkRunState State => _state;

    /// <summary>The loop to its end: the outcome the role job closes with.</summary>
    public async Task<RoleWorkOutcome> RunAsync(CancellationToken ct)
    {
        _p.Trees.Sweep(_p.Run.RepositoryId, ct);
        try
        {
            if (await BaseCheckedAsync(ct) is { } baseRed)
            {
                return baseRed;
            }

            await MainLoopAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return await InterruptedAsync();
        }

        return _p.Fence.Lost ? new RoleWorkOutcome.Stopped() : await FinishedAsync();
    }

    // ---------- the base check (t5) ----------

    /// <summary>R7: before the first coder job the start commit is checked one time, unless a green record stands for its check id. Null when the run goes on; else the failed outcome with the stop word (<c>base-red</c>…).</summary>
    private async Task<RoleWorkOutcome?> BaseCheckedAsync(CancellationToken ct)
    {
        if (_p.BaseCheck is null || !_state.Tasks.Any(task => task.State == S.Waiting))
        {
            return null;
        }

        _p.Phase("base-check", 0);
        _baseCheck = await _p.BaseCheck.RunAsync(_p.Run.RepoPath, _p.Run.RepositoryId, _p.Run.WorkId, _p.Run.StartCommit, Path.Combine(_p.Store.LogsFolder, "base"), ct);
        if (_baseCheck is not BaseCheckAnswer.Ended ended)
        {
            return null;
        }

        await CommitAsync(new WorkEvent.Stopped(ended.Stop, ended.Sentence.Length > 0 ? ended.Sentence : "the start commit did not pass its checks"));
        _p.Notice(WorkNotices.BaseRed(_p.Run.WorkId, ended.Stop, ended.Sentence, ended.Digest, _p.Clock.GetUtcNow().UtcDateTime));
        await ReleasedClaimAsync();
        var json = ResultJson();
        _p.Store.SaveResult(_p.Fence, json);

        return _p.Fence.Lost ? new RoleWorkOutcome.Stopped() : new RoleWorkOutcome.Failed(ended.Stop, ended.Sentence, json);
    }

    // ---------- the loop ----------

    private async Task MainLoopAsync(CancellationToken outer)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(outer);
        _linked = linked;
        var ct = linked.Token;
        while (!_state.IsOver && !_p.Fence.Lost)
        {
            ct.ThrowIfCancellationRequested();
            _p.Phase("work", _pipelines.Count);
            await StartReadyAsync(ct);
            foreach (var done in _pipelines.Where(pair => pair.Value.IsCompleted).ToList())
            {
                _pipelines.Remove(done.Key);
                await done.Value;
            }

            if (_state.IsOver)
            {
                break;
            }

            if (_pipelines.Count == 0 && _p.Clock.GetUtcNow() >= _retryAt && _state.Next(int.MaxValue, _p.Run.MaxParallel).Count == 0)
            {
                // Nothing runs, nothing can start, and the run is not over: a state no rule leads to. It ends, with a sentence, rather than waiting for ever.
                await StopRunAsync("stuck", "no task can start, none is running and the run is not over; this is a fault of the run, not of a task");

                break;
            }

            await Task.WhenAny(_pipelines.Values.Append(Task.Delay(_p.PollEvery, _p.Clock, ct)));
        }

        await SettledAsync();
    }

    /// <summary>The pipelines that are still going are waited for; the ones the run stopped saw their token and are not a fault.</summary>
    private async Task SettledAsync()
    {
        foreach (var pipeline in _pipelines.Values)
        {
            try
            {
                await pipeline;
            }
            catch (OperationCanceledException)
            {
                // stopped by the run
            }
        }
    }

    private async Task StartReadyAsync(CancellationToken ct)
    {
        if (_p.Clock.GetUtcNow() < _retryAt)
        {
            return;
        }

        foreach (var task in _state.Next(_p.FreeSlots(), _p.Run.MaxParallel))
        {
            var jobId = RoleJobIds.New(_p.Clock);
            // The id of the child job is in the task's file BEFORE the job is started (plan gate F3): CommitAsync writes the file, and only then does the pipeline start the job.
            if (!await CommitAsync(new WorkEvent.Started(task.Node, jobId)))
            {
                return;
            }

            _pipelines[task.Node] = Task.Run(() => PipelineAsync(task, jobId, ct), CancellationToken.None);
        }
    }

    // ---------- one task ----------

    private async Task PipelineAsync(WorkStory task, string jobId, CancellationToken ct)
    {
        try
        {
            await TaskAsync(task, jobId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            await EndAsync(task.Node, S.Failed, $"the run's handling of the task failed: {e.GetType().Name}: {Redaction.SafeText(e.Message, 300)}", "runner-error");
        }
    }

    private async Task TaskAsync(WorkStory task, string jobId, CancellationToken ct)
    {
        var taskFile = $"{_p.Run.FeatureFolder}/{task.Path}";
        var head = await _p.Candidates.ValueOfAsync(_p.Run.RepoPath, _p.Run.Branch, ct);
        if (!head.Ok)
        {
            await EndAsync(task.Node, S.Failed, $"the integration branch could not be read, so no base for the coder job: {head.Sentence}", "integration-branch-missing");

            return;
        }

        switch (await _p.Coders.StartAsync(_p.Run.RepoPath, taskFile, head.Value, jobId, ct))
        {
            case CoderStart.RefusedNow refusedNow:
                _retryAt = _p.Clock.GetUtcNow() + _p.PollEvery;
                await CommitAsync(new WorkEvent.Requeued(task.Node, Redaction.SafeText(refusedNow.Sentence, 400)));

                return;
            case CoderStart.Refused refused:
                await EndAsync(task.Node, S.Failed, $"the coder job could not be started: {refused.Sentence}", "start-refused");

                return;
        }

        var view = await ReadToEndAsync(jobId, ct);
        if (view.State == RoleJobStates.Failed && view.Stop == "no-slot")
        {
            Extras(task.Node, record => record with { Stop = "no-slot" });
            await CommitAsync(new WorkEvent.NoSlot(task.Node));

            return;
        }

        if (!view.Succeeded)
        {
            await EndAsync(task.Node, S.Failed, $"the coder job {jobId} ended {view.State} ({view.Stop}){(view.Reason.Length > 0 ? ": " + Redaction.SafeText(view.Reason, 400) : string.Empty)}", view.Stop);

            return;
        }

        if (!CandidateGit.IsFullId(view.HeadSha) || !CandidateGit.IsFullId(view.BaseSha) || view.Branch != TaskGate.BranchOf(jobId))
        {
            await EndAsync(task.Node, S.Failed, $"the coder job {jobId} succeeded and its envelope has no usable branch, head and base, so nothing can be reviewed or merged", "envelope-invalid");

            return;
        }

        await RecordedGreenAsync(task.Node, view, ct);
        if (!await CommitAsync(new WorkEvent.JobGreen(task.Node)))
        {
            return;
        }

        var scope = await _p.ScopeAt(view.BaseSha, taskFile);
        if (scope.Refusal.Length > 0)
        {
            await EndAsync(task.Node, S.GateRefused, $"the scope of the code round cannot be made: {scope.Refusal}", "gate-refused");

            return;
        }

        var context = new TaskContext(task.Node, taskFile, jobId, view.BaseSha, view.HeadSha, scope.Text);
        _contexts[task.Node] = context;
        if (await RoundsAsync(context, view.BaseSha, again: false, ct) is { } ended)
        {
            await EndAsync(task.Node, ended.State, ended.Reason, ended.Stop);

            return;
        }

        await CommitAsync(new WorkEvent.GatePassed(task.Node));
        await LaneAsync(context, ct);
    }

    /// <summary>The job read to its end, looking again after <see cref="WorkRunParts.PollEvery"/> on the run's clock.</summary>
    private async Task<CoderJobView> ReadToEndAsync(string jobId, CancellationToken ct)
    {
        while (true)
        {
            var view = await _p.Coders.ReadAsync(jobId, ct);
            if (!view.Live)
            {
                return view;
            }

            await Task.Delay(_p.PollEvery, _p.Clock, ct);
        }
    }

    /// <summary>The green record for the check id of the head of a job that ended green, from the job's envelope — only for a round with no excused test (the note of the s3 todo). The record is a fact about a commit and is written inside the fence like the run's files.</summary>
    private async Task RecordedGreenAsync(string node, CoderJobView view, CancellationToken ct)
    {
        if (!view.CleanGreen)
        {
            return;
        }

        var inputs = await _p.InputsOf(_p.Run.RepoPath, view.HeadSha, view.BaseSha, ct);
        if (inputs is null)
        {
            AddNote(node, "no green record was written for the job's head: its check id could not be made");

            return;
        }

        _p.Fence.Step(() => _p.Trees.Record(_p.Run.RepositoryId, inputs, view.HeadSha, GreenTrees.SourceJob));
    }

    // ---------- the code round and its resolution ----------

    /// <summary>What a round and its resolution came to when the task does not go on.</summary>
    private sealed record RoundEnd(string State, string Reason, string Stop);

    /// <summary>
    /// The code round of the task and the resolution of its findings until the stage advances (null) or the task ends. <paramref name="again"/> is the round on a candidate (<c>again: true</c>, the base is the integration head); the same road. A pending resolution is written BEFORE anything waits (P3).
    /// </summary>
    private async Task<RoundEnd?> RoundsAsync(TaskContext context, string baseSha, bool again, CancellationToken ct)
    {
        context.RoundBase = baseSha;
        var answer = await _p.Rounds.RunRoundAsync(new TaskGateRequest(_p.Run.RepoPath, context.JobId, baseSha, context.Scope, WorkItemOf(context.TaskFile), again), ct);
        while (true)
        {
            if (answer.Refused)
            {
                return new RoundEnd(S.GateRefused, $"the gate refused the code round: {Redaction.SafeText(answer.Sentence, 500)}", "gate-refused");
            }

            context.LastTree = answer.Tree;
            if (answer.NoReviewerAnswered)
            {
                AddNote(context.Node, "no reviewer answered the code round (not_reviewed): the task goes on, and it was not reviewed (P5)");
            }

            if (!answer.ResolveAwaited)
            {
                return null;
            }

            var pending = PendingResolutionOf.From(answer, context.Node, context.JobId, context.Scope, _p.Clock.GetUtcNow());
            if (_p.Pending.Write(pending) is { Length: > 0 } notWritten)
            {
                return new RoundEnd(S.Failed, $"the pending resolution could not be written, so the round cannot be waited for: {notWritten}", "resolution-failed");
            }

            if (_state.Task(context.Node)?.State == S.Gate)
            {
                await CommitAsync(new WorkEvent.GatePending(context.Node));
            }

            var next = await ResolvedAsync(context, pending, ct);
            if (next.End is not null)
            {
                return next.End;
            }

            if (next.Answer is null)
            {
                return null;
            }

            answer = next.Answer;
        }
    }

    /// <summary>What the resolution of one pending round gave: the task ends, or the stage advanced (both null), or the gate asked for the next round and this is its answer.</summary>
    private sealed record Resolved(RoundEnd? End, TaskGateAnswer? Answer);

    private async Task<Resolved> ResolvedAsync(TaskContext context, PendingResolution pending, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            var step = await _p.Resolving.RunAsync(context.Node, ct);
            switch (step)
            {
                case SelfStep.Closed closed:
                    if (closed.Problem.Length > 0)
                    {
                        AddNote(context.Node, closed.Problem);
                        AddRunNote(closed.Problem);
                    }

                    return await AfterClosedAsync(context, pending, closed, ct);
                case SelfStep.Gone:
                    // The pending file is not there: another look at the records says whether the round was resolved and closed.
                    return _p.Pending.Resolved().Resolved.FirstOrDefault(record => record.Task == context.Node && record.Round == pending.Round) is { } found
                        ? await AfterClosedAsync(context, pending, new SelfStep.Closed(found, null), ct)
                        : new Resolved(new RoundEnd(S.GateRefused, "the run could not tell what became of the round: its pending file is gone and no resolution record is there; no code round was taken as passed, and a new gate round is needed", "gate-unknown"), null);
                case SelfStep.NotReadable notReadable:
                    return new Resolved(new RoundEnd(S.Failed, $"the pending file {notReadable.Name} cannot be read, so the round cannot be resolved", "resolution-failed"), null);
                case SelfStep.Failed failed when attempt >= ResolutionTries:
                    return new Resolved(new RoundEnd(S.Failed, $"the resolution of the round could not go on after {ResolutionTries} looks: {Redaction.SafeText(failed.Sentence, 500)}", "resolution-failed"), null);
                case SelfStep.Failed:
                    await Task.Delay(_p.PollEvery, _p.Clock, ct);
                    break;
                default:
                    return new Resolved(new RoundEnd(S.Failed, "the resolution of the round gave no answer the run knows", "resolution-failed"), null);
            }
        }
    }

    private async Task<Resolved> AfterClosedAsync(TaskContext context, PendingResolution pending, SelfStep.Closed closed, CancellationToken ct)
    {
        var next = closed.Next;
        if (next is null && closed.Record.By == ResolvedBy.GoodEnough)
        {
            AddNote(context.Node, $"closed good enough with {closed.Record.Open.Count} finding(s) left open: {string.Join("; ", closed.Record.Open.Select(f => $"{f.Id} ({f.Severity}) {f.Title}"))}");

            return new Resolved(null, null);
        }

        // A record found that nobody here followed up (a round that was resolved and recorded already): what follows is read from the gate with the decisions of the record.
        next ??= await _p.Rounds.AfterResolveAsync(_p.Run.RepoPath, context.JobId, TaskGate.FindingsOf(pending), TaskGate.AcceptedIds(closed.Record.Decisions), NextRequest(context), ct);

        switch (next)
        {
            case TaskGateNext.Advanced:
                return new Resolved(null, null);
            case TaskGateNext.NextRound again:
                return new Resolved(null, again.Answer);
            case TaskGateNext.GateRefused refused:
                return new Resolved(new RoundEnd(S.GateRefused, $"the gate refused the next round: {Redaction.SafeText(refused.Sentence, 500)}", "gate-refused"), null);
            case TaskGateNext.FindingsAccepted accepted:
                return new Resolved(new RoundEnd(S.FindingsAccepted, $"a finding of the code round was accepted and the gate did not advance: {string.Join("; ", accepted.Accepted.Select(f => $"{f.Id} ({f.Severity}) {f.Title}"))}; the fix is not part of the run", "findings-accepted"), null);
            case TaskGateNext.NotApplied notApplied:
                // E5-S44: the session is not at the round of the pending file, or the resolve was not applied. The run could not tell, and it NEVER reads that as "go on to the lane".
                return new Resolved(new RoundEnd(S.GateRefused, $"the run could not tell what became of the round: {Redaction.SafeText(notApplied.Sentence, 500)}; no code round was taken as passed, and a new gate round is needed", "gate-unknown"), null);
            default:
                return new Resolved(new RoundEnd(S.Failed, "what follows the resolved round could not be read", "resolution-failed"), null);
        }
    }

    private TaskGateRequest NextRequest(TaskContext context) => new(_p.Run.RepoPath, context.JobId, context.RoundBase.Length > 0 ? context.RoundBase : context.BaseSha, context.Scope, WorkItemOf(context.TaskFile));

    /// <summary>The request of the next round of a pending resolution: the task's own base and scope (a candidate round has the integration head for its base).</summary>
    internal TaskGateRequest NextRoundOf(PendingResolution pending) =>
        _contexts.TryGetValue(pending.Task, out var context) ? NextRequest(context) : new TaskGateRequest(_p.Run.RepoPath, pending.Branch.StartsWith("coder/", StringComparison.Ordinal) ? pending.Branch["coder/".Length..] : string.Empty, _p.Run.StartCommit, pending.Scope);

    private static string WorkItemOf(string taskFile) => taskFile.Contains('/', StringComparison.Ordinal) ? taskFile[..taskFile.LastIndexOf('/')] : string.Empty;

    // ---------- the lane ----------

    private async Task LaneAsync(TaskContext context, CancellationToken ct)
    {
        var number = Interlocked.Increment(ref _candidateNumber);
        var request = new IntegrationRequest(
            _p.Run.RepoPath, _p.Run.RepositoryId, _p.Run.Branch, $"{CandidateGit.CoderPrefix}{context.JobId}", WorkRunRequest.TrailerOf(context.Node), context.JobId, _p.Run.WorkId, context.HeadSha, context.LastTree,
            _p.Run.WorkId, number, Path.Combine(_p.Store.LogsFolder, number.ToString(CultureInfo.InvariantCulture)));
        IntegrationOutcome outcome;
        using (_laneGate.Enter(context))
        {
            outcome = await _integrator.IntegrateAsync(request, ct);
        }

        switch (outcome)
        {
            case IntegrationOutcome.Merged merged:
                Extras(context.Node, record => record with { Candidate = merged.Candidate, Stop = string.Empty });
                if (merged.ChecksRan)
                {
                    AddNote(context.Node, "the checks ran on the candidate");
                }

                await CommitAsync(new WorkEvent.Merged(context.Node, merged.Candidate));

                return;
            case IntegrationOutcome.Ended { Stop: "stale" }:
                return; // the run lost its lease: nothing is written
            case IntegrationOutcome.Ended { Stop: "integration-moved" } moved:
                Extras(context.Node, record => record with { Stop = moved.Stop });
                await CommitAsync(new WorkEvent.Ended(context.Node, S.Failed, moved.Sentence));
                await StopRunAsync("integration-moved", moved.Sentence);

                return;
            case IntegrationOutcome.Ended ended:
                var (state, reason) = LaneEnd(ended);
                foreach (var item in ended.Digest.Take(5))
                {
                    AddNote(context.Node, $"{item.Step} {item.File}:{item.Line} {item.Code} {Redaction.SafeText(item.Message, 300)}");
                }

                await EndAsync(context.Node, state, reason, ended.Stop);

                return;
        }
    }

    private static (string State, string Reason) LaneEnd(IntegrationOutcome.Ended ended)
    {
        var sentence = $"{ended.Stop}: {Redaction.SafeText(ended.Sentence, 500)}";
        var paths = ended.Paths.Count > 0 ? $" ({string.Join(", ", ended.Paths.Take(10).Select(path => Redaction.SafeText(path, 120)))})" : string.Empty;

        return ended.Stop switch
        {
            "merge-conflict" or "merge-refused" => (S.MergeConflict, sentence + paths),
            "candidate-red" or "checks-changed-tree" or "not-configured" or "toolchain-refused" or "coder-boundary" or "boundary-refused" or "worktree-refused" or "no-slot" or "record-failed" => (S.CandidateRed, sentence),
            "findings-accepted" => (S.FindingsAccepted, sentence),
            "gate-refused" or "gate-unknown" => (S.GateRefused, sentence),
            _ => (S.Failed, sentence),
        };
    }

    // ---------- state and files ----------

    /// <summary>Applies an event, writes what changed (each task file, then <c>run.json</c>) through the fence, and only then adopts the new state. False when the event is refused or a write was; a write the fence refused has marked the run as lost.</summary>
    private async Task<bool> CommitAsync(WorkEvent evt)
    {
        await _lock.WaitAsync(CancellationToken.None);
        try
        {
            if (_p.Fence.Lost || _state.Apply(evt) is not WorkTransition.Moved moved)
            {
                if (!_p.Fence.Lost && _state.Apply(evt) is WorkTransition.Refused refused)
                {
                    AddRunNote($"the event {refused.Event} was refused: {refused.Sentence}");
                }

                return false;
            }

            var next = moved.State;
            foreach (var task in next.Tasks.Where(task => _state.Task(task.Node) != task))
            {
                var record = RecordOf(task);
                if (_p.Store.SaveTask(_p.Fence, record) is { Length: > 0 } sentence)
                {
                    AddRunNote(sentence);

                    return false;
                }

                lock (_records)
                {
                    _records[task.Node] = record;
                }
            }

            if (next.Head != _state.Head || next.End != _state.End || next.Stop != _state.Stop)
            {
                if (_p.Store.Save(_p.Fence, RunRecordOf(next)) is { Length: > 0 } sentence)
                {
                    AddRunNote(sentence);

                    return false;
                }
            }

            _state = next;

            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>The run stops for a reason of its own (<c>integration-moved</c>, <c>stuck</c>): the live coder jobs and resolver jobs are cancelled first, the tasks that were not at an end are <c>not-started</c>, and the pipelines are told to stop. The job ends <c>failed</c> with the word.</summary>
    private async Task StopRunAsync(string word, string reason)
    {
        _stopReason = reason;
        await CancelChildrenAsync();
        await CommitAsync(new WorkEvent.Stopped(word, reason));
        _linked?.Cancel();
    }

    private async Task EndAsync(string node, string state, string reason, string stop)
    {
        Extras(node, record => record with { Stop = stop });
        await CommitAsync(new WorkEvent.Ended(node, state, reason));
    }

    private WorkTaskRecord RecordOf(WorkTaskState task)
    {
        WorkTaskRecord? known;
        lock (_records)
        {
            known = _records.GetValueOrDefault(task.Node);
        }

        return WorkTaskRecord.Of(task) with { Stop = known?.Stop ?? string.Empty, Candidate = known?.Candidate ?? string.Empty, Notes = known?.Notes ?? [] };
    }

    private WorkRunRecord RunRecordOf(WorkRunState state) => _p.Run with { Head = state.Head, End = state.End, Stop = state.Stop };

    /// <summary>Changes what the task's file holds beside the state; written with the next change of the task.</summary>
    private void Extras(string node, Func<WorkTaskRecord, WorkTaskRecord> change)
    {
        lock (_records)
        {
            var known = _records.TryGetValue(node, out var record) ? record : WorkTaskRecord.Of(_state.Task(node)!);
            _records[node] = change(known);
        }
    }

    private void AddNote(string node, string note) => Extras(node, record => record with { Notes = [.. record.Notes.TakeLast(19), Redaction.SafeText(note, 600)] });

    private void AddRunNote(string note)
    {
        lock (_notes)
        {
            _notes.Add(Redaction.SafeText(note, 600));
        }
    }

    // ---------- the end ----------

    /// <summary>Every task is at an end: the claim is removed, the notice of a partial run is written, <c>result.json</c> holds the list, and the job succeeds.</summary>
    private async Task<RoleWorkOutcome> FinishedAsync()
    {
        await ReleasedClaimAsync();
        if (_state.Outcome == "partial")
        {
            _p.Notice(WorkNotices.RunPartial(_p.Run.WorkId, Counts(), _p.Clock.GetUtcNow().UtcDateTime));
        }

        var json = ResultJson();
        _p.Store.SaveResult(_p.Fence, json);

        return _p.Fence.Lost ? new RoleWorkOutcome.Stopped() : new RoleWorkOutcome.Succeeded(json);
    }

    /// <summary>R6, R9: the live coder jobs and the live resolver jobs are cancelled FIRST (the cancel of E1), the tasks that were not at an end are <c>not-started</c>, the claim is removed and <c>result.json</c> says what became of each task. The runner then closes the job <c>cancelled</c> or <c>timeout</c>.</summary>
    private async Task<RoleWorkOutcome> InterruptedAsync()
    {
        try
        {
            await Task.WhenAll(_pipelines.Values);
        }
        catch (OperationCanceledException)
        {
            // the pipelines saw the same token
        }

        if (_p.Fence.Lost)
        {
            return new RoleWorkOutcome.Stopped();
        }

        await CancelChildrenAsync();
        await CommitAsync(_p.TimedOut() ? new WorkEvent.TimedOut() : new WorkEvent.Cancelled());
        await ReleasedClaimAsync();
        _p.Store.SaveResult(_p.Fence, ResultJson());

        return new RoleWorkOutcome.Stopped();
    }

    private async Task CancelChildrenAsync()
    {
        var cancels = new List<Task>();
        foreach (var task in _state.Tasks.Where(task => task.State == S.Running && task.ChildJobId.Length > 0))
        {
            cancels.Add(Quietly(() => _p.Coders.CancelAsync(task.ChildJobId, CancellationToken.None)));
        }

        foreach (var attempt in _p.Pending.List(removeResolved: false).Pending.SelectMany(pending => pending.Resolver.Attempts).Where(attempt => attempt.EndedAt.Length == 0 && attempt.JobId.Length > 0))
        {
            cancels.Add(Quietly(() => _p.Resolvers.CancelAsync(attempt.JobId, CancellationToken.None)));
        }

        await Task.WhenAll(cancels);
    }

    private async Task Quietly(Func<Task> cancel)
    {
        try
        {
            await cancel();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            AddRunNote($"a child job could not be cancelled: {e.GetType().Name}: {Redaction.SafeText(e.Message, 200)}");
        }
    }

    private async Task ReleasedClaimAsync()
    {
        if (_p.Claim is null)
        {
            return;
        }

        if (await _p.Claim.ReleaseAsync(_p.Run.Branch, _p.Run.WorkId, _p.Fence, CancellationToken.None) is { Length: > 0 } problem)
        {
            AddRunNote(problem);
        }
    }

    private Dictionary<string, int> Counts() => _state.Tasks.GroupBy(task => task.State).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

    /// <summary>The result of the run (<c>result.json</c>): the outcome, the end state and the reason of each task, the open pending resolutions and the resolution records.</summary>
    internal string ResultJson()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("workId", _p.Run.WorkId);
            json.WriteString("outcome", _state.Outcome);
            json.WriteString("stop", _state.Stop);
            json.WriteString("branch", _p.Run.Branch);
            json.WriteString("startCommit", _p.Run.StartCommit);
            json.WriteString("head", _state.Head);
            json.WriteStartObject("counts");
            foreach (var (state, count) in Counts().OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                json.WriteNumber(state, count);
            }

            json.WriteEndObject();
            json.WriteStartArray("tasks");
            foreach (var task in _state.Tasks)
            {
                WorkTaskRecord record;
                lock (_records)
                {
                    record = _records.GetValueOrDefault(task.Node) ?? WorkTaskRecord.Of(task);
                }

                json.WriteStartObject();
                json.WriteString("node", task.Node);
                json.WriteString("state", task.State);
                json.WriteString("reason", task.Reason);
                json.WriteString("stop", record.Stop);
                json.WriteString("candidate", record.Candidate);
                json.WriteString("childJobId", task.ChildJobId);
                json.WriteString("blockedBy", task.Root);
                json.WriteStartArray("notes");
                foreach (var note in record.Notes)
                {
                    json.WriteStringValue(note);
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            WritePending(json);
            WriteBaseCheck(json);
            json.WriteStartArray("notes");
            lock (_notes)
            {
                foreach (var note in _notes)
                {
                    json.WriteStringValue(note);
                }
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private void WritePending(Utf8JsonWriter json)
    {
        var pending = _p.Pending.List(removeResolved: false);
        json.WriteStartArray("pending");
        foreach (var round in pending.Pending)
        {
            json.WriteStartObject();
            json.WriteString("task", round.Task);
            json.WriteNumber("round", round.Round);
            json.WriteString("commit", round.Commit);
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
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("resolved");
        foreach (var record in _p.Pending.Resolved().Resolved)
        {
            json.WriteStartObject();
            json.WriteString("task", record.Task);
            json.WriteNumber("round", record.Round);
            json.WriteString("by", record.By);
            json.WriteStartArray("open");
            foreach (var finding in record.Open)
            {
                json.WriteStringValue($"{finding.Id} ({finding.Severity}) {finding.Title}");
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private void WriteBaseCheck(Utf8JsonWriter json)
    {
        json.WriteStartObject("baseCheck");
        switch (_baseCheck)
        {
            case BaseCheckAnswer.GreenAlready green:
                json.WriteString("state", "green-already");
                json.WriteString("checkId", green.CheckId);
                break;
            case BaseCheckAnswer.CheckedGreen green:
                json.WriteString("state", "checked-green");
                json.WriteString("checkId", green.CheckId);
                break;
            case BaseCheckAnswer.Ended ended:
                json.WriteString("state", "ended");
                json.WriteString("stop", ended.Stop);
                json.WriteString("sentence", Redaction.SafeText(ended.Sentence, 600));
                json.WriteStartArray("digest");
                foreach (var item in ended.Digest)
                {
                    json.WriteStartObject();
                    json.WriteString("step", item.Step);
                    json.WriteString("file", item.File);
                    json.WriteNumber("line", item.Line);
                    json.WriteString("code", item.Code);
                    json.WriteString("message", Redaction.SafeText(item.Message, 500));
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                break;
            default:
                json.WriteString("state", "not-run");
                break;
        }

        json.WriteEndObject();
    }

    // ---------- the lane's code round ----------

    /// <summary>What the loop knows of a task once its job is green: its file, its job, the base the job started from, the head it ended on, the scope text, the base of the round now and the tree the last resolved code round read.</summary>
    internal sealed class TaskContext(string node, string taskFile, string jobId, string baseSha, string headSha, string scope)
    {
        public string Node { get; } = node;

        public string TaskFile { get; } = taskFile;

        public string JobId { get; } = jobId;

        public string BaseSha { get; } = baseSha;

        public string HeadSha { get; } = headSha;

        public string Scope { get; } = scope;

        public string RoundBase { get; set; } = string.Empty;

        public string LastTree { get; set; } = string.Empty;
    }

    /// <summary>
    /// The gate callback of the Integrator (SPEC section E step 3): the code round on the candidate with <c>again</c> and the integration head as its base, and the same resolution road. The task it is for comes from <see cref="Enter"/>: the lane takes one task at a time, and the context flows with the call.
    /// </summary>
    private sealed class LaneGate(WorkRunLoop loop) : IGateRound
    {
        private readonly AsyncLocal<TaskContext?> _current = new();

        public IDisposable Enter(TaskContext context)
        {
            _current.Value = context;

            return new Leave(_current);
        }

        public async Task<GateRoundAnswer> RunAsync(string candidate, string integrationHead, CancellationToken ct)
        {
            if (_current.Value is not { } context)
            {
                return new GateRoundAnswer.NotResolved("gate-refused", "the code round on the candidate was asked for with no task in the lane");
            }

            return await loop.RoundsAsync(context, integrationHead, again: true, ct) is { } ended ? new GateRoundAnswer.NotResolved(ended.Stop, ended.Reason) : new GateRoundAnswer.Resolved();
        }

        private sealed class Leave(AsyncLocal<TaskContext?> current) : IDisposable
        {
            public void Dispose() => current.Value = null;
        }
    }
}
