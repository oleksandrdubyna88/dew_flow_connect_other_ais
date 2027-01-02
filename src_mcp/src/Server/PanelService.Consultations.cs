using System.Text.Json.Nodes;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>One call of <c>cons</c>, as the tool takes it.</summary>
/// <param name="Step">A word of <see cref="ConsultSteps.Owable"/>, or empty when the caller is stuck.</param>
/// <param name="Branch">Whose session a step belongs to; empty is the branch the checkout is on.</param>
/// <param name="Plan">The written plan, for <see cref="ConsultSteps.AfterPlan"/> only.</param>
internal sealed record ConsultCallInput(string RepoPath, string Problem, string SuspectedFiles, string ConsultationId)
{
    public string WorkItem { get; init; } = string.Empty;

    public string Step { get; init; } = string.Empty;

    public string Branch { get; init; } = string.Empty;

    public PlanInput Plan { get; init; } = new(string.Empty, string.Empty, string.Empty);
}

/// <summary>
/// The consultations the work owes (issue #1266): which one is due, the call that has it, the line it leaves in the log, and the refusal of
/// the calls that come without it.
/// </summary>
/// <remarks>
/// The rules are <see cref="ConsultDuties"/>, pure; this part reads the session, hands over the plan or the drawing, and writes the duty under
/// the session's claim when the call has ended.
/// </remarks>
public sealed partial class PanelService
{
    /// <summary>How long a call that ended waits for the session before it gives up on writing its duty: another call may hold it for a moment.</summary>
    private static readonly TimeSpan DutyWait = TimeSpan.FromSeconds(10);

    internal ConsultationService ConsultationsService => _consultations;

    /// <summary>Where a call stands when it begins: compared again when it ends, so a late answer never settles the next drawing.</summary>
    /// <param name="SessionPath">The path the session is kept under; the caller may have named a folder inside it.</param>
    private sealed record Standing(string RepoPath, string Branch, string SessionPath, PersistedSession? Session, string Step, int File, bool Named)
    {
        public string SessionId => Session?.State.SessionId ?? string.Empty;
    }

    internal async Task<string> ConsultAsync(ConsultCallInput input, CancellationToken ct = default)
    {
        var (item, itemRefusal) = WorkItems.Check(input.WorkItem);
        if (itemRefusal.Length > 0)
        {
            return Error(itemRefusal);
        }

        var standing = await StandingAsync(input, ct);
        var (ask, refusal) = standing.Named ? await StepOfAsync(standing, input, ct) : (null, string.Empty);
        if (refusal.Length > 0)
        {
            return Error(refusal);
        }

        var trace = new CallTrace(ask);
        var started = DateTime.UtcNow;
        var callId = ConsultationStore.NewId();
        try
        {
            var reply = await _consultations.AskAsync(input.RepoPath, input.Problem, input.SuspectedFiles, input.ConsultationId, ct, item, trace);
            LogCall(callId, standing, input.Problem, started, trace);

            return standing.Named ? await WithDutyAsync(reply, callId, standing, input.Problem, trace) : reply;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            trace.Withdrawn();
            LogCall(callId, standing, input.Problem, started, trace);

            throw;
        }
    }

    private async Task<Standing> StandingAsync(ConsultCallInput input, CancellationToken ct)
    {
        var (repo, _) = await _context.TopLevelAsync(input.RepoPath, ct);
        var root = repo.Length > 0 ? repo : input.RepoPath;
        var branch = input.Branch.Trim() is { Length: > 0 } named ? named : await BranchOfAsync(repo, ct);
        var step = input.Step.Trim().ToLowerInvariant();
        var at = new Standing(root, branch, root, Session: null, step.Length > 0 ? step : ConsultSteps.Of(null), File: 0, Named: step.Length > 0);

        return SessionOf(root, input.RepoPath, branch) is { } session ? In(at, session) : at;
    }

    private PersistedSession? SessionOf(string root, string named, string branch) =>
        branch.Length == 0 ? null : _store.Load(root, branch) ?? _store.Load(named, branch);

    private Standing In(Standing at, PersistedSession session) => at with
    {
        SessionPath = session.State.RepoPath,
        Session = session,
        Step = at.Named ? at.Step : ConsultSteps.Of(session.State),
        File = ConsultDuties.FileOf(PlaceOf(session), at.Named ? at.Step : string.Empty),
    };

    /// <summary>The branch the checkout is on; nothing for a folder that is no checkout.</summary>
    private async Task<string> BranchOfAsync(string repo, CancellationToken ct)
    {
        if (repo.Length == 0)
        {
            return string.Empty;
        }

        try
        {
            return (await _context.HeadAsync(repo, ct)).Branch;
        }
        catch (ContextException)
        {
            return string.Empty; // the call itself says what git refused
        }
    }

