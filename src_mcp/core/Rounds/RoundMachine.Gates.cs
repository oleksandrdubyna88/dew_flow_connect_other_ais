using CoaiMcp.Core.Gate;
using CoaiMcp.Core.GateVariants;

namespace CoaiMcp.Core.Rounds;

/// <summary>The words the gates (issue #1174) answer with, in one place.</summary>
public static class GateSentences
{
    /// <summary>What a gate round's <c>resolve</c> says: the session stays in the gate.</summary>
    public const string FixThenShow =
        "fix the accepted ones in the variants file, then call show_variants with the final file — there is no second review "
        + "round for this file";

    /// <summary>What a recorded choice says.</summary>
    public const string Chosen = "A variant was chosen. Follow it; the code reviewers will read the choice with the scope.";

    /// <summary>The first move inside a gate, named after the plan stage or an earlier gate.</summary>
    public static string Draw(GateKind gate) =>
        $"The {Word(gate)} gate is next: the plan declared '{(gate == GateKind.Design ? "UI change" : "Architecture change")}: yes'. "
        + "Draw Today and 2-3 really different variants in a variants file (how: below, and in the gate-draw prompt), then call "
        + $"review_variants with gate: \"{Word(gate)}\". Do not write code for this plan before a variant is chosen.";

    /// <summary>The gate as a tool argument and a person says it.</summary>
    public static string Word(GateKind gate) => gate == GateKind.Design ? "design" : "architecture";

    /// <summary>The next step after a stage advanced into <paramref name="next"/>, or empty for a stage that is not a gate.</summary>
    public static string Entering(Stage next) => RoundMachine.GateOf(next) is { } gate ? Draw(gate) : string.Empty;
}

/// <summary>The gates' transitions (issue #1174): which stage follows the plan, a gate round, a choice and a redraw.</summary>
public static partial class RoundMachine
{
    /// <summary>The gate a stage is, or null.</summary>
    public static GateKind? GateOf(Stage stage) => stage switch
    {
        Stage.ArchitectureGate => GateKind.Architecture,
        Stage.DesignGate => GateKind.Design,
        _ => null,
    };

    /// <summary>The stage of a gate.</summary>
    public static Stage StageOf(GateKind gate) => gate == GateKind.Design ? Stage.DesignGate : Stage.ArchitectureGate;

    /// <summary>
    /// Where a passed plan stage goes: the architecture gate when the plan declared an architecture change, else the design gate
    /// when it declared a UI change, else the code stage — as it did before the gates. No declarations (a plan round of an older
    /// build) is the code stage.
    /// </summary>
    internal static Stage AfterPlan(SessionState s) => s.Declarations switch
    {
        { Architecture: true } => Stage.ArchitectureGate,
        { Ui: true } => Stage.DesignGate,
        _ => Stage.CodeReview,
    };

    /// <summary>Where a chosen gate goes: the architecture gate to the design gate when the plan declared a UI change; else code.</summary>
    internal static Stage AfterGate(SessionState s, GateKind gate) =>
        gate == GateKind.Architecture && s.Declarations is { Ui: true } ? Stage.DesignGate : Stage.CodeReview;

    /// <summary>A code round asked while a gate is open.</summary>
    internal static string ChooseFirst(GateKind gate) =>
        $"this branch is at its {GateSentences.Word(gate)} gate — a variant must be chosen before the code is reviewed. Call "
        + "review_variants, resolve, show_variants, then wait with variant_choice; then call review_code";

    /// <summary>
    /// The one review round of the current variants file of <paramref name="gate"/>: refused outside that gate's stage, while a
    /// round awaits <c>resolve</c>, and once the round of this file number ran.
    /// </summary>
    public static Func<SessionState, Transition> BeginVariantsRound(GateKind gate) => s => s switch
    {
        { IsDocumentSession: true } => new Transition.Refused(ThisIsADocumentSession),
        { IsFeatureSession: true } => new Transition.Refused(ThisIsAFeatureSession),
        { AwaitingResolve: true } => new Transition.Refused(Unresolved),
        _ when s.Stage != StageOf(gate) => new Transition.Refused(NotAtGate(s, gate)),
        _ when s.TrackOf(gate).ReviewRan => new Transition.Refused(
            $"the review round of {GateSentences.Word(gate)} file {s.TrackOf(gate).FileNumber} already ran — one round per file. "
            + "Call show_variants with the final file; a changed drawing needs 'Neither' and a new file"),
        _ => new Transition.Moved(s),
    };

    /// <summary>Whether <c>show_variants</c> may build the final page of <paramref name="gate"/> now — empty when it may.</summary>
    public static string ShowRefusal(SessionState s, GateKind gate) => s switch
    {
        { AwaitingResolve: true } => Unresolved,
        _ when s.Stage != StageOf(gate) => NotAtGate(s, gate),
        _ when !s.TrackOf(gate).ReviewResolved =>
            $"{GateSentences.Word(gate)} file {s.TrackOf(gate).FileNumber} has not been reviewed and resolved — call review_variants, "
            + "then resolve, then show_variants",
        _ => string.Empty,
    };

