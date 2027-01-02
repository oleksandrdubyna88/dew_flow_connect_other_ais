using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;

namespace CoaiMcp.Server;

/// <summary>The words of a consultant's own <c>status</c> in the reply of a call that asked several.</summary>
public static class ConsultantStatuses
{
    public const string Answered = "answered";

    /// <summary>The launch ran past its own time, or the turn past its deadline.</summary>
    public const string TimedOut = "timed_out";

    public const string Failed = "failed";

    /// <summary>Not launched: nothing could be asked of it (an entry that resolves to nothing, a runtime this build cannot place).</summary>
    public const string Refused = "refused";

    /// <summary>It answered, and its advice is kept from the caller because the tree changed while it was running (D11).</summary>
    public const string Withheld = "withheld";

    /// <summary>A follow-up that it could not take (E1.S4).</summary>
    public const string Skipped = "skipped";
}

/// <summary>The words of a call's <c>status</c> — the words of <c>consask</c>.</summary>
public static class GroupStatuses
{
    /// <summary>Every consultant asked in this call answered.</summary>
    public const string Complete = "complete";

    /// <summary>Some did.</summary>
    public const string Partial = "partial";

    /// <summary>None did, and there is no advice.</summary>
    public const string Failed = "failed";
}

/// <summary>How one consultant of a group ended — everything the reply, the status and the refund are decided from.</summary>
/// <param name="Consultant">Its name (<see cref="ConsultantRouting.NameOf"/>).</param>
/// <param name="Id">Its own consultation id; empty for one that was never launched, which has no record.</param>
/// <param name="Vendor">The vendor id the fence names.</param>
/// <param name="Model">The model that ran, or the one configured when nothing ran.</param>
/// <param name="Status">One of <see cref="ConsultantStatuses"/>.</param>
internal sealed record GroupMember(string Consultant, string Id, string Vendor, string Model, string Status)
{
    /// <summary>The turn this consultant answered, or was on when it failed; zero for one never launched.</summary>
    public int Turn { get; init; }

    public double Seconds { get; init; }

    /// <summary>Why it did not answer, in a sentence; empty for one that did.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>What to do about <see cref="Reason"/>, when there is something to do.</summary>
    public string Cure { get; init; } = string.Empty;

    /// <summary>Its advice in its own fence (<see cref="Core.Consultation.ConsultationFence.Advice"/>); empty unless it answered.</summary>
    public string Fence { get; init; } = string.Empty;

    /// <summary>This turn's share of the cost, when the vendor priced it — absent is not zero.</summary>
    public double? CostUsd { get; init; }

    /// <summary>Whether a consultant was started for it: a member that was refused before its launch is not part of what the refund waits for.</summary>
    public bool Launched { get; init; } = true;

    /// <summary>Why it did not answer, in one word of <see cref="ConsultReasons"/>, for the log.</summary>
    public string Why { get; init; } = string.Empty;

    /// <summary>Since when it is known not to answer: set only where a hello had said so and the call was not made.</summary>
    public string SinceUtc { get; init; } = string.Empty;

    /// <summary>When the vendor said the limit ends; empty when it named no time.</summary>
    public string ResetUtc { get; init; } = string.Empty;

    /// <summary>What it answered to THIS call, without the fence.</summary>
    public string Advice { get; init; } = string.Empty;

    /// <summary>What this call spent on it.</summary>
    public Usage Spent { get; init; } = Usage.None;

    /// <summary>Whether its failure is one that hands the caller's call back (<see cref="ConsultFailure.GivesTheCallBack"/>).</summary>
    public bool GivesTheCallBack { get; init; }

    public bool Answered => Status == ConsultantStatuses.Answered;
}

/// <summary>
/// The pure rules of a call that asks several consultants: the status, the order of the
/// fences, the cost, the give-back, and the reply — functions of how the members ended, so each is a table test and the fan-out does only the IO.
/// </summary>
internal static class ConsultationGroup
{
    /// <summary>
    /// The call's status (D6): <c>complete</c> when every consultant asked in this call answered, <c>partial</c> when some did, <c>failed</c> when
    /// none did. A consultant that was refused, withheld or timed out WAS asked; only a <c>skipped</c> one (a follow-up it could not take) was not.
    /// </summary>
    public static string StatusOf(IReadOnlyList<GroupMember> members)
    {
        var asked = members.Where(member => member.Status != ConsultantStatuses.Skipped).ToList();
        var answered = asked.Count(member => member.Answered);

        return answered == 0 ? GroupStatuses.Failed
            : answered == asked.Count ? GroupStatuses.Complete
            : GroupStatuses.Partial;
    }

