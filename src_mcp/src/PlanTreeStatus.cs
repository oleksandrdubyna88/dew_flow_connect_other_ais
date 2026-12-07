using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp;

/// <summary>
/// The computed status of every task of a tree, by <see cref="WorkStatusRule"/> over the facts the events hold, and the counts of the tasks below any item (epoch 4 E5 s1 t3). Nothing here writes: the
/// status is computed again each time the tree is read.
/// </summary>
internal sealed record PlanTreeStatus(IReadOnlyDictionary<string, WorkTaskStatus> Tasks)
{
    /// <summary>The coder jobs and the code-gate rounds named for each item come from these events; a plan gate (or a document or feature gate) is no code gate.</summary>
    internal static PlanTreeStatus Of(PlanTreeNode root, IReadOnlyList<PlanReportMode.Event> events)
    {
        var byItem = events.ToLookup(e => e.WorkItem, StringComparer.Ordinal);
        var tasks = new Dictionary<string, WorkTaskStatus>(StringComparer.Ordinal);
        var items = new Items(byItem);
        Collect(root, string.Empty, string.Empty, items, tasks);

        return new PlanTreeStatus(tasks) { GateFactsMade = items.Made };
    }

    /// <summary>How many code-gate facts the status made: one for each code-gate round of an item that was asked for, however many tasks asked. A test reads it to see the work done once.</summary>
    internal int GateFactsMade { get; init; }

    /// <summary>The counts of the tasks at or below <paramref name="node"/>.</summary>
    internal WorkProgress Progress(PlanTreeNode node) => WorkStatusRule.Count(node.Tasks().Select(task => Tasks[task.Path]));

    private static void Collect(PlanTreeNode node, string epic, string story, Items byItem, Dictionary<string, WorkTaskStatus> into)
    {
        var (epicPath, storyPath) = node.Level switch
        {
            "epic" => (node.Path, story),
            "story" => (epic, node.Path),
            _ => (epic, story),
        };
        if (node.Task is { } task)
        {
            into[node.Path] = WorkStatusRule.Task(Facts(task, node.Path, storyPath, epicPath, byItem));
        }

        foreach (var child in node.Children)
        {
            Collect(child, epicPath, storyPath, byItem, into);
        }
    }

    private static TaskFacts Facts(WorkTask task, string path, string story, string epic, Items byItem)
    {
        var own = byItem.Events[path].ToList();
        List<CoderJobFact> jobs =
            [.. own.Where(e => e.Kind == PlanReportMode.JobKind && e.Role == RoleDescriptors.Coder).Select(e => new CoderJobFact(e.RecordId, e.State, e.End))];

        var work = own.Where(e => !IsCodeGate(e)).ToList();
        var open = work.Where(e => e.End is null).ToList();

        return new TaskFacts(task.Status, jobs, byItem.Gates(path), byItem.Gates(story), byItem.Gates(epic), own.Count > 0)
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
    /// The events by work item, and the code-gate facts of each item made ONCE: every task of a story or an epic reads the gates of that story or epic, and a history of many gates there would
    /// otherwise be turned into facts again for each task. The lists are shared and never changed.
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