    private static string NotAtGate(SessionState s, GateKind gate) =>
        $"this session is not at the {GateSentences.Word(gate)} gate (stage: {s.Stage})"
        + (s.Declarations is { } d && !d.Declares(gate)
            ? $" — the last plan round read '{(gate == GateKind.Design ? "UI change" : "Architecture change")}: no'"
            : string.Empty);

    /// <summary>
    /// A gate round completed: one round per file, so it never asks for another — findings over the threshold are
    /// <c>good_enough</c> — and <c>resolve</c> never advances the stage; it only unlocks <c>show_variants</c>.
    /// </summary>
    private static Transition CompleteGateRound(SessionState s, GateKind gate, GateResult result, ReviewerSummary reviewers, int awaiting)
    {
        var next = s.WithTrack(gate, s.TrackOf(gate) with { ReviewRan = true, ReviewResolved = false }) with
        {
            RoundsRunThisStage = s.RoundsRunThisStage + 1,
            AwaitingResolve = true,
            AdvanceOnResolve = false,
        };

        RoundVerdict verdict = reviewers.Answered == 0
            ? new RoundVerdict.NotReviewed(result, reviewers,
                $"policy auto: no reviewer answered — the variants were not reviewed; resolve, then show_variants. {reviewers.Sentence}"
                + (awaiting > 0 ? $" {awaiting} finding(s) still await a decision." : string.Empty))
            : result.Passed
                ? new RoundVerdict.Proceed(result, reviewers)
                : new RoundVerdict.GoodEnough(result, reviewers,
                    $"policy auto: {result.GatingCount} finding(s) gate, and a variants file has one review round — fix the accepted ones and show it");
        return new Transition.Ok(next, verdict);
    }

    /// <summary>The resolve of a gate round: the session stays in the gate, and the current file may now be shown.</summary>
    private static SessionState ResolvedGateRound(SessionState next, GateKind gate) =>
        next.WithTrack(gate, next.TrackOf(gate) with { ReviewResolved = true });

    /// <summary>
    /// A choice was recorded for file <paramref name="fileNumber"/> of <paramref name="gate"/> — by a person's click or the models'
    /// agreement, after <c>choice.json</c> was written. Idempotent: a session that already moved past this file is returned as it is,
    /// which is what the replay of a half-written choice relies on.
    /// </summary>
    /// <param name="choice">A variant id, or <c>neither</c>.</param>
    /// <param name="choiceText">The chosen variant's name and summary, for the code scope; empty for <c>neither</c>.</param>
    public static SessionState Choose(
        SessionState s, GateKind gate, int fileNumber, string choice, string choiceText, string note, string by)
    {
        var track = s.TrackOf(gate);
        if (s.Stage != StageOf(gate) || track.FileNumber != fileNumber || track.Chosen)
        {
            return s;
        }

        if (choice == "neither")
        {
            // A redraw: a new file number with its own one review round; the note goes to the next drawing.
            return s.WithTrack(gate, new GateTrack { FileNumber = fileNumber + 1, RedrawNote = note });
        }

        var chosen = s.WithTrack(gate, track with { Choice = choice, ChoiceText = choiceText, ChoiceNote = note, ChoiceBy = by });
        return chosen with { Stage = AfterGate(chosen, gate), RoundsRunThisStage = 0, AdvanceOnResolve = false };
    }

    /// <summary>The open gate of a session, or null: a coder or work job may not inherit a plan whose gate waits.</summary>
    public static GateKind? OpenGate(SessionState s) => GateOf(s.Stage);

    /// <summary>What the agent does next at the open gate of <paramref name="s"/> — empty when no gate is open. The <c>status</c> answer carries it, so a resumed agent knows its step.</summary>
    public static string NextAtTheGate(SessionState s)
    {
        if (OpenGate(s) is not { } gate)
        {
            return string.Empty;
        }

        var track = s.TrackOf(gate);
        var file = $"{GateSentences.Word(gate)} file {track.FileNumber}";
        return s switch
        {
            { AwaitingResolve: true } => $"resolve the review round of {file}, then show_variants",
            _ when !track.ReviewRan => $"draw {file}" + (track.RedrawNote.Length > 0 ? $" (the person asked: {track.RedrawNote})" : string.Empty) + ", then call review_variants",
            _ => $"call show_variants with {file}, then wait with variant_choice",
        };
    }

    /// <summary>The choices this session holds, as the code reviewers read them with the scope — empty when there are none.</summary>
    public static string ChoicesForTheScope(SessionState s)
    {
        var lines = new List<string>();
        foreach (var gate in new[] { GateKind.Architecture, GateKind.Design })
        {
            var track = (gate == GateKind.Design ? s.DesignTrack : s.ArchitectureTrack) ?? new GateTrack();
            if (track.Chosen)
            {
                lines.Add($"- {GateSentences.Word(gate)} gate: {track.Choice} — {track.ChoiceText} (chosen by {track.ChoiceBy})"
                    + (track.ChoiceNote.Length > 0 ? $"; note: {track.ChoiceNote}" : string.Empty));
            }
        }

        return lines.Count == 0
            ? string.Empty
            : "## The variants chosen at the gates\n\nThe code must follow these choices; say so when it does not.\n\n"
              + string.Join("\n", lines) + "\n\n";
    }
}
