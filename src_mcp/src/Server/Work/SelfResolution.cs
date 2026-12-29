using System.Globalization;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>How a resolver job was started: its job id, a refusal by the cap (not an attempt: the start is waited for inside the clock), or another refusal (a failed attempt).</summary>
internal abstract record ResolverStart
{
    private ResolverStart()
    {
    }

    public sealed record Started(string JobId) : ResolverStart;

    /// <summary>The cap of live role jobs (<c>COAI_ROLE_JOBS_MAX</c>) or another start in progress refused the start: nothing was made, and it is asked again inside the clock.</summary>
    public sealed record RefusedByCap(string Sentence) : ResolverStart;

    /// <summary>Anything else that refused the start (an empty orchestrator list, no usable key): the attempt is spent, with the sentence.</summary>
    public sealed record Refused(string Sentence) : ResolverStart;
}

/// <summary>A resolver job as the run reads it: still going, or ended — with its stop and its result.</summary>
internal sealed record ResolverJobView(bool Live, bool Succeeded, string Stop, string Reason, string ResultJson);

/// <summary>The jobs of the resolver: start one, read one, cancel one. The product's is <see cref="ResolverJobs"/>, over <see cref="RoleJobService"/>; a test brings its own.</summary>
internal interface IResolverJobs
{
    Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct);

    Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct);

    /// <summary>The cancel of E1: the generation is fenced, then the runner and its child are stopped.</summary>
    Task CancelAsync(string jobId, CancellationToken ct);
}

/// <summary>The resolver jobs of the product: <c>start_role</c>, <c>role_status</c> and <c>role_cancel</c> through the one <see cref="RoleJobService"/> — a resolver is a role job like the others, and starts only through that door.</summary>
internal sealed class ResolverJobs(RoleJobService service) : IResolverJobs
{
    /// <summary>The minutes a resolver job may run: the clock of the resolver is shorter; this is the job's own bound.</summary>
    private const int JobMinutes = 30;

    public async Task<ResolverStart> StartAsync(string repoPath, string runJobId, string task, CancellationToken ct)
    {
        using var answer = JsonDocument.Parse(await service.StartAsync(RoleDescriptors.Resolver, repoPath, null, ResolverBrief.For(runJobId, task), null, JobMinutes, null, ct));
        var root = answer.RootElement;
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
        {
            var sentence = error.GetString() ?? string.Empty;

            return IsTheCap(sentence) ? new ResolverStart.RefusedByCap(sentence) : new ResolverStart.Refused(sentence);
        }

        return root.TryGetProperty("jobId", out var id) && id.GetString() is { } jobId && RoleJobIds.IsValid(jobId)
            ? new ResolverStart.Started(jobId)
            : new ResolverStart.Refused("the start answered with no job id");
    }

    public async Task<ResolverJobView> ReadAsync(string jobId, CancellationToken ct)
    {
        using var status = JsonDocument.Parse(await service.StatusAsync(jobId, 0, ct));
        var root = status.RootElement;
        var state = root.TryGetProperty("state", out var word) ? word.GetString() ?? string.Empty : string.Empty;
        if (state.Length == 0)
        {
            return new ResolverJobView(false, false, "lost", root.TryGetProperty("error", out var error) ? error.GetString() ?? "the job is not there" : "the job is not there", string.Empty);
        }

        var stop = root.TryGetProperty("stop", out var stopWord) ? stopWord.GetString() ?? string.Empty : string.Empty;
        var result = root.TryGetProperty("result", out var raw) && raw.ValueKind == JsonValueKind.Object ? raw.GetRawText() : string.Empty;

        return new ResolverJobView(!RoleJobStates.IsTerminal(state), state == RoleJobStates.Succeeded, stop.Length > 0 ? stop : state, root.TryGetProperty("reason", out var reason) ? reason.GetString() ?? string.Empty : string.Empty, result);
    }

    public async Task CancelAsync(string jobId, CancellationToken ct) => await service.CancelAsync(jobId, ct);

    /// <summary>The refusals of the service that say "not now": the cap of live jobs, and another start in progress. Both are the service's own sentences and name the setting or the moment.</summary>
    private static bool IsTheCap(string sentence) =>
        sentence.Contains(RoleJobSettings.JobsMaxKey, StringComparison.Ordinal) || sentence.Contains("another role start is in progress", StringComparison.Ordinal);
}

