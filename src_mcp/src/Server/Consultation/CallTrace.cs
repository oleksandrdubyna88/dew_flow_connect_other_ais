using CoaiMcp.Runners.Consultation;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What a step of the work adds to a question: who the consultant is now, and the material coai hands over itself (issue #1266).</summary>
/// <param name="Instruction">The prompt of a step in place of the one for somebody who is stuck.</param>
internal sealed record StepAsk(string Instruction, string MaterialName, string Material);

/// <summary>
/// What the log and the duty are told of ONE call of <c>cons</c>, filled in on its way: the conversation, and what every consultant came to.
/// </summary>
/// <remarks>
/// It travels with the caller because the answer is JSON by the time it comes back, and because a call that launched nobody has no
/// conversation to read afterwards. Untouched, it says that the call was refused for its own input and nobody was asked.
/// </remarks>
internal sealed class CallTrace(StepAsk? ask = null)
{
    public StepAsk? Ask { get; } = ask;

    /// <summary>Whether the call got past its own input, so it is one to count.</summary>
    public bool Counts { get; private set; }

    /// <summary>The id a follow-up or a close names; empty when no conversation was begun.</summary>
    public string ConsultationId { get; private set; } = string.Empty;

    public IReadOnlyList<GroupMember> Members { get; private set; } = [];

    public bool Cancelled { get; private set; }

    /// <summary>Whom the call is about to ask, so that a cancelled one can say who was being asked.</summary>
    public void Asking(string consultationId, IEnumerable<GroupMember> who)
    {
        Counts = true;
        ConsultationId = consultationId;
        Members = [.. who];
    }

    /// <summary>One consultant on its way, with the id of its record: a cancelled call has to name it too, or the conversation reads as one an older version wrote.</summary>
    public static GroupMember Begun(string consultant, string model, ConsultationRecord record) =>
        new(consultant, record.Id, record.Vendor, model, ConsultantStatuses.Failed) { Turn = record.Turns.Count + 1, Why = ConsultReasons.Error };

    public void Ended(string consultationId, IReadOnlyList<GroupMember> members)
    {
        Counts = true;
        ConsultationId = consultationId;
        Members = members;
    }

    /// <summary>The caller withdrew: whoever had not answered was cancelled, and nothing is said against them.</summary>
    public void Withdrawn() => Cancelled = Counts;

    public IReadOnlyList<ConsultCallModelRow> Rows() => [.. Members.Select(Row)];

    private ConsultCallModelRow Row(GroupMember member)
    {
        var outcome = Cancelled && !member.Answered ? CallOutcomes.Cancelled : OutcomeOf(member);

        return new ConsultCallModelRow(
            member.Consultant, member.Model, outcome,
            outcome is CallOutcomes.Answered or CallOutcomes.Cancelled or CallOutcomes.Withheld ? string.Empty : ReasonOf(member),
            member.SinceUtc, member.ResetUtc, member.Spent.TokensIn, member.Spent.TokensOut, member.CostUsd, member.Advice, member.Id);
    }

    private static string OutcomeOf(GroupMember member) => member switch
    {
        { SinceUtc.Length: > 0 } => CallOutcomes.NotCalled,
        { Status: ConsultantStatuses.Skipped } => CallOutcomes.Refused,
        _ => member.Status,
    };

    private static string ReasonOf(GroupMember member) => member.Why.Length > 0 ? member.Why : ConsultReasons.OfWords(member.Reason);

    /// <summary>What the call is worth to a step that owes one, or nothing when it settles nothing: nobody answered and somebody was withdrawn or withheld.</summary>
    public string DutyState()
    {
        if (!Counts || Cancelled)
        {
            return string.Empty;
        }

        var answered = Members.Count(member => member.Answered);

        return answered == 0 && Members.Any(member => member.Status == ConsultantStatuses.Withheld) ? string.Empty
            : answered == 0 ? ConsultDutyStates.NotAnswered
            : answered == Members.Count ? ConsultDutyStates.Answered
            : ConsultDutyStates.Partly;
    }

    /// <summary>Who did not answer and why, in words; "nobody could be asked" when there was no one.</summary>
    public string NotHeard() =>
        Members.Count == 0 ? "nobody could be asked"
        : string.Join(", ", Members.Where(member => !member.Answered).Select(member => $"{member.Consultant}: {(member.Status == ConsultantStatuses.Withheld ? "withheld" : ReasonOf(member))}"));
}
