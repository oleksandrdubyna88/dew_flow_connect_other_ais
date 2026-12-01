using System.Text;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;

namespace CoaiMcp.Server.Work;

/// <summary>The scope text of a task, or the one sentence that says why there is none.</summary>
internal sealed record TaskScopeText(string Text, string Refusal);

/// <summary>
/// The scope text a code round of a task is judged against (epoch 3 E5 s4 t1; spec F, P4): made by ONE function from the task file at the base commit — its title, its <c>dod</c> items, its files — and the titles of its story and its epic. The tool's own rule holds
/// for it: the gate refuses a round with no scope, and a reviewer given the diff alone cannot say whether it is the change that was asked for.
/// </summary>
/// <remarks>
/// <para><b>Every value goes through the redaction pass</b> (<see cref="Redaction.SafeText"/>) and is cut to a bound, so a secret-shaped value in a <c>dod</c> item, a file name or a title is not in the text, and a task file of any size gives a text of a bound size. The text is a scope even
/// for a task with two words and no <c>dod</c>: its frame says what the change is judged against.</para>
/// <para>Pure (<see cref="Make"/>: three texts in, one text out); <see cref="ReadAtAsync"/> only reads the three files from git at the base commit, by the hardened reads — never the checkout, and never a later commit.</para>
/// </remarks>
internal static class TaskScope
{
    private const int TitleLimit = 300;
    private const int ItemLimit = 2000;
    private const int FileLimit = 300;
    private const int MostItems = 50;
    private const int MostFiles = 100;

    public static string Make(string taskYaml, string storyYaml, string epicYaml)
    {
        var task = MapOf(taskYaml);
        var title = Safe(Scalar(task, "title"), TitleLimit, "(untitled)");
        var text = new StringBuilder();
        text.Append("# Scope: ").Append(title).Append("\n\n");
        text.Append("This change is one task of a work plan, made by a coder. It is judged against the task's own file as it was at the base commit: what the task must achieve, and the files it is meant to change.\n\n");
        text.Append("Task: ").Append(Described(task, title, "task")).Append('\n');
        text.Append("Story: ").Append(Described(MapOf(storyYaml), null, "story")).Append('\n');
        text.Append("Epic: ").Append(Described(MapOf(epicYaml), null, "epic")).Append("\n\n");
        text.Append("## What must be true when it is done\n\n");
        Lines(text, Dod(task), MostItems, "the task file lists no definition of done");
        text.Append("\n\n## The files the task is meant to change\n\n");
        Lines(text, Files(task), MostFiles, "the task file lists no files");

        return text.ToString();
    }

    /// <summary>The scope text of the task <paramref name="taskFile"/> as the commit <paramref name="baseCommit"/> holds it, or the sentence that says why there is none.</summary>
    public static async Task<TaskScopeText> ReadAtAsync(GitHistory git, string repoPath, string baseCommit, string taskFile, CancellationToken ct = default)
    {
        if (!GitHistory.IsCommitish(baseCommit))
        {
            return new TaskScopeText(string.Empty, "the base is not a full 40-character commit id");
        }

        if (Places(taskFile) is not var (storyFile, epicFile))
        {
            return new TaskScopeText(string.Empty, $"'{Redaction.SafeText(taskFile, 120)}' is not the task.yaml of a task of a plan (…/stories/sN-x/tasks/tN-x/task.yaml)");
        }

        var task = await git.FileAtAsync(repoPath, baseCommit, taskFile, ct);
        if (task is not { Ran: true, Ok: true })
        {
            return new TaskScopeText(string.Empty, $"the task file {taskFile} cannot be read at the base commit {baseCommit[..12]}: it is not in that commit");
        }

        var story = await git.FileAtAsync(repoPath, baseCommit, storyFile, ct);
        var epic = await git.FileAtAsync(repoPath, baseCommit, epicFile, ct);

        return new TaskScopeText(Make(task.Out, story is { Ran: true, Ok: true } ? story.Out : string.Empty, epic is { Ran: true, Ok: true } ? epic.Out : string.Empty), string.Empty);
    }

    /// <summary>The story file and the epic file of a task file, by the layout of a plan; null for a path that is not a task file of a plan.</summary>
    private static (string Story, string Epic)? Places(string taskFile)
    {
        if (!GitHistory.IsRepoRelative(taskFile) || taskFile.Contains('\\', StringComparison.Ordinal))
        {
            return null;
        }

        var parts = taskFile.Split('/');
        if (parts.Length < 5 || parts[^1] != "task.yaml" || parts[^2].Length == 0 || parts[^3] != "tasks" || parts[^5] != "stories"
            || !WorkTables.IsId(WorkTables.TaskIdPattern, parts[^2]) || !WorkTables.IsId(WorkTables.StoryIdPattern, parts[^4]))
        {
            return null;
        }

        var epicFolder = string.Join('/', parts[..^5]);

        return (string.Join('/', parts[..^3]) + "/story.yaml", (epicFolder.Length == 0 ? string.Empty : epicFolder + "/") + "epic.yaml");
    }

    private static YamlMap? MapOf(string text) =>
        text.Length > 0 && new StrictYamlReader().Read(text) is YamlRead.Parsed { Root: YamlMap map } ? map : null;

    private static string Scalar(YamlMap? map, string key) => (map?.Find(key)?.Value as YamlScalar)?.Text ?? string.Empty;

    private static string Safe(string text, int limit, string whenEmpty)
    {
        var line = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        return line.Length == 0 ? whenEmpty : Redaction.SafeText(line, limit);
    }

    /// <summary>One line about a node: its title and its id, or that its file was not read.</summary>
    private static string Described(YamlMap? map, string? title, string what)
    {
        if (map is null)
        {
            return $"(the {what} file was not read)";
        }

        var shown = title ?? Safe(Scalar(map, "title"), TitleLimit, "(untitled)");
        var id = Safe(Scalar(map, "id"), 100, string.Empty);

        return id.Length == 0 ? shown : $"{shown} ({id})";
    }

    private static IReadOnlyList<string> Dod(YamlMap? task) =>
        task?.Find("dod")?.Value is YamlList list
            ? [.. list.Items.OfType<YamlMap>().Select(item => $"{Safe(Scalar(item, "id"), 20, "d?")}: {Safe(Scalar(item, "item"), ItemLimit, "(no text)")}")]
            : [];

    private static IReadOnlyList<string> Files(YamlMap? task) =>
        task?.Find("files")?.Value is YamlList list
            ? [.. list.Items.OfType<YamlScalar>().Select(item => Safe(item.Text, FileLimit, "(no name)"))]
            : [];

    private static void Lines(StringBuilder text, IReadOnlyList<string> lines, int most, string none)
    {
        if (lines.Count == 0)
        {
            text.Append("- (").Append(none).Append(')');

            return;
        }

        text.Append(string.Join('\n', lines.Take(most).Select(line => "- " + line)));
        if (lines.Count > most)
        {
            text.Append("\n- (and ").Append(lines.Count - most).Append(" more)");
        }
    }
}
