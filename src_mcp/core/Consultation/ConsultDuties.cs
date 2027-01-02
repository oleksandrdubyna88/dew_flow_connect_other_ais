using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Core.Consultation;

/// <summary>How far one owed consultation came. The words are the ones <c>consultStats</c> carries.</summary>
public static class ConsultDutyStates
{
    public const string NotAnswered = "not_answered";
    public const string Partly = "partly";
    public const string Answered = "answered";

    /// <summary>Only for a reader: coai asks for it and it was not had yet.</summary>
    public const string NotYet = "not_yet";

    /// <summary>Only for a reader: this work does not need it.</summary>
    public const string NotNeeded = "not_needed";

    internal static int Rank(string state) => state switch
    {
        Answered => 3,
        Partly => 2,
        NotAnswered => 1,
        _ => 0,
    };
}

/// <summary>One consultation a session owed and had: which step, for which file of a gate, and what came of it.</summary>
/// <param name="Step">One of <see cref="ConsultSteps.Owable"/>.</param>
/// <param name="File">The number of the gate's file; 0 for the steps of the plan.</param>
/// <param name="State">One of <see cref="ConsultDutyStates"/>; it only goes up.</param>
/// <param name="CallId">The call in the log that settled it.</param>
/// <param name="Utc">When that call ended.</param>
/// <param name="ProblemHash">What was asked, hashed: one text does not serve two steps.</param>
public sealed record ConsultDuty(string Step, int File, string State, string CallId, string Utc, string ProblemHash)
{
    /// <summary>Who did not answer and why, in words for the next round and the gate's page; empty when everyone answered.</summary>
    public string Said { get => field ?? string.Empty; init; } = string.Empty;
}

/// <summary>Where a work stands for its consultations: the session, and the round of manual tests that would be shown next.</summary>
/// <param name="ManualRound">The place of the next round among all rounds of the session; 0 when nothing waits for a person. The session does not know it: the record of the manual tests does (issue #1264).</param>
/// <param name="ManualWaits">A round is before the person already, so none is owed; one that replaces it is a new one.</param>
public readonly record struct ConsultPlace(SessionState State, int ManualRound = 0, bool ManualWaits = false)
{
    public static implicit operator ConsultPlace(SessionState state) => new(state);

    internal bool TakesManualTests => ManualRound > 0 && State is { Stage: Stage.Done, AwaitingResolve: false };
}

/// <summary>
/// Which consultation a session owes now (issue #1266): one before the plan is written, one over the written plan, and one over each
/// drawing of a gate after its review round, and one before each round of manual tests.
/// </summary>
/// <remarks>
/// <para>Pure, over the session's state and the duties it keeps. A session without the list was opened by an older version and owes
/// nothing: its work began under the old rules.</para>
/// <para>A duty is settled by a call that ENDED, whether or not anybody answered: a vendor that is down must not stop the work.</para>
/// </remarks>
public static class ConsultDuties
{
    /// <summary>The shortest question a step takes: below it there is nothing to advise on.</summary>
    public const int MinProblem = 100;

    public static bool NoPlanRoundYet(SessionState state) => state is { RoundsRunThisStage: 0, PlanProceeded: false, AwaitingResolve: false };

    /// <summary>The step owed now, or nothing.</summary>
    public static string Owed(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties) =>
        duties is null || (state.TakesManualTests && state.ManualWaits) ? string.Empty : AskableNow(state).FirstOrDefault(step => !Settled(state, duties, step)) ?? string.Empty;

    public static ConsultDuty? Find(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties, string step)
    {
        var file = FileOf(state, step);

        return duties?.FirstOrDefault(duty => duty.Step == step && duty.File == file);
    }

    public static bool Settled(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties, string step) => Find(state, duties, step) is not null;