/// <summary>What one look at a pending resolution came to.</summary>
internal abstract record SelfStep
{
    private SelfStep()
    {
    }

    /// <summary>Nothing to do yet: look again after this long.</summary>
    public sealed record Waiting(TimeSpan For) : SelfStep;

    /// <summary>The round is resolved and its record written: by whom is in the record. <see cref="Next"/> is what follows the resolve when the run resolved it (the next round, the findings accepted…), or what the session shows when somebody else did. <see cref="Problem"/> is empty, or says that a notice of the close was NOT written (the answer of the notice write is kept, never dropped).</summary>
    public sealed record Closed(ResolutionRecord Record, TaskGateNext? Next, string Problem = "") : SelfStep;

    /// <summary>There is no pending file for the task: nothing to resolve.</summary>
    public sealed record Gone : SelfStep;

    /// <summary>The pending file is there and cannot be read: it is left as it is, and named.</summary>
    public sealed record NotReadable(string Name) : SelfStep;

    /// <summary>A write of the pending file did not hold (it cannot be read for a moment, the disk refused): <see cref="Sentence"/> says which, and what was done about it. Nothing was applied that was not written down; the next look can try again (E5-S30).</summary>
    public sealed record Failed(string Sentence) : SelfStep;
}

/// <summary>What the loop of a run asks of the resolution of a pending round: look until it is resolved (epoch 3 E5 s5 t3). The one implementation is <see cref="SelfResolution"/>; a test of the loop brings its own.</summary>
internal interface ISelfResolving
{
    Task<SelfStep> RunAsync(string task, CancellationToken ct);
}

