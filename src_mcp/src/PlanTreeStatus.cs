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
        Collect(root, string.Empty, string.Empty, byItem, tasks);

        return new PlanTreeStatus(tasks);
    }

    /// <summary>The counts of the tasks at or below <paramref name="node"/>.</summary>
    internal WorkProgress Progress(PlanTreeNode node) => WorkStatusRule.Count(node.Tasks().Select(task => Tasks[task.Path]));

    private static void Collect(PlanTreeNode node, string epic, string story, ILookup<string, PlanReportMode.Event> byItem, Dictionary<string, WorkTaskStatus> into)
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

    private static TaskFacts Facts(WorkTask task, string path, string story, string epic, ILookup<string, PlanReportMode.Event> byItem)
    {
        var own = byItem[path].ToList();
        List<CoderJobFact> jobs =
            [.. own.Where(e => e.Kind == PlanReportMode.JobKind && e.Role == RoleDescriptors.Coder).Select(e => new CoderJobFact(e.RecordId, e.State, e.End))];

        return new TaskFacts(task.Status, jobs, Gates(byItem, path), Gates(byItem, story), Gates(byItem, epic), own.Count > 0);
    }

    private static List<GateRoundFact> Gates(ILookup<string, PlanReportMode.Event> byItem, string item) =>
        item.Length == 0
            ? []
            : [.. byItem[item].Where(e => e.Kind == PlanReportMode.RoundKind && e.Stage == nameof(Stage.CodeReview)).Select(e => new GateRoundFact(e.RecordId, e.Verdict, e.Resolved, e.End))];
}