    /// <summary>The gate's file the step is about: its number now, so a new drawing begins with nothing settled.</summary>
    public static int FileOf(ConsultPlace state, string step) =>
        step == ConsultSteps.GateManual ? state.ManualRound : ConsultSteps.GateOf(step) is { } gate ? state.State.TrackOf(gate).FileNumber : 0;

    /// <summary>The steps a call may name at this moment, in the order they are owed.</summary>
    public static IReadOnlyList<string> AskableNow(ConsultPlace place) => place.TakesManualTests ? [ConsultSteps.GateManual] : AskableIn(place.State);

    private static IReadOnlyList<string> AskableIn(SessionState state) => state switch
    {
        { IsDocumentSession: true } or { IsFeatureSession: true } => [],
        { Stage: Stage.PlanReview } => NoPlanRoundYet(state) ? [ConsultSteps.BeforePlan, ConsultSteps.AfterPlan] : [],
        _ => RoundMachine.OpenGate(state) is { } gate && state.TrackOf(gate).ReviewResolved && !state.AwaitingResolve ? [ConsultSteps.OfGate(gate)] : [],
    };

    /// <summary>Why this call may not carry the step it names, or nothing. Asked before anything is sent, so a refusal costs no call.</summary>
    public static string AskRefusal(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties, string step, string problem)
    {
        if (!ConsultSteps.Owable.Contains(step))
        {
            return $"step must be one of {string.Join(", ", ConsultSteps.Owable)}, or left out when you are stuck — '{step}' is none of them";
        }

        return duties is null
            ? "this session was opened before coai asked for consultations by step — call cons without a step"
            : WrongMoment(state, duties, step) is { Length: > 0 } wrong ? wrong
            : WrongProblem(state, duties, step, problem);
    }

    private static string WrongMoment(ConsultPlace state, IReadOnlyList<ConsultDuty> duties, string step)
    {
        if (!AskableNow(state).Contains(step))
        {
            return NotNow(state.State, step);
        }

        return step == ConsultSteps.AfterPlan && !Settled(state, duties, ConsultSteps.BeforePlan)
            ? $"the consultation {ConsultSteps.BeforePlan} comes first: ask it, read the answers, write the plan, then ask {ConsultSteps.AfterPlan} over the written plan"
            : string.Empty;
    }

    private static string NotNow(SessionState state, string step) => step == ConsultSteps.GateManual
        ? $"{step} is asked when the last tests round is resolved and a check for the person is open, before show_manual_tests — this work is not there (stage: {state.Stage})"
        : ConsultSteps.GateOf(step) is { } gate
        ? $"{step} is asked after the review round of the {GateSentences.Word(gate)} gate's file was resolved and before show_variants — this session is not there (stage: {state.Stage})"
        : $"{step} is asked before the first plan round, and this session is past it (stage: {state.Stage}) — call cons without a step";

    private static string WrongProblem(ConsultPlace state, IReadOnlyList<ConsultDuty> duties, string step, string problem)
    {
        if (problem.Trim().Length < MinProblem)
        {
            return $"with a step, problem needs at least {MinProblem} characters: say the task, what you chose, what you rejected and what you want to know";
        }

        var hash = HashOf(problem);
        var file = FileOf(state, step);
        var same = duties.FirstOrDefault(duty => duty.ProblemHash == hash && (duty.Step != step || duty.File != file));

        return same is null ? string.Empty : $"this is the same question you asked for {same.Step} — ask about what this step adds";
    }

    /// <summary>The list with this duty in it. A state only goes up: a later call nobody answered does not take away an answer that was had.</summary>
    public static List<ConsultDuty> With(IReadOnlyList<ConsultDuty> duties, ConsultDuty had)
    {
        var at = duties.ToList().FindIndex(duty => duty.Step == had.Step && duty.File == had.File);

        return at < 0 ? [.. duties, had]
            : ConsultDutyStates.Rank(had.State) > ConsultDutyStates.Rank(duties[at].State) ? [.. duties.Take(at), had, .. duties.Skip(at + 1)]
            : [.. duties];
    }