    /// <summary>A consultant's own status for a turn that ended in <paramref name="failure"/>.</summary>
    public static string StatusOf(ConsultFailure failure) => failure switch
    {
        ConsultFailure.TreeChanged => ConsultantStatuses.Withheld,
        ConsultFailure.Timeout or ConsultFailure.Deadline => ConsultantStatuses.TimedOut,
        ConsultFailure.VendorRefused => ConsultantStatuses.Refused,
        _ => ConsultantStatuses.Failed,
    };

    /// <summary>How a member's turn ended, as the group tells it: the answer with its fence, or the failure with its reason and cure.</summary>
    /// <param name="name">The consultant's name.</param>
    /// <param name="vendor">The vendor id the fence and the row name.</param>
    public static GroupMember MemberOf(string name, string vendor, TurnOutcome outcome) => outcome switch
    {
        TurnOutcome.Answered answered => new GroupMember(name, answered.ConsultationId, vendor, answered.Model, ConsultantStatuses.Answered)
        {
            Turn = answered.Turn,
            Fence = answered.Fence,
            CostUsd = answered.CostUsd,
            Advice = answered.Advice,
            Spent = answered.Spent,
        },
        TurnOutcome.Failed failed => new GroupMember(name, failed.Failure.Next.Id, vendor, failed.Failure.Next.Model, StatusOf(failed.Failure.Failure))
        {
            Turn = failed.Failure.Next.Budget.Turn,
            Reason = failed.Failure.Failure.What(vendor),
            Cure = failed.Failure.Failure.Cure,
            CostUsd = failed.Failure.Share.CostUsd,
            Why = ConsultReasons.Of(failed.Failure.Failure),
            ResetUtc = failed.Failure.ResetsUtc,
            Spent = failed.Failure.Share,
            GivesTheCallBack = failed.Failure.Failure.GivesTheCallBack,
        },
        _ => throw new InvalidOperationException("the union is closed"),
    };

    /// <summary>
    /// What the caller reads: each kept answer in its own fence, in the order the members are given — the configured order — separated by a blank
    /// line. Empty when nobody's advice is kept.
    /// </summary>
    public static string Advice(IReadOnlyList<GroupMember> members) =>
        string.Join("\n\n", members.Where(member => member.Answered).Select(member => member.Fence));

    /// <summary>The highest turn answered in this call — each fence states its own.</summary>
    public static int TurnIndex(IReadOnlyList<GroupMember> members) =>
        members.Where(member => member.Answered).Select(member => member.Turn).DefaultIfEmpty(0).Max();

    /// <summary>
    /// The sum of the shares that are KNOWN, or null when no consultant priced its turn: absent is not zero, and a total skips what could not be
    /// measured instead of counting it as nothing.
    /// </summary>
    public static double? CostUsd(IReadOnlyList<GroupMember> members)
    {
        var known = members.Where(member => member.CostUsd.HasValue).Select(member => member.CostUsd!.Value).ToList();

        return known.Count == 0 ? null : known.Sum();
    }

    /// <summary>
    /// Whether the GROUP hands the caller's call back (D10): nobody answered, and every consultant that was launched failed in a way that gives
    /// it back. A call with one answer stays spent, and so does one in which any failure does not give it back (a withheld consultant, a cancelled
    /// turn). A member that was refused before its launch is not part of the question; a call in which nothing was launched is refused earlier.
    /// </summary>
    public static bool GivesTheCallBack(IReadOnlyList<GroupMember> members)
    {
        var launched = members.Where(member => member.Launched).ToList();

        return launched.Count > 0 && launched.All(member => !member.Answered && member.GivesTheCallBack);
    }

    /// <summary>The reply of a call that asked several: the same names as today's with the same meaning, plus the status and a row for each consultant.</summary>
    /// <param name="alert">The tree-changed sentence once when the watch fired; empty otherwise.</param>
    /// <param name="note">The caller's note when the cap is held in memory; empty ordinarily.</param>
    public static ConsultGroupAnswer Reply(string groupId, int maxTurns, IReadOnlyList<GroupMember> members, string alert, string note) =>
        new(groupId, StatusOf(members), TurnIndex(members), maxTurns, Advice(members) is { Length: > 0 } advice ? advice : null, [.. members.Select(Row)], CostUsd(members),
            alert.Length > 0 ? alert : null, note.Length > 0 ? note : null);

    private static ConsultantRow Row(GroupMember member) =>
        new(member.Consultant, member.Id.Length > 0 ? member.Id : null, member.Vendor, member.Model, member.Status, member.Turn, member.Seconds,
            member.Reason.Length > 0 ? member.Reason : null, member.Cure.Length > 0 ? member.Cure : null);
}
