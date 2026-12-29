using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp;

/// <summary>
/// The computed status of every story of a tree (the unit of work, issue #1161), by <see cref="WorkStatusRule"/> over the facts the events hold, and the counts of the stories below any item (epoch 4 E5 s1 t3). Nothing here writes: the
/// status is computed again each time the tree is read.
/// </summary>
internal sealed record PlanTreeStatus(IReadOnlyDictionary<string, WorkTaskStatus> Stories)
{
    /// <summary>The coder jobs and the code-gate rounds named for each item come from these events; a plan gate (or a document or feature gate) is no code gate.</summary>
    internal static PlanTreeStatus Of(PlanTreeNode root, IReadOnlyList<PlanReportMode.Event> events)
    {
        var byItem = events.ToLookup(e => e.WorkItem, StringComparer.Ordinal);
        var stories = new Dictionary<string, WorkTaskStatus>(StringComparer.Ordinal);
        var items = new Items(byItem);
        Collect(root, string.Empty, items, stories);

        return new PlanTreeStatus(stories) { GateFactsMade = items.Made };
    }

    /// <summary>How many code-gate facts the status made: one for each code-gate round of an item that was asked for, however many stories asked. A test reads it to see the work done once.</summary>
    internal int GateFactsMade { get; init; }

    /// <summary>The counts of the stories at or below <paramref name="node"/>.</summary>
    internal WorkProgress Progress(PlanTreeNode node) => WorkStatusRule.Count(node.Stories().Select(story => Stories[story.Path]));

    private static void Collect(PlanTreeNode node, string epic, Items byItem, Dictionary<string, WorkTaskStatus> into)
    {
        var epicPath = node.Level == "epic" ? node.Path : epic;
        if (node.Story is { } story)
        {
            into[node.Path] = WorkStatusRule.Task(Facts(story, node.Path, epicPath, byItem));
        }

        foreach (var child in node.Children)
        {
            Collect(child, epicPath, byItem, into);
        }
    }

    /// <summary>The facts of one story: its own events, the code gates named for it and for its epic. A story has no level below it, so there is no third list of gates.</summary>
    private static TaskFacts Facts(WorkStory story, string path, string epic, Items byItem)
    {
        var own = byItem.Events[path].ToList();
        List<CoderJobFact> jobs =
            [.. own.Where(e => e.Kind == PlanReportMode.JobKind && e.Role == RoleDescriptors.Coder).Select(e => new CoderJobFact(e.RecordId, e.State, e.End))];

        var work = own.Where(e => !IsCodeGate(e)).ToList();
        var open = work.Where(e => e.End is null).ToList();

        return new TaskFacts(story.Status, jobs, byItem.Gates(path), [], byItem.Gates(epic), own.Count > 0)
        {
            LastWork = work.Select(e => e.End).OfType<DateTimeOffset>().Select(at => (DateTimeOffset?)at).Max(),
            HasOpenWork = open.Count > 0,
            OpenSince = open.Select(e => e.Start).OfType<DateTimeOffset>().Select(at => (DateTimeOffset?)at).Min(),
        };
    }

    private static bool IsCodeGate(PlanReportMode.Event e) => e.Kind == PlanReportMode.RoundKind && e.Stage == nameof(Stage.CodeReview);

    /// <summary>When the round was resolved: the latest decision on one of its findings, never before its end; with no decision, its end.</summary>
    private static DateTimeOffset? ResolvedAt(PlanReportMode.Event round) =>
        round.DecidedAt is { } decided && (round.End is not { } end || decided > end) ? decided : round.End;

    /// <summary>
    /// The events by work item, and the code-gate facts of each item made ONCE: every story of an epic reads the gates of that epic, and a history of many gates there would
    /// otherwise be turned into facts again for each story. The lists are shared and never changed.
    /// </summary>
    private sealed class Items(ILookup<string, PlanReportMode.Event> events)
    {
        private readonly Dictionary<string, IReadOnlyList<GateRoundFact>> _gates = new(StringComparer.Ordinal);

        internal ILookup<string, PlanReportMode.Event> Events { get; } = events;

        internal int Made { get; private set; }

        internal IReadOnlyList<GateRoundFact> Gates(string item)
        {
            if (item.Length == 0)
            {
                return [];
            }

            if (!_gates.TryGetValue(item, out var facts))
            {
                facts = (List<GateRoundFact>)[.. Events[item].Where(IsCodeGate).Select(e => new GateRoundFact(e.RecordId, e.Verdict, e.Resolved, e.End) { ResolvedAt = ResolvedAt(e) })];
                _gates[item] = facts;
                Made += facts.Count;
            }

            return facts;
        }
    }
}
