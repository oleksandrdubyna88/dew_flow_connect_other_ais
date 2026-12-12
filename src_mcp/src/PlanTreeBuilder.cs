using CoaiMcp.Core.Work;

namespace CoaiMcp;

/// <summary>
/// One item of the tree with the items below it. <see cref="Path"/> is the spelling a caller sends as <c>workItem</c> (from the repository's top level, written with <c>/</c>); <see cref="ErrorNode"/> is the
/// item's folder path as the validator names it in an error (the containers <c>stories</c> and <c>tasks</c> left out; empty for the feature). <see cref="Task"/> is set for a task only.
/// </summary>
internal sealed record PlanTreeNode(
    string Path, string Folder, string Parent, string Level, string ErrorNode, string Title, bool Loaded, WorkTask? Task, IReadOnlyList<PlanTreeNode> Children)
{
    /// <summary>This item, then every item below it, parents before children, in the order the loader read them (the order a person numbers them).</summary>
    internal IEnumerable<PlanTreeNode> Walk() => Children.SelectMany(child => child.Walk()).Prepend(this);

    internal IEnumerable<PlanTreeNode> Tasks() => Walk().Where(node => node.Task is not null);
}

/// <summary>Makes the <see cref="PlanTreeNode"/> tree of what the loader of <c>validate_work</c> read — the loader's records, never a second parse of the files.</summary>
internal static class PlanTreeBuilder
{
    internal static PlanTreeNode Build(WorkFeature feature, string prefix, string featureFolder)
    {
        var epochs = feature.Epochs.Select(epoch => Epoch(epoch, prefix, prefix)).ToList();

        return new PlanTreeNode(prefix, featureFolder, string.Empty, "feature", string.Empty, feature.Title, feature.Loaded, null, epochs);
    }

    private static PlanTreeNode Epoch(WorkEpoch epoch, string prefix, string parent)
    {
        var path = Join(prefix, FolderOf(epoch.Path));
        var epics = epoch.Epics.Select(epic => Epic(epic, prefix, path)).ToList();

        return new PlanTreeNode(path, epoch.Folder, parent, "epoch", epoch.Node, epoch.Title, epoch.Loaded, null, epics);
    }

    private static PlanTreeNode Epic(WorkEpic epic, string prefix, string parent)
    {
        var path = Join(prefix, FolderOf(epic.Path));
        var stories = epic.Stories.Select(story => Story(story, prefix, path)).ToList();

        return new PlanTreeNode(path, epic.Folder, parent, "epic", epic.Node, epic.Title, epic.Loaded, null, stories);
    }

    private static PlanTreeNode Story(WorkStory story, string prefix, string parent)
    {
        var path = Join(prefix, FolderOf(story.Path));
        var tasks = story.Tasks.Select(task => new PlanTreeNode(Join(prefix, FolderOf(task.Path)), task.Folder, path, "task", task.Node, task.Title, task.Loaded, task, [])).ToList();

        return new PlanTreeNode(path, story.Folder, parent, "story", story.Node, story.Title, story.Loaded, null, tasks);
    }

    /// <summary>The folder a plan file sits in: its path from the feature folder without the file name.</summary>
    private static string FolderOf(string filePath) => filePath[..filePath.LastIndexOf('/')];

    private static string Join(string prefix, string relative) => prefix.Length == 0 ? relative : prefix + "/" + relative;
}
