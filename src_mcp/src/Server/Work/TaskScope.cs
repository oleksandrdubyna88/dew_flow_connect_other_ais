using System.Text;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;

namespace CoaiMcp.Server.Work;

/// <summary>The scope text of a story, or the one sentence that says why there is none.</summary>
internal sealed record TaskScopeText(string Text, string Refusal);

/// <summary>
/// The scope text a code round of a story is judged against (epoch 3 E5 s4 t1; spec F, P4; a story is the unit of work since issue #1161): made by ONE function from the story as the plan holds it at the
/// base commit — its title, its <c>dod</c> items, its files — and the title of its epic. The tool's own rule holds for it: the gate refuses a round with no scope, and a reviewer given the diff alone
/// cannot say whether it is the change that was asked for.
/// </summary>
/// <remarks>
/// <para><b>Every value goes through the redaction pass</b> (<see cref="Redaction.SafeText"/>) and is cut to a bound, so a secret-shaped value in a <c>dod</c> item, a file name or a title is not in the
/// text, and a story of any size gives a text of a bound size. The text is a scope even for a story with two words and no <c>dod</c>: its frame says what the change is judged against.</para>
/// <para><see cref="Make"/> is pure (a story and its epic in, one text out). <see cref="ReadAtAsync"/> reads the plan from git at the base commit, by the hardened reads of <see cref="GitWorkFolder"/> — never
/// the checkout, and never a later commit — through the loader of <c>validate_work</c>, so a story folded from old task folders has the same <c>dod</c> and files here as everywhere else.</para>
/// </remarks>
internal static class TaskScope
{
    private const int TitleLimit = 300;
    private const int ItemLimit = 2000;
    private const int FileLimit = 300;
    private const int MostItems = 50;
    private const int MostFiles = 100;

    public static string Make(WorkStory story, WorkEpic? epic)
    {
        var title = Safe(story.Title, TitleLimit, "(untitled)");
        var text = new StringBuilder();
        text.Append("# Scope: ").Append(title).Append("\n\n");
        text.Append("This change is one story of a work plan, made by a coder. It is judged against the story as the plan held it at the base commit: what the story must achieve, and the files it is meant to change.\n\n");
        text.Append("Story: ").Append(Described(title, story.Folder)).Append('\n');
        text.Append("Epic: ").Append(epic is null ? "(the epic file was not read)" : Described(Safe(epic.Title, TitleLimit, "(untitled)"), epic.Folder)).Append("\n\n");
        text.Append("## What must be true when it is done\n\n");
        Lines(text, [.. story.Dod.Select(item => $"{Safe(item.Id, 20, "d?")}: {Safe(item.Item, ItemLimit, "(no text)")}")], MostItems, "the story lists no definition of done");
        text.Append("\n\n## The files the story is meant to change\n\n");
        Lines(text, [.. story.Files.Select(file => Safe(file, FileLimit, "(no name)"))], MostFiles, "the story lists no files");

        return text.ToString();
    }

    /// <summary>The scope text of the story <paramref name="storyFile"/> as the commit <paramref name="baseCommit"/> holds it, or the sentence that says why there is none.</summary>
    public static async Task<TaskScopeText> ReadAtAsync(GitHistory git, string repoPath, string baseCommit, string storyFile, CancellationToken ct = default)
    {
        if (!GitHistory.IsCommitish(baseCommit))
        {
            return new TaskScopeText(string.Empty, "the base is not a full 40-character commit id");
        }

        if (Place(storyFile) is not var (featureFolder, below))
        {
            return new TaskScopeText(string.Empty, $"'{Redaction.SafeText(storyFile, 120)}' is not the story.yaml of a story of a plan (…/epoch-N/eN-x/stories/sN-x/story.yaml)");
        }

        if (await GitWorkFolder.OpenAsync(git, repoPath, baseCommit, featureFolder, ct) is not FolderOpen.Opened open)
        {
            return new TaskScopeText(string.Empty, $"the plan {featureFolder} cannot be read at the base commit {baseCommit[..12]}");
        }

        var feature = new WorkPlanLoader(open.Folder, new StrictYamlReader(), []).Load();
        var epic = feature?.AllEpics.FirstOrDefault(candidate => candidate.Stories.Any(story => story.Path == below));
        var found = epic?.Stories.First(story => story.Path == below);

        return found is { Loaded: true }
            ? new TaskScopeText(Make(found, epic), string.Empty)
            : new TaskScopeText(string.Empty, $"the story file {storyFile} cannot be read as a story at the base commit {baseCommit[..12]}");
    }

    /// <summary>The feature folder of a story file and the file's path below it, by the layout of a plan; null for a path that is not a story file of a plan.</summary>
    private static (string FeatureFolder, string Below)? Place(string storyFile)
    {
        if (!GitHistory.IsRepoRelative(storyFile) || storyFile.Contains('\\', StringComparison.Ordinal))
        {
            return null;
        }

        var parts = storyFile.Split('/');
        if (parts.Length < 6 || parts[^1] != "story.yaml" || parts[^3] != "stories" || !WorkTables.IsId(WorkTables.StoryIdPattern, parts[^2])
            || !WorkNames.IsEpic(parts[^4]) || !WorkNames.IsEpoch(parts[^5]))
        {
            return null;
        }

        return (string.Join('/', parts[..^5]), string.Join('/', parts[^5..]));
    }

    private static string Safe(string text, int limit, string whenEmpty)
    {
        var line = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        return line.Length == 0 ? whenEmpty : Redaction.SafeText(line, limit);
    }

    /// <summary>One line about a node: its title and its folder (its id).</summary>
    private static string Described(string title, string folder)
    {
        var id = Safe(folder, 100, string.Empty);

        return id.Length == 0 ? title : $"{title} ({id})";
    }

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
