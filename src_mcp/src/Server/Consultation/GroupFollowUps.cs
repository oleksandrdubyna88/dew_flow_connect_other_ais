using CoaiMcp.Core.Consultation;

namespace CoaiMcp.Server;

/// <summary>One name of a group's <c>members</c>, and the record that was found for it — null when the record is missing.</summary>
internal sealed record GroupSeat(string Name, ConsultationRecord? Record);

/// <summary>
/// The pure rules of a follow-up on a consultation's own id (E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D7 and D8): who is in the
/// group, which of them is missing, and why a member cannot take the follow-up. The fan-out does only the IO, so each rule is a table test.
/// </summary>
internal static class GroupFollowUps
{
    /// <summary>
    /// The members of a group in the order the call named them, each with its record or with null when none was found. The names are the union of
    /// what every found record says (<see cref="ConsultationRecord.Members"/> is written on all of them before any launch); a found record that
    /// is not named by any member list is kept at the end rather than dropped — a short set acts on what it found, and never treats it as the whole.
    /// </summary>
    public static IReadOnlyList<GroupSeat> Seats(IReadOnlyList<ConsultationRecord> found)
    {
        var names = found.SelectMany(record => record.Members).Distinct(StringComparer.Ordinal).ToList();
        names.AddRange(found.Select(record => record.Consultant).Where(name => name.Length > 0 && !names.Contains(name)).Distinct(StringComparer.Ordinal));

        return [.. names.Select(name => new GroupSeat(name, found.FirstOrDefault(record => record.Consultant == name)))];
    }

    /// <summary>The sentence for a member whose record is not in this server's store: which one, and what it means for this call.</summary>
    public static string MissingReason(string name) =>
        $"the record of {name} is missing — it was swept, or its file is gone — so it is not asked and nothing of it can be recorded";

    /// <summary>
    /// Why a member cannot take this follow-up, or null when it can: the same rules as a follow-up on one consultation (a failed, closed, running,
    /// idle, out-of-turns or repeating one), asked of each member on its own — a member that failed on its first turn is not retried (D8).
    /// </summary>
    public static string? Refusal(GroupSeat seat, string caller, DateTime nowUtc, TimeSpan idle, string problem) =>
        seat.Record is null ? MissingReason(seat.Name) : ConsultationRules.Refusal(seat.Record, caller, nowUtc, idle, problem);

    /// <summary>The refusal of a follow-up that no member can take: every member and its reason, and that nothing was counted or sent.</summary>
    public static string NoneCanTake(string group, IEnumerable<(string Name, string Why)> reasons) =>
        $"no consultant of consultation {group} can take this follow-up — " + string.Join("; ", reasons.Select(one => $"{one.Name}: {one.Why}"))
        + ". Nothing was sent anywhere";
}
