using CoaiMcp.Core.Consultation;

namespace CoaiMcp.Server;

/// <summary>What a close on a consultation's id does for one member (D9 of <c>todo/PLAN_cons_asks_several_consultants.md</c>).</summary>
internal enum MemberClose
{
    /// <summary>The verdict is written now.</summary>
    Write,

    /// <summary>It already carries this very verdict: left alone, which is a success.</summary>
    Same,

    /// <summary>It carries a different verdict: kept, and said.</summary>
    Kept,

    /// <summary>It failed: no advice, so no outcome to record. Listed.</summary>
    Failed,

    /// <summary>A turn of it is running: a close now would be overwritten by that turn's own write.</summary>
    Running,

    /// <summary>Its record is not in the store: listed, and the rest is acted on.</summary>
    Missing,
}

/// <summary>One member's part of a group close: what is done, and the sentence that says so.</summary>
internal sealed record MemberClosing(GroupSeat Seat, MemberClose Does, string Said)
{
    /// <summary>Whether this close wrote a verdict on it.</summary>
    public bool Recorded => Does == MemberClose.Write;
}

/// <summary>
/// The group close as a table (E1.S4, D9): for each member, its record and the outcome asked, what happens. Pure — the closer does the writes.
/// </summary>
internal static class ConsultationGroupClosing
{
    /// <summary>What each member gets when the call asks to close them all as <paramref name="outcome"/>.</summary>
    public static IReadOnlyList<MemberClosing> Plan(IReadOnlyList<GroupSeat> seats, string outcome) => [.. seats.Select(seat => Of(seat, outcome))];

    private static MemberClosing Of(GroupSeat seat, string outcome)
    {
        if (seat.Record is not { } record)
        {
            return new MemberClosing(seat, MemberClose.Missing, GroupFollowUps.MissingReason(seat.Name));
        }

        if (ConsultationClosing.OfTheRecord(record, outcome) is { } refusal)
        {
            var does = record.Status == ConsultationStatuses.Failed ? MemberClose.Failed
                : record.Status == ConsultationStatuses.Asking ? MemberClose.Running
                : MemberClose.Kept;

            return new MemberClosing(seat, does, refusal);
        }

        return ConsultationClosing.Writes(record, outcome)
            ? new MemberClosing(seat, MemberClose.Write, $"consultation {record.Id} is recorded as '{outcome}'")
            : new MemberClosing(seat, MemberClose.Same, $"consultation {record.Id} was already recorded as '{outcome}'");
    }

    /// <summary>
    /// Whether the call as a whole is a success: a verdict was written, or every member that could take one already carries it. A group in which
    /// nothing was written and nothing already says it is refused, as a close of one such consultation is.
    /// </summary>
    public static bool Succeeds(IReadOnlyList<MemberClosing> plan) => plan.Any(member => member.Does is MemberClose.Write or MemberClose.Same);

    /// <summary>The refusal of a group close that did nothing: every member and what stopped it.</summary>
    public static string Refusal(string group, string outcome, IReadOnlyList<MemberClosing> plan) =>
        $"consultation {group} could not be closed as '{outcome}' — " + string.Join("; ", plan.Select(member => $"{member.Seat.Name}: {member.Said}"));
}
