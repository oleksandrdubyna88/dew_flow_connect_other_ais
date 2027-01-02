using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Consultation;

namespace CoaiMcp.Server;

/// <summary>
/// How one consultation turn ENDED, as a value: the consultant answered, or the turn failed and the failure is already applied.
/// </summary>
/// <remarks>
/// <para>What <see cref="ConsultationTurnRunner.RunAsync"/> returns. The single path writes today's reply from it
/// (<c>ConsultationService.Reply</c>); asking several consultants at once (E1.S3 of
/// the "cons asks several consultants" plan) runs the same turn for each and folds the values — which is why a turn
/// does not write a reply of its own. The caller's own cancellation is the one ending that is not a value: it propagates.</para>
/// <para>A closed hierarchy, by the family's doctrine: an expected ending is a value with its cases, not a tuple and not an exception.</para>
/// </remarks>
internal abstract record TurnOutcome
{
    /// <summary>The consultant answered: the record is written, the ledger row and the health file are kept, and the advice is fenced.</summary>
    /// <param name="ConsultationId">The conversation's id.</param>
    /// <param name="Turn">The turn that was answered.</param>
    /// <param name="MaxTurns">The conversation's cap.</param>
    /// <param name="Fence">The advice in its fence (<see cref="ConsultationFence.Advice"/>), without any note of the caller's.</param>
    /// <param name="CostUsd">This turn's share of the cost; null when the vendor did not price it — absent is not zero.</param>
    public sealed record Answered(string ConsultationId, int Turn, int MaxTurns, string Fence, double? CostUsd) : TurnOutcome
    {
        /// <summary>The model that ran (<see cref="ModelRan.Of"/>) — what a group's row of this consultant says; empty on a value built without it.</summary>
        public string Model { get; init; } = string.Empty;

        /// <summary>The advice as it was said, for the log: the fence around it belongs to the reply.</summary>
        public string Advice { get; init; } = string.Empty;

        /// <summary>What the turn spent.</summary>
        public Usage Spent { get; init; } = Usage.None;
    }

    /// <summary>The turn ended without advice: the record is written and the give-back, the ledger row and the health file are APPLIED.</summary>
    /// <param name="Failure">The decided failure, with the record it wrote.</param>
    /// <param name="GaveBack">Whether the caller's call was handed back to the cap.</param>
    /// <param name="Unrecorded">Why a decided failure's record could not be written; empty ordinarily.</param>
    public sealed record Failed(ConsultationFailed Failure, bool GaveBack, string Unrecorded) : TurnOutcome;

    private TurnOutcome() { }
}

/// <summary>
/// What a turn is handed by its CALLER rather than taking itself (T3):
/// the checkout as it stood before anything launched, and the shaped working tree the prompt carries.
/// </summary>
/// <remarks>
/// Taken once by whoever starts the turns, so that several turns of one call share them: every consultant is shown the same tree
/// and every comparison is against the same first snapshot.
/// </remarks>
/// <param name="Before">The filesystem invariant's first snapshot, taken before any launch.</param>
/// <param name="Tree">The shaped working tree; empty when the turn needs none (<see cref="ConsultationTurnRunner.NeedsTheTree"/>).</param>
internal sealed record TurnStart(FilesystemSnapshot Before, string Tree)
{
    /// <summary>
    /// The tree as the whole CALL has watched it, when the call asks several consultants (E1.S3, D11); null for a call that asks one, whose
    /// comparisons are exactly what they were. The turn asks it at BOTH of its comparisons — before a follow-up and at the final check.
    /// </summary>
    public TreeWatch? Watch { get; init; }
}