/// <summary>
/// A detached run resolves itself (epoch 3 E5 s4 t5; spec F and G): the grace, three attempts, one clock, then <c>good_enough</c> with the open findings named and a notice — and the main AI can still be first.
/// </summary>
/// <remarks>
/// <para><b>One look is one step.</b> <see cref="StepAsync"/> reads the pending file, the session and the resolver's jobs, asks the pure clock (<see cref="ResolutionClock"/>) what to do and does that ONE thing; <see cref="RunAsync"/> loops it, waiting on the clock's own provider, so a test moves the
/// time and never waits for it.</para>
/// <para><b>A round with no finding has no grace and no resolver</b> (S6-R5): the session still awaits its resolve, and the run resolves it at the first look with an empty list of decisions (<see cref="CleanAsync"/>), <c>by: resolver</c> with nothing decided and nothing open — no job, no <c>good_enough</c>, no notice.</para>
/// <para><b>The first valid write wins.</b> A round that the session shows resolved is never resolved again: a main AI that resolved inside the grace makes no resolver job (X4), and an answer that arrives after it is not applied (X5). The record is written AFTER the gate took the resolve and BEFORE the
/// pending file goes (<see cref="PendingResolutions.Close"/>); a restart that finds the round resolved and the pending file still there closes it by what the pending file says was being done (an attempt being applied: <c>resolver</c>; the good-enough close: <c>good_enough</c>; else <c>main</c>).</para>
/// <para><b>good_enough</b> closes the round through <c>resolve</c> with ONE fixed sentence for each finding (<see cref="OpenSentence"/>) — a reasoned reject, because the gate needs a decision for each — and writes the record with the findings as OPEN, never as rejected. The notice
/// <c>work-task-good-enough</c> is written when the record is, one time for the task. A resolver job still live at the end of the clock is cancelled first.</para>
/// </remarks>
internal sealed class SelfResolution(
    string runJobId,
    string repoPath,
    PendingResolutions store,
    TaskGate gate,
    IResolverJobs jobs,
    Func<ServerNotice, bool> notice,
    TimeProvider clock,
    ResolutionSettings settings,
    Func<PendingResolution, TaskGateRequest> nextRound) : ISelfResolving
{
    /// <summary>The one sentence a finding is closed with when the detached run could not resolve it. The run's record lists the finding as open.</summary>
    public const string OpenSentence = "not resolved by the detached run, the finding is open";

    private const string Applying = "applying";
    private const string Answered = "answered";
    private const string GoodEnoughMark = "good-enough";

    /// <summary>How often a waiting run looks again.</summary>
    public TimeSpan PollEvery { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>Looks at the task until its round is resolved (by the main AI, by the resolver, or good enough), then answers.</summary>
    public async Task<SelfStep> RunAsync(string task, CancellationToken ct)
    {
        while (true)
        {
            var step = await StepAsync(task, ct);
            if (step is not SelfStep.Waiting waiting)
            {
                return step;
            }

            await Task.Delay(waiting.For < PollEvery ? waiting.For : PollEvery, clock, ct);
        }
    }

    /// <summary>One look, and the one thing it calls for.</summary>
    public async Task<SelfStep> StepAsync(string task, CancellationToken ct)
    {
        if (!PendingResolutions.IsStoryNode(task))
        {
            return new SelfStep.Gone();
        }

        if (store.Read(task) is not { } pending)
        {
            return File.Exists(store.PendingFile(task)) ? new SelfStep.NotReadable(Path.GetFileName(store.PendingFile(task))) : new SelfStep.Gone();
        }

        if (JobIdOf(pending.Branch) is not { } jobId)
        {
            return new SelfStep.NotReadable(Path.GetFileName(store.PendingFile(task)));
        }

        var now = clock.GetUtcNow();
        var state = gate.RoundOf(repoPath, jobId, pending);
        if (state is not TaskGateRoundState.Awaits)
        {
            return await ClosedElsewhereAsync(pending, jobId, ct);
        }

        if (pending.Findings.Count == 0)
        {
            // S6-R5: a round with NO finding has nothing to decide. The session still awaits its resolve, so the run resolves it at once with an empty list — no grace for a main AI, no resolver job, no good_enough, no notice.
            return await CleanAsync(pending, jobId, now, ct);
        }

        var (refreshed, notWritten) = await RefreshedAsync(pending, now, ct);
        if (notWritten.Length > 0)
        {
            return new SelfStep.Failed(notWritten);
        }

        pending = refreshed;
        var states = pending.Resolver.Attempts.Select(StateOf).ToList();
        var answer = ResolutionClock.Decide(settings, now - Moment(pending.At, now), Moment(pending.Resolver.FirstAskedAt) is { } first ? now - first : null, states);

        return answer switch
        {
            ClockAnswer.Wait wait => new SelfStep.Waiting(wait.For),
            ClockAnswer.Ask => await AskAsync(pending, now, ct),
            ClockAnswer.Apply => await ApplyAsync(pending, jobId, now, ct),
            ClockAnswer.GoodEnough good => await GoodEnoughAsync(pending, jobId, good.Why, now, ct),
            _ => new SelfStep.Waiting(PollEvery),
        };
    }

    // ---------- the attempts ----------

    private static ResolverAttemptState StateOf(ResolverAttempt attempt) =>
        attempt.EndedAt.Length == 0 ? ResolverAttemptState.Live : attempt.Outcome == Answered ? ResolverAttemptState.Answered : ResolverAttemptState.Failed;

    /// <summary>
    /// The answer of a write of the pending file as a sentence: empty when it held. <c>store.Update</c> answers false when the file cannot be read or the change is refused, and can throw for the disk: both are a sentence here, never dropped (E5-S30).
    /// </summary>
    private string Saved(string task, Func<PendingResolution, PendingResolution> change, string what)
    {
        try
        {
            return store.Update(task, change) ? string.Empty : $"the pending file of {task} could not be written ({what}): it cannot be read, or the change was refused";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the pending file of {task} could not be written ({what}): {Redaction.SafeText(e.Message, 300)}";
        }
    }

    /// <summary>The attempts whose jobs have ended are marked ended, with how they ended; the pending file says it. The second member is the sentence of a write that did not hold (empty when it did).</summary>
    private async Task<(PendingResolution Pending, string NotWritten)> RefreshedAsync(PendingResolution pending, DateTimeOffset now, CancellationToken ct)
    {
        var ids = pending.Findings.Select(f => f.Id).ToList();
        var changed = false;
        var attempts = new List<ResolverAttempt>();
        var last = pending.Resolver.LastAnswer;
        foreach (var attempt in pending.Resolver.Attempts)
        {
            if (attempt.EndedAt.Length > 0 || attempt.JobId.Length == 0 || await jobs.ReadAsync(attempt.JobId, ct) is not { Live: false } view)
            {
                attempts.Add(attempt);

                continue;
            }

            var valid = view.Succeeded && ResolverOutput.ReadResult(view.ResultJson, ids) is ResolverRead.Valid;
            attempts.Add(attempt with { EndedAt = now.ToString("O", CultureInfo.InvariantCulture), Outcome = valid ? Answered : $"failed: {view.Stop}" });
            last = valid ? last : $"{view.Stop}: {view.Reason}";
            changed = true;
        }

        if (!changed)
        {
            return (pending, string.Empty);
        }

        var refreshed = pending with { Resolver = pending.Resolver with { Attempts = attempts, LastAnswer = last } };
        var said = Saved(pending.Task, _ => refreshed, "the ended attempts");

        return said.Length > 0 ? (refreshed, said) : (store.Read(pending.Task) ?? refreshed, string.Empty);
    }

    private async Task<SelfStep> AskAsync(PendingResolution pending, DateTimeOffset now, CancellationToken ct)
    {
        // The clock starts at the first TRY, written before the start is made: a start the cap refuses is waited for inside it. A stamp that cannot be written means no job is started and the clock never began (E5-S30).
        var stamped = pending.Resolver.FirstAskedAt.Length == 0 ? pending with { Resolver = pending.Resolver with { FirstAskedAt = now.ToString("O", CultureInfo.InvariantCulture) } } : pending;
        if (!ReferenceEquals(stamped, pending) && Saved(pending.Task, _ => stamped, "the time of the first ask") is { Length: > 0 } stampFailed)
        {
            return new SelfStep.Failed($"{stampFailed}; no resolver job was started, and the clock of the resolver did not begin");
        }

        var started = await jobs.StartAsync(repoPath, runJobId, pending.Task, ct);
        var at = now.ToString("O", CultureInfo.InvariantCulture);
        var notWritten = string.Empty;
        switch (started)
        {
            case ResolverStart.Started live:
                notWritten = Saved(pending.Task, current => current with { Resolver = current.Resolver with { Attempts = [.. current.Resolver.Attempts, new ResolverAttempt(live.JobId, at, string.Empty, string.Empty)] } }, "the attempt");
                if (notWritten.Length > 0)
                {
                    // The job runs and is paid, and nothing counts it: it is cancelled, and the sentence says so.
                    return new SelfStep.Failed($"{notWritten}; the resolver job {live.JobId} that was started for this attempt {await CancelledAsync(live.JobId, ct)}");
                }

                break;
            case ResolverStart.Refused refused:
                notWritten = Saved(pending.Task, current => current with
                {
                    Resolver = current.Resolver with { Attempts = [.. current.Resolver.Attempts, new ResolverAttempt(string.Empty, at, at, "failed: start refused")], LastAnswer = $"start refused: {refused.Sentence}" },
                }, "the refused attempt");
                break;
            case ResolverStart.RefusedByCap cap when stamped.Resolver.LastAnswer != $"start waits: {cap.Sentence}":
                notWritten = Saved(pending.Task, current => current with { Resolver = current.Resolver with { LastAnswer = $"start waits: {cap.Sentence}" } }, "the wait for the cap");
                break;
        }

        return notWritten.Length > 0 ? new SelfStep.Failed(notWritten) : new SelfStep.Waiting(PollEvery);
    }

    /// <summary>Cancels a job and says how it went, in a clause of a sentence: it never throws for the job's sake.</summary>
    private async Task<string> CancelledAsync(string jobId, CancellationToken ct)
    {
        try
        {
            await jobs.CancelAsync(jobId, ct);

            return "was cancelled";
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return $"could not be cancelled: {Redaction.SafeText(e.Message, 300)}";
        }
    }

    // ---------- a round with no finding ----------

    /// <summary>
    /// A code round with no finding (S6-R5; the lead decided it is a bug fix): resolved at once with an empty list of decisions, through the round-checked door (<see cref="TaskGate.ResolveOnlyAsync(string, string, IReadOnlyList{ResolvedDecision}, PendingResolution, CancellationToken)"/>: only when the session
    /// is at THIS round and it awaits). The record is <c>resolver</c> — the nearest of the three words the spec allows: the run resolved it itself, with no decision and no job — and holds no decision and no open finding. What follows is read from the gate as for any resolved round (the stage advances).
    /// No resolver job is started and no notice is written. A round that is not the one that awaits any more (the main AI was first, or the session moved on) is closed as it is for any pending round (<see cref="ClosedElsewhereAsync"/>).
    /// </summary>
    private async Task<SelfStep> CleanAsync(PendingResolution pending, string jobId, DateTimeOffset now, CancellationToken ct)
    {
        var resolved = await gate.ResolveOnlyAsync(repoPath, jobId, [], pending, ct);
        if (resolved is TaskGateResolve.NotApplied notApplied)
        {
            return gate.RoundOf(repoPath, jobId, pending) is not TaskGateRoundState.Awaits
                ? await ClosedElsewhereAsync(pending, jobId, ct)
                : new SelfStep.Failed($"the round of {pending.Task} has no finding, and the gate did not take its resolve: {Redaction.SafeText(notApplied.Sentence, 300)}");
        }

        return await SettledAsync(store.Close(pending.Task, ResolvedBy.Resolver, [], []), pending, () => gate.AfterResolveAsync(repoPath, jobId, [], new HashSet<string>(StringComparer.Ordinal), nextRound(pending), ct), string.Empty, now);
    }

    // ---------- applying, and good enough ----------

    private async Task<SelfStep> ApplyAsync(PendingResolution pending, string jobId, DateTimeOffset now, CancellationToken ct)
    {
        var attempt = pending.Resolver.Attempts.First(a => StateOf(a) == ResolverAttemptState.Answered);
        var view = await jobs.ReadAsync(attempt.JobId, ct);
        var ids = pending.Findings.Select(f => f.Id).ToList();
        if (ResolverOutput.ReadResult(view.ResultJson, ids) is not ResolverRead.Valid valid)
        {
            return Mark(pending.Task, attempt.JobId, "failed: the result is not a valid output", "the result of the resolver job is not a valid output") is { Length: > 0 } markFailed ? new SelfStep.Failed(markFailed) : new SelfStep.Waiting(PollEvery);
        }

        var decisions = valid.Decisions.Select(d => new ResolvedDecision(d.Id, d.Decision, d.Reason)).ToList();
        if (Mark(pending.Task, attempt.JobId, Applying, string.Empty) is { Length: > 0 } applyingFailed)
        {
            // nothing was sent to the gate yet: the next look tries again
            return new SelfStep.Failed(applyingFailed);
        }

        var resolved = await gate.ResolveOnlyAsync(repoPath, jobId, decisions, pending, ct);
        if (resolved is TaskGateResolve.NotApplied notApplied)
        {
            // A resolve that the gate did not take: if the round is not the one that awaits any more (E5-M10), what the session kept for it is what the record says; else the answer is spent.
            var after = gate.RoundOf(repoPath, jobId, pending);
            if (after is not TaskGateRoundState.Awaits)
            {
                return await ClosedElsewhereAsync(pending, jobId, ct);
            }

            return Mark(pending.Task, attempt.JobId, "failed: not applied", $"not applied: {notApplied.Sentence}") is { Length: > 0 } spentFailed ? new SelfStep.Failed(spentFailed) : new SelfStep.Waiting(PollEvery);
        }

        // The record first, then what follows (a next round may be asked for, and takes its time): a process that ends in between has the round resolved and recorded.
        var accepted = decisions.Where(d => d.Decision == "accept").Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        var findings = pending.Findings.Select(f => new TaskGateFinding(f.Id, f.Severity, f.Title)).ToList();

        return await SettledAsync(store.Close(pending.Task, ResolvedBy.Resolver, decisions, []), pending, () => gate.AfterResolveAsync(repoPath, jobId, findings, accepted, nextRound(pending), ct), string.Empty, now);
    }

    private async Task<SelfStep> GoodEnoughAsync(PendingResolution pending, string jobId, string why, DateTimeOffset now, CancellationToken ct)
    {
        if (await CancelLiveAsync(pending, now, ct) is { Length: > 0 } cancelFailed)
        {
            return new SelfStep.Failed(cancelFailed);
        }

        var latest = store.Read(pending.Task) ?? pending;
        // The mark is written BEFORE the gate is asked: a process that ends after the gate took the close and before the record finds it and closes the round the same way.
        if (Saved(pending.Task, current => current with { Resolver = current.Resolver with { LastAnswer = $"{GoodEnoughMark}: {why}" } }, "the mark of the good-enough close") is { Length: > 0 } markFailedAtEnd)
        {
            return new SelfStep.Failed(markFailedAtEnd);
        }

        var decisions = latest.Findings.Select(f => new ResolvedDecision(f.Id, "reject", OpenSentence)).ToList();
        var resolved = await gate.ResolveOnlyAsync(repoPath, jobId, decisions, latest, ct);
        if (resolved is TaskGateResolve.NotApplied && gate.RoundOf(repoPath, jobId, latest) is var after and not TaskGateRoundState.Awaits)
        {
            return await ClosedElsewhereAsync(pending, jobId, ct);
        }

        return await SettledAsync(store.Close(pending.Task, ResolvedBy.GoodEnough, [], latest.Findings), latest, null, resolved is TaskGateResolve.NotApplied said ? said.Sentence : string.Empty, now);
    }

    /// <summary>The result of a close as a step: the record, the notice of a good_enough (one time: only the close that wrote the record writes it), and what follows when <paramref name="after"/> says (never for a close that found the record already there).</summary>
    private async Task<SelfStep> SettledAsync(CloseResult result, PendingResolution pending, Func<Task<TaskGateNext>>? after, string gateSaid, DateTimeOffset now)
    {
        switch (result)
        {
            case CloseResult.Closed closed:
                var problems = new List<string>();
                if (closed.Record.By == ResolvedBy.GoodEnough && !notice(WorkNotices.GoodEnough(runJobId, pending.Task, closed.Record.Open, gateSaid, now.UtcDateTime)))
                {
                    problems.Add($"the notice {ServerNoticeCodes.WorkTaskGoodEnough} was not written (the notices file has no room, or the write failed): the person was not told");
                }

                if (closed.Record.By == ResolvedBy.Resolver && RejectedGating(pending, closed.Record) is { Count: > 0 } rejected)
                {
                    // the resolver rejected findings that gate: that can make the next round pass, so the person is told (E5-S25)
                    if (!notice(WorkNotices.ResolverRejectedGating(runJobId, pending.Task, rejected, now.UtcDateTime)))
                    {
                        problems.Add($"the notice {ServerNoticeCodes.WorkResolverRejectedGating} was not written (the notices file has no room, or the write failed): the person was not told");
                    }
                }

                return new SelfStep.Closed(closed.Record, after is null ? null : await after(), string.Join("; ", problems));
            case CloseResult.AlreadyResolved already:
                return new SelfStep.Closed(already.Record, null);
            default:
                return new SelfStep.Waiting(PollEvery);
        }
    }

    /// <summary>The findings of the round that gate (blocking or major) and that the resolver rejected in <paramref name="record"/>.</summary>
    private static List<PendingFinding> RejectedGating(PendingResolution pending, ResolutionRecord record) =>
        [.. record.Decisions.Where(d => d.Decision == "reject").Select(d => pending.Findings.FirstOrDefault(f => f.Id == d.Id)).OfType<PendingFinding>().Where(f => f.Severity is "blocking" or "major")];

    /// <summary>
    /// The round of the pending file is not the one that awaits any more: it was resolved (by the resolver whose answer was being applied, by the run's good-enough close that a restart found, or by the main AI) or the session is at another round (E5-M10). Who did it is read from
    /// what the SESSION kept for the round, never from a mark of the run: the rejections are the resolver's own only when they are its decisions (the same findings, the same reasons), and are the good-enough close only when every finding is kept with the one fixed sentence; in every
    /// other case the main AI resolved it, and the record holds the decisions that the session shows. A session at another round applies nothing: the old round is closed <c>main</c>.
    /// </summary>
    private async Task<SelfStep> ClosedElsewhereAsync(PendingResolution pending, string jobId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        // An attempt whose job ended is marked ended first, so that only a job that is still live is cancelled.
        var (refreshed, notWritten) = await RefreshedAsync(pending, now, ct);
        if (notWritten.Length > 0 || await CancelLiveAsync(refreshed, now, ct) is { Length: > 0 })
        {
            return new SelfStep.Failed(notWritten.Length > 0 ? notWritten : $"a live resolver job of {pending.Task} could not be cancelled and written down");
        }

        var latest = store.Read(pending.Task) ?? pending;
        // Asked AFTER the cancel: a resolve of the main AI can land while a job is being cancelled.
        var state = gate.RoundOf(repoPath, jobId, latest);
        if (state is TaskGateRoundState.AnotherRound another)
        {
            return await SettledAsync(store.Close(pending.Task, ResolvedBy.Main, [], []), latest, () => Task.FromResult<TaskGateNext>(new TaskGateNext.NotApplied(another.Why)), string.Empty, now);
        }

        if (state is not TaskGateRoundState.Resolved resolved)
        {
            return new SelfStep.Waiting(PollEvery);
        }

        var kept = resolved.DecisionsFor(latest.Findings);
        var findings = TaskGate.FindingsOf(latest);
        if (latest.Resolver.Attempts.FirstOrDefault(a => a.Outcome == Applying) is { } applying
            && ResolverOutput.ReadResult((await jobs.ReadAsync(applying.JobId, ct)).ResultJson, latest.Findings.Select(f => f.Id).ToList()) is ResolverRead.Valid valid)
        {
            var decided = valid.Decisions.Select(d => new ResolvedDecision(d.Id, d.Decision, d.Reason)).ToList();
            if (SameDecisions(kept, decided))
            {
                return await SettledAsync(store.Close(pending.Task, ResolvedBy.Resolver, decided, []), latest, () => gate.AfterResolveAsync(repoPath, jobId, findings, TaskGate.AcceptedIds(decided), nextRound(latest), ct), string.Empty, now);
            }
        }

        if (latest.Findings.Count > 0 && kept.All(d => d.Decision == "reject" && Same(d.Reason, OpenSentence)))
        {
            return await SettledAsync(store.Close(pending.Task, ResolvedBy.GoodEnough, [], latest.Findings), latest, null, string.Empty, now);
        }

        return await SettledAsync(store.Close(pending.Task, ResolvedBy.Main, kept, []), latest, () => gate.AfterResolveAsync(repoPath, jobId, findings, TaskGate.AcceptedIds(kept), nextRound(latest), ct), string.Empty, now);
    }

    /// <summary>The decisions of the resolver are what the session kept: the same decision for each finding, and for a reject the same reason.</summary>
    private static bool SameDecisions(IReadOnlyList<ResolvedDecision> kept, IReadOnlyList<ResolvedDecision> decided) =>
        kept.Count == decided.Count
        && kept.All(k => decided.FirstOrDefault(d => d.Id == k.Id) is { } d && d.Decision == k.Decision && (k.Decision == "accept" || Same(k.Reason, d.Reason)));

    /// <summary>Two reasons are the same when they are after the redaction pass (the session and the record both keep them through it) and a trim.</summary>
    private static bool Same(string a, string b) => Redaction.SafeText(a, 2000).Trim() == Redaction.SafeText(b, 2000).Trim();

    /// <summary>The live resolver jobs of the task are cancelled (the cancel of E1) and marked: before the task goes on, no resolver is left running for it.</summary>
    private async Task<string> CancelLiveAsync(PendingResolution pending, DateTimeOffset now, CancellationToken ct)
    {
        var notWritten = string.Empty;
        foreach (var attempt in pending.Resolver.Attempts.Where(a => a.EndedAt.Length == 0 && a.JobId.Length > 0))
        {
            await jobs.CancelAsync(attempt.JobId, ct);
            var said = Mark(pending.Task, attempt.JobId, "cancelled", string.Empty, now);
            notWritten = notWritten.Length > 0 ? notWritten : said;
        }

        return notWritten;
    }

    private string Mark(string task, string attemptJobId, string outcome, string lastAnswer, DateTimeOffset? endedAt = null) =>
        Saved(task, current => current with
        {
            Resolver = current.Resolver with
            {
                Attempts = [.. current.Resolver.Attempts.Select(a => a.JobId == attemptJobId ? a with { Outcome = outcome, EndedAt = a.EndedAt.Length == 0 && endedAt is { } at ? at.ToString("O", CultureInfo.InvariantCulture) : a.EndedAt } : a)],
                LastAnswer = lastAnswer.Length > 0 ? lastAnswer : current.Resolver.LastAnswer,
            },
        }, $"the attempt is marked {outcome}");

    private static string? JobIdOf(string branch) =>
        branch.StartsWith("coder/", StringComparison.Ordinal) && RoleJobIds.IsValid(branch["coder/".Length..]) ? branch["coder/".Length..] : null;

    private static DateTimeOffset? Moment(string text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) ? at : null;

    private static DateTimeOffset Moment(string text, DateTimeOffset otherwise) => Moment(text) ?? otherwise;
}
