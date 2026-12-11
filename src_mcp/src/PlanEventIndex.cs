namespace CoaiMcp;

/// <summary>
/// The events of a plan grouped by work item ONCE, so that the numbers of every item are built from its own group and not by reading every event again for each item (coai code gate on E5,
/// 2026-12-06, finding 6). <see cref="Own"/> is what names the item itself; <see cref="Below"/> is what names it or any item below it — the same set <see cref="PlanTotals.Under"/> selects, built by adding
/// each event to its own path and to every path its <c>workItem</c> starts with (<c>a</c>, <c>a/b</c>, <c>a/b/c</c>). Building it reads each event once per level of its path.
/// </summary>
internal sealed class PlanEventIndex
{
    private readonly List<PlanReportMode.Event> _all;
    private readonly Dictionary<string, List<PlanReportMode.Event>> _own = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<PlanReportMode.Event>> _below = new(StringComparer.Ordinal);

    internal PlanEventIndex(IReadOnlyList<PlanReportMode.Event> events)
    {
        _all = [.. events];
        foreach (var one in events)
        {
            Add(_own, one.WorkItem, one);
            for (var slash = one.WorkItem.IndexOf('/', StringComparison.Ordinal); slash >= 0; slash = one.WorkItem.IndexOf('/', slash + 1))
            {
                Add(_below, one.WorkItem[..slash], one);
            }

            Add(_below, one.WorkItem, one);
        }
    }

    /// <summary>The events whose <c>workItem</c> is <paramref name="path"/>.</summary>
    internal IReadOnlyList<PlanReportMode.Event> Own(string path) => _own.TryGetValue(path, out var found) ? found : [];

    /// <summary>The events of <paramref name="path"/> and of every item below it; every event for the empty path.</summary>
    internal IReadOnlyList<PlanReportMode.Event> Below(string path) => path.Length == 0 ? _all : _below.TryGetValue(path, out var found) ? found : [];

    private static void Add(Dictionary<string, List<PlanReportMode.Event>> into, string key, PlanReportMode.Event one)
    {
        if (!into.TryGetValue(key, out var list))
        {
            list = [];
            into[key] = list;
        }

        list.Add(one);
    }
}