    /// <summary>What the caller is told to do for the step it owes: one sentence, the same in a refusal, in <c>open</c> and in <c>status</c>.</summary>
    public static string Instruction(string step) => step switch
    {
        ConsultSteps.BeforePlan =>
            $"Call cons with step: \"{ConsultSteps.BeforePlan}\" BEFORE you write the plan: in problem say the task, the ways you see and what you are unsure of. Read every answer, then write the plan.",
        ConsultSteps.AfterPlan =>
            $"Call cons with step: \"{ConsultSteps.AfterPlan}\" and the written plan (planText, committedPlan or featureFolder, as for review_plan): in problem say what changed since {ConsultSteps.BeforePlan} and where the plan is weakest. Correct the plan, then call review_plan.",
        ConsultSteps.GateArchitecture or ConsultSteps.GateDesign =>
            $"Call cons with step: \"{step}\" before show_variants: coai sends the variants file itself; in problem say what the variants differ in and what you are unsure of. Correct the file, then call show_variants.",
        ConsultSteps.GateManual =>
            $"Call cons with step: \"{ConsultSteps.GateManual}\" before show_manual_tests: coai sends the checks it knows; in problem put the steps as the person will read them and say which one you doubt. Ask whether each really needs a person. Correct the text, then call show_manual_tests.",
        _ => string.Empty,
    };

    /// <summary>The refusal of the call that came without the consultation, or nothing.</summary>
    public static string Refusal(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties) =>
        Owed(state, duties) is { Length: > 0 } step
            ? $"the consultation {step} was not had yet. {Instruction(step)} A consultant that does not answer does not stop you: the call only has to end."
            : string.Empty;

    /// <summary>Whom nobody heard at the steps a round or a page rests on, for its own line; empty when all of them answered.</summary>
    public static string NotHeard(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties, params IReadOnlyList<string> steps)
    {
        var said = steps.Select(step => Find(state, duties, step)).OfType<ConsultDuty>()
            .Where(duty => duty.State != ConsultDutyStates.Answered)
            .Select(duty => $"cons {duty.Step}: {(duty.State == ConsultDutyStates.Partly ? "not all answered" : "nobody answered")}" + (duty.Said.Length > 0 ? $" ({duty.Said})" : string.Empty));

        return string.Join("; ", said);
    }

    /// <summary>
    /// How a step of this work stands, for the statistics page. Empty when coai does not know: an older session, or the demand switched off.
    /// </summary>
    public static string Standing(ConsultPlace state, IReadOnlyList<ConsultDuty>? duties, string step)
    {
        if (duties is null)
        {
            return string.Empty;
        }

        return !ConsultSteps.Owable.Contains(step) ? ConsultDutyStates.NotNeeded
            : step == ConsultSteps.GateManual ? OfTheManualTests(state, duties)
            : Find(state, duties, step) is { } had ? had.State
            : StillComing(state.State, step) ? ConsultDutyStates.NotYet
            : ConsultDutyStates.NotNeeded;
    }

    /// <summary>The newest round that was asked about, unless one that nobody was asked about is owed now.</summary>
    private static string OfTheManualTests(ConsultPlace place, IReadOnlyList<ConsultDuty> duties) =>
        Owed(place, duties) == ConsultSteps.GateManual ? ConsultDutyStates.NotYet
        : duties.Where(duty => duty.Step == ConsultSteps.GateManual).MaxBy(duty => duty.File)?.State ?? ConsultDutyStates.NotNeeded;

    private static bool StillComing(SessionState state, string step) => ConsultSteps.GateOf(step) is { } gate
        ? state.Declarations is { } declared && declared.Declares(gate) && !state.TrackOf(gate).Chosen
        : state.Stage == Stage.PlanReview && NoPlanRoundYet(state);

    public static string HashOf(string problem) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(ProblemText.Normalise(problem))))[..32];
}