    /// <summary>What a named step adds to the question, or why it may not be asked now. Nothing has been sent yet.</summary>
    private async Task<(StepAsk? Ask, string Refusal)> StepOfAsync(Standing at, ConsultCallInput input, CancellationToken ct)
    {
        if (at.Session is not { } session)
        {
            return (null, $"no session for this repo+branch ('{at.Branch}') — call open first; a step belongs to a session. Without a step, cons needs none");
        }

        if (ConsultDuties.AskRefusal(PlaceOf(session), session.Duties, at.Step, input.Problem) is { Length: > 0 } refusal)
        {
            return (null, refusal);
        }

        var (material, unreadable) = await MaterialAsync(at, input, session, ct);

        return unreadable.Length > 0
            ? (null, unreadable)
            : (new StepAsk(ConsultStepPrompt.For(at.Step), material.Length > 0 ? ConsultStepPrompt.MaterialName(at.Step) : string.Empty, material), string.Empty);
    }

    private async Task<(string Material, string Refusal)> MaterialAsync(Standing at, ConsultCallInput input, PersistedSession session, CancellationToken ct)
    {
        if (ConsultSteps.GateOf(at.Step) is { } gate)
        {
            var file = Path.Combine(GateFiles.FolderOf(_settings.DataDir, session.State.SessionId, gate, at.File), "variants.reviewed.json");

            return (File.Exists(file) ? SharedRead.Text(file) : string.Empty, string.Empty);
        }

        if (at.Step == ConsultSteps.GateManual)
        {
            return (_manual.ChecksOf(session), string.Empty);
        }

        return at.Step == ConsultSteps.AfterPlan ? await PlanOfAsync(at, input, ct) : (string.Empty, string.Empty);
    }

    private async Task<(string Material, string Refusal)> PlanOfAsync(Standing at, ConsultCallInput input, CancellationToken ct) =>
        await PlanInputs.PrepareAsync(
            input.Plan with { WorkItem = input.WorkItem.Trim() }, at.RepoPath, at.Branch, TipResolver ?? _worktrees.ResolveShaAsync, _launcher, ct,
            limits: () => DeviceLimits.From(DeviceLimits.Layered(_settings.DataDir, _environment))) switch
        {
            PlanInputOutcome.Ready { Text: var text } => (text, string.Empty),
            PlanInputOutcome.Refused { Sentence: var sentence } => (string.Empty, $"{ConsultSteps.AfterPlan} is asked over the written plan: {sentence}"),
            _ => throw new InvalidOperationException("the union is closed"),
        };

    /// <summary>One line in the log for a call that got past its own input, whoever answered it.</summary>
    private void LogCall(string callId, Standing at, string problem, DateTime started, CallTrace trace)
    {
        if (!trace.Counts)
        {
            return;
        }

        var record = trace.Members.Select(member => member.Id.Length > 0 ? _consultations.Store.Read(member.Id) : null).FirstOrDefault(found => found is not null);
        _projection.Write(
            db => ConsultCallsTable.Record(db, new ConsultCallRow(
                callId, ConsultCallRow.Cons, at.Step, at.Named, at.SessionId, at.SessionPath, at.Branch, _consultations.CallerKind,
                at.Session?.Caller?.Model ?? string.Empty, ConsultationStore.Stamp(started), ConsultationStore.Stamp(DateTime.UtcNow), ConsultantPrompt.BoundedProblem(problem))
            {
                ConsultationId = trace.ConsultationId,
                Turn = trace.Members.Select(member => member.Turn).DefaultIfEmpty(0).Max(),
                Kind = record?.Kind ?? ConsultKinds.Stuck,
                Plan = record?.Plan ?? string.Empty,
                Epics = record?.Epics ?? string.Empty,
                Models = trace.Rows(),
            }),
            "the consultation's call");
    }

    /// <summary>At which step a question of <c>consask</c> was put: its session's, or none of them for a document, a feature or no session.</summary>
    private (string Step, string CallerModel) PlaceOf(QuestionConsultRecord record)
    {
        var session = _store.Load(record.RepoPath, record.Branch);

        return session is not null && session.State.SessionId == record.SessionId
            ? (ConsultSteps.Of(session.State), session.Caller?.Model ?? string.Empty)
            : (ConsultSteps.Other, string.Empty);
    }

    // ---------- the duty ----------

    /// <summary>The reply with what the call came to for its step, and what to do next.</summary>
    private async Task<string> WithDutyAsync(string reply, string callId, Standing at, string problem, CallTrace trace)
    {
        if (!trace.Counts)
        {
            return reply;
        }

        var state = trace.DutyState();
        var settled = state.Length > 0 && await SettleAsync(at, new ConsultDuty(
            at.Step, at.File, state, callId, ConsultationStore.Stamp(DateTime.UtcNow), ConsultDuties.HashOf(problem))
        { Said = state == ConsultDutyStates.Answered ? string.Empty : trace.NotHeard() });

        return WithStep(reply, at.Step, settled, settled ? NextAfter(at, state) : NotSettled(at.Step, state));
    }

    private static string NotSettled(string step, string state) => state.Length == 0
        ? $"{step} is still owed: the answer was withheld or the call was withdrawn. Call cons again with a new consultation."
        : $"{step} was not recorded: the session moved on or is busy. Call status to see what is owed now.";

