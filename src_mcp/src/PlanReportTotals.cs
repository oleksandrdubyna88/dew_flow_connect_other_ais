using System.Globalization;
using System.Text.Json;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp;

/// <summary>One size of a set of rounds: known when at least one round recorded it, <see cref="Partial"/> when some round of the set did not. A size nobody recorded is no number, never a zero.</summary>
internal sealed record SizeTotal(bool Known, long Tokens, bool Partial);

/// <summary>
/// The numbers of one set of events (epoch 4 E5 s1 t2): what <c>--plan-report</c> and <c>--plan-tree</c> print for an item. The set of an item's OWN numbers is the events that name the item; the set of its
/// ROLLUP is the events that name it AND every item below it. A parent's number is never a sum of its children's numbers: it is computed again over the events, so an event on the parent itself is counted
/// and two events that overlap in time are counted once in the wall time (the union of the intervals).
/// </summary>
/// <remarks>
/// <para><b>Absent is not zero.</b> A round whose size was not recorded (both token columns nought, the value the writer leaves) has no size: it adds nothing to the total and sets <c>partial</c> on it.
/// An event with no end, or an end before its start, is a point in time: it adds nothing to the wall time and sets <c>wallPartial</c>. <see cref="Partial"/> is true when either holds, so a page shows
/// "at least" and never a total that looks complete.</para>
/// <para><b>Under</b> tests the recorded <c>workItem</c> STRINGS only (a text comparison that opens nothing); a path of this kind is relative to the repository's top level and written with <c>/</c>.</para>
/// </remarks>
internal sealed record PlanTotals(
    int Gates, int Rounds, int Cons, int Consask, int RoleJobs, int RoleJobsSucceeded, DateTimeOffset? First, DateTimeOffset? Last, double WallSeconds, double GateSeconds, bool WallPartial,
    SizeTotal SizeIn, SizeTotal SizeOut)
{
    public bool Partial => SizeIn.Partial || SizeOut.Partial || WallPartial;

    /// <summary>The union of the gate rounds' intervals as spans (two rounds that overlap are one span), so a reader can join them with other time, such as CI, and count an overlap once.</summary>
    internal IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> GateSpans { get; init; } = [];

    /// <summary>The events that name <paramref name="path"/> itself or any item below it.</summary>
    internal static List<PlanReportMode.Event> Under(IEnumerable<PlanReportMode.Event> events, string path) => [.. events.Where(e => IsUnder(e, path))];

    /// <summary>Whether the event names <paramref name="path"/> itself or any item below it; every event is under the empty path.</summary>
    internal static bool IsUnder(PlanReportMode.Event e, string path) => path.Length == 0 || e.WorkItem == path || e.WorkItem.StartsWith(path + "/", StringComparison.Ordinal);

    internal static PlanTotals Of(IReadOnlyList<PlanReportMode.Event> events)
    {
        var rounds = events.Where(e => e.Kind == PlanReportMode.RoundKind).ToList();
        var jobs = events.Where(e => e.Kind == PlanReportMode.JobKind).ToList();
        var instants = events.SelectMany(e => new[] { e.Start, e.End }).OfType<DateTimeOffset>().ToList();

        return new PlanTotals(
            rounds.Select(e => e.Group).Distinct(StringComparer.Ordinal).Count(), rounds.Count,
            events.Count(e => e.Kind == PlanReportMode.ConsKind), events.Count(e => e.Kind == PlanReportMode.ConsaskKind),
            jobs.Count, jobs.Count(e => e.State == RoleJobStates.Succeeded),
            instants.Count == 0 ? null : instants.Min(), instants.Count == 0 ? null : instants.Max(),
            Math.Round(PlanReportMode.WallSeconds(events), 3), Math.Round(PlanReportMode.WallSeconds(rounds), 3), events.Any(UnknownLength),
            Size(rounds, e => e.TokensIn), Size(rounds, e => e.TokensOut))
        {
            GateSpans = PlanReportMode.Spans(rounds),
        };
    }

    private static bool UnknownLength(PlanReportMode.Event e) => e.Start is not { } start || e.End is not { } end || end < start;

    private static SizeTotal Size(List<PlanReportMode.Event> rounds, Func<PlanReportMode.Event, long?> of)
    {
        var known = rounds.Select(of).OfType<long>().ToList();

        return new SizeTotal(known.Count > 0, known.Sum(), known.Count < rounds.Count);
    }

    /// <summary>Writes the numbers as keys of the object the writer is in.</summary>
    internal void Write(Utf8JsonWriter json)
    {
        json.WriteNumber("gates", Gates);
        json.WriteNumber("rounds", Rounds);
        json.WriteNumber("cons", Cons);
        json.WriteNumber("consask", Consask);
        json.WriteStartObject("roleJobs");
        json.WriteNumber("count", RoleJobs);
        json.WriteNumber("succeeded", RoleJobsSucceeded);
        json.WriteEndObject();
        json.WriteString("firstUtc", First is { } first ? Stamp(first) : string.Empty);
        json.WriteString("lastUtc", Last is { } last ? Stamp(last) : string.Empty);
        json.WriteNumber("wallSeconds", WallSeconds);
        json.WriteNumber("gateSeconds", GateSeconds);
        WriteSpans(json, "gateSpans", GateSpans);
        json.WriteBoolean("wallPartial", WallPartial);
        WriteSize(json, "sizeIn", SizeIn);
        WriteSize(json, "sizeOut", SizeOut);
        json.WriteBoolean("partial", Partial);
    }

    private static void WriteSize(Utf8JsonWriter json, string name, SizeTotal size)
    {
        json.WriteStartObject(name);
        json.WriteBoolean("known", size.Known);
        WriteSizeTokens(json, size);
        json.WriteBoolean("partial", size.Partial);
        json.WriteEndObject();
    }

    private static void WriteSpans(Utf8JsonWriter json, string name, IReadOnlyList<(DateTimeOffset From, DateTimeOffset To)> spans)
    {
        json.WriteStartArray(name);
        foreach (var (from, to) in spans)
        {
            json.WriteStartObject();
            json.WriteString("from", Stamp(from));
            json.WriteString("to", Stamp(to));
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteSizeTokens(Utf8JsonWriter json, SizeTotal size)
    {
        if (size.Known)
        {
            json.WriteNumber("tokens", size.Tokens);
        }
        else
        {
            json.WriteNull("tokens");
        }
    }

    internal static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
