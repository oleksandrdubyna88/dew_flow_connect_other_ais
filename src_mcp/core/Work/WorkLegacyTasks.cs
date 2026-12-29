namespace CoaiMcp.Core.Work;

/// <summary>One old <c>task.yaml</c> as it was read: only what the fold uses. <see cref="Loaded"/> is false when the file had a fault (that fault is already an error).</summary>
internal sealed record WorkLegacyTask(
    string Folder, string Path, bool Loaded, string Kind, int Complexity, IReadOnlyList<string> Files, IReadOnlyList<WorkDod> Dod, SecurityFlag Security, string Status);

/// <summary>
/// Folds the old task folders of a story into the story (issue #1161: the story is the last level of the plan). Plans written before the change hold
/// <c>stories/sN-x/tasks/tN-y/task.yaml</c>; such a plan must keep reading, so a story whose own file has no work keys takes them from its tasks. Nothing here writes, and no new error is made:
/// a fault in a task file is the error the loader already reported for it.
/// </summary>
/// <remarks>
/// <para>The rules (also in <c>shared/work-method.md</c>): <c>kind</c> is <c>security</c> when any task is; else the one kind every task shares; else <c>code</c>. <c>complexity</c> is the highest.
/// <c>parallel</c> is false — the order of the tasks inside the story is gone, so the story runs alone. <c>files</c> are every task's, in task order, without repeats. <c>dod</c> is every task's items
/// in task order, numbered again <c>d1..dN</c>, each item led by its task folder. <c>security</c> is true when any task says true or is kind security, false when EVERY task says false, else absent
/// (a mix of false and absent says nothing). <c>status</c> is <c>done</c> when every task declares done, empty when none declares one, <c>open</c> when none declares more than open, else
/// <c>in-progress</c>. A task's <c>dependsOn</c> is not read: inside the story the order is gone, and a task could only name a task of its own story or of an epic its epic depends on, an edge the
/// story keeps through its epic.</para>
/// </remarks>
internal static class WorkLegacyTasks
{
    internal static WorkStory Fold(string folder, string node, string path, bool storyLoaded, string title, IReadOnlyList<string> dependsOn, IReadOnlyList<WorkLegacyTask> tasks)
    {
        var read = tasks.Where(task => task.Loaded).ToList();

        return new WorkStory(
            folder, node, path, storyLoaded && read.Count == tasks.Count, title, dependsOn, Kind(read), read.Select(task => task.Complexity).DefaultIfEmpty(0).Max(), Parallel: false,
            [.. read.SelectMany(task => task.Files).Distinct(StringComparer.Ordinal)], Dod(read), Security(read))
        {
            Status = Status(read),
            LegacyTaskPaths = [.. tasks.Select(task => task.Path)],
        };
    }

    private static string Kind(List<WorkLegacyTask> tasks)
    {
        if (tasks.Any(task => task.Kind == "security"))
        {
            return "security";
        }

        var kinds = tasks.Select(task => task.Kind).Distinct(StringComparer.Ordinal).ToList();

        return kinds.Count == 1 ? kinds[0] : "code";
    }

    private static List<WorkDod> Dod(List<WorkLegacyTask> tasks) =>
        [.. tasks.SelectMany(task => task.Dod.Select(item => $"{task.Folder}: {item.Item}")).Select((item, index) => new WorkDod($"d{index + 1}", item))];

    private static SecurityFlag Security(List<WorkLegacyTask> tasks)
    {
        if (tasks.Any(task => task.Security == SecurityFlag.True || task.Kind == "security"))
        {
            return SecurityFlag.True;
        }

        return tasks.Count > 0 && tasks.All(task => task.Security == SecurityFlag.False) ? SecurityFlag.False : SecurityFlag.Absent;
    }

    private static string Status(List<WorkLegacyTask> tasks)
    {
        if (tasks.All(task => task.Status.Length == 0))
        {
            return string.Empty;
        }

        if (tasks.All(task => task.Status == "done"))
        {
            return "done";
        }

        return tasks.All(task => task.Status is "" or "open") ? "open" : "in-progress";
    }
}