    private string NextAfter(Standing at, string state)
    {
        var heard = state == ConsultDutyStates.NotAnswered ? "Nobody answered; that is in the log and does not stop you. " : "Verify each answer before you act on it. ";

        return heard + (at.Step switch
        {
            ConsultSteps.BeforePlan => "Now write the plan. " + ConsultDuties.Instruction(ConsultSteps.AfterPlan),
            ConsultSteps.AfterPlan => "Now correct the plan where the answers convince you, then call review_plan.",
            ConsultSteps.GateManual => "Now correct the tests where the answers convince you, then call show_manual_tests.",
            _ => "Now correct the file where the answers convince you, then call show_variants.",
        });
    }

    private static string WithStep(string reply, string step, bool settled, string next)
    {
        try
        {
            if (JsonNode.Parse(reply) is not JsonObject json)
            {
                return reply;
            }

            json["step"] = new JsonObject { ["step"] = step, ["settled"] = settled, ["next"] = next };

            return json.ToJsonString();
        }
        catch (System.Text.Json.JsonException)
        {
            return reply;
        }
    }

    /// <summary>
    /// Writes the duty into the session it was asked for, under the session's claim. False when the session is another one now, has moved past
    /// the step, or stayed busy: the call is in the log all the same.
    /// </summary>
    private async Task<bool> SettleAsync(Standing at, ConsultDuty had)
    {
        using var claim = await ClaimAsync(at);
        if (claim is null || _store.Load(at.SessionPath, at.Branch) is not { Duties: { } duties } now || !StillThere(now, at))
        {
            return false;
        }

        _store.Save(now with { Duties = ConsultDuties.With(duties, had) });

        return true;
    }

    private bool StillThere(PersistedSession now, Standing at) =>
        now.State.SessionId == at.SessionId && PlaceOf(now) is var place && ConsultDuties.AskableNow(place).Contains(at.Step) && ConsultDuties.FileOf(place, at.Step) == at.File;

    /// <summary>The session with the round of manual tests that would be shown next: that number is in the record of the tests, not in the session.</summary>
    private ConsultPlace PlaceOf(PersistedSession session) => _manual.PlaceOf(session);

    private async Task<SessionClaim?> ClaimAsync(Standing at)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            if (SessionClaim.TryTake(_settings.DataDir, at.SessionPath, at.Branch) is { } claim)
            {
                return claim;
            }

            if (waited.Elapsed >= DutyWait)
            {
                return null;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), CancellationToken.None);
        }
    }

    // ---------- the refusals, and the next step ----------

    /// <summary>Why the first plan round may not begin yet, or nothing.</summary>
    private string PlanRefusal(string repoPath, string branch) =>
        _settings.OwesConsultations && _store.Load(repoPath, branch) is { } session && ConsultDuties.NoPlanRoundYet(session.State)
            ? ConsultDuties.Refusal(session.State, session.Duties)
            : string.Empty;

    /// <summary>Why this gate's new page may not be shown yet, or nothing.</summary>
    private string ShowRefusal(PersistedSession session) =>
        _settings.OwesConsultations ? ConsultDuties.Refusal(session.State, session.Duties) : string.Empty;

    /// <summary>The consultation owed now, as an instruction; empty when none is.</summary>
    private string OwedStep(PersistedSession session) =>
        _settings.OwesConsultations ? ConsultDuties.Instruction(ConsultDuties.Owed(PlaceOf(session), session.Duties)) : string.Empty;

    /// <summary>
    /// Why a new round of manual tests may not be shown yet, or nothing. Work that this checkout has no session for owes nothing: a step belongs to a session, and the tests of another
    /// agent's work must not be stuck.
    /// </summary>
    private string ManualRefusal(ManualTests.ManualPlace at, Core.ManualTests.ManualHistory history) =>
        _settings.OwesConsultations && _store.Load(at.RepoPath, history.Record.Branch) is { } session && session.State.SessionId == history.Record.SessionId
            ? ConsultDuties.Refusal(PlaceOf(session) with { ManualWaits = false }, session.Duties)
            : string.Empty;

    /// <summary>Whom nobody heard before this plan, for the plan round's own line about what was not reviewed.</summary>
    private string NotHeardBeforeThePlan(PersistedSession session) =>
        _settings.OwesConsultations && ConsultDuties.NoPlanRoundYet(session.State)
        && ConsultDuties.NotHeard(session.State, session.Duties, ConsultSteps.BeforePlan, ConsultSteps.AfterPlan) is { Length: > 0 } said
            ? "; " + said
            : string.Empty;

    /// <summary>The page's lines about its review, with the consultants nobody heard.</summary>
    private IReadOnlyList<string> ReviewLines(PersistedSession session, GateKind gate)
    {
        var lines = ReviewLines(session, _settings.GateLanguage);

        return _settings.OwesConsultations && ConsultDuties.NotHeard(session.State, session.Duties, ConsultSteps.OfGate(gate)) is { Length: > 0 } said ? [.. lines, said] : lines;
    }
}
