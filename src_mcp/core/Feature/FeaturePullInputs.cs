using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoaiMcp.Core.Feature;

/// <summary>
/// <c>epics</c> as a review by issue reads it (issue #1295): each entry is ONE pull request of the feature, with the commit that brought it to the
/// main line and the stories it finished.
/// </summary>
/// <remarks>
/// coai has no sign-in to GitHub, so which pull requests belong to the feature is the caller's word. Everything that decides the review is therefore
/// required and refused when it is missing: a list that leaves the stories out would pass a large feature as a small one without anybody saying so.
/// </remarks>
public static partial class FeatureInputs
{
    /// <summary>The keys of a pull request's entry; only <c>branch</c> may be left out.</summary>
    public static readonly IReadOnlyList<string> PullKeys = [.. EpicKeys, "commit", "stories"];

    /// <summary>The most pull requests one call may name. More than the epics of a plan: a fix after the review is one more.</summary>
    public const int MaxPulls = 100;

    /// <summary>The most the pull requests may weigh, in UTF-8 bytes.</summary>
    public const int PullsMaxBytes = 64 * 1024;

    /// <summary>The most stories one entry may name.</summary>
    public const int MaxStories = 50;

    /// <summary>Reads <c>epics</c> as pull requests: <c>[{title, summary, branch?, pr, commit, stories}]</c>, 1–100 entries, ≤64 KB.</summary>
    public static FeatureInput<FeatureEpics> ParsePulls(string json)
    {
        var text = json ?? string.Empty;
        var bytes = Encoding.UTF8.GetByteCount(text);

        return text.Trim().Length == 0 ? PullsRefusal("epics was not given")
            : bytes > PullsMaxBytes ? PullsRefusal($"epics is {bytes} bytes, over the {PullsMaxBytes}-byte cap — a summary is a paragraph, not the diff")
            : Document(text, PullsFrom, PullsRefusal);
    }

    private static FeatureInput<FeatureEpics>.Refused PullsRefusal(string problem) =>
        new($"with `issue`, review_feature needs `epics` as a JSON array of {MinEpics} to {MaxPulls} entries, one for each MERGED pull request of the feature: "
            + "{\"pr\":12,\"commit\":\"<its merge or squash commit on the main line, or a..b when it was merged by rebase>\",\"title\":\"…\",\"summary\":\"…\","
            + "\"stories\":[\"<each story it finished>\"],\"branch\":\"…\"} — only branch is optional, and stories is [] when it finished none: "
            + $"{problem}.");

    private static FeatureInput<FeatureEpics> PullsFrom(JsonElement root) =>
        root.ValueKind != JsonValueKind.Array ? PullsRefusal($"it is a JSON {Kind(root)}, not an array")
        : root.GetArrayLength() is < MinEpics or > MaxPulls ? PullsRefusal($"it has {root.GetArrayLength()} entries")
        : Pulls([.. root.EnumerateArray()]);

    private static FeatureInput<FeatureEpics> Pulls(IReadOnlyList<JsonElement> entries)
    {
        var problem = entries.Select((entry, i) => PullProblem(entry, i + 1)).FirstOrDefault(p => p.Length > 0);
        if (problem is not null)
        {
            return PullsRefusal(problem);
        }

        var pulls = entries.Select(Pull).ToList();
        var twice = pulls.GroupBy(p => p.Pr).FirstOrDefault(g => g.Count() > 1);

        return twice is null
            ? new FeatureInput<FeatureEpics>.Accepted(new FeatureEpics(pulls))
            : PullsRefusal($"pull request {twice.Key} is named {twice.Count()} times");
    }

    private static string PullProblem(JsonElement entry, int number) =>
        EpicProblem(entry, number, PullKeys) is { Length: > 0 } shape ? shape
        : !Number().IsMatch(Text(entry, "pr")) ? $"entry {number} has no pr, or one that is not a number"
        : !Commits().IsMatch(Text(entry, "commit")) ? $"entry {number} has no commit, or one that is not a commit id of 7 to 64 hex digits (or two of them as a..b)"
        : StoriesProblem(entry, number);

    private static string StoriesProblem(JsonElement entry, int number) =>
        !entry.TryGetProperty("stories", out var stories) || stories.ValueKind != JsonValueKind.Array ? $"entry {number} has no stories array"
        : StoryListProblem(stories, number);

    private static string StoryListProblem(JsonElement stories, int number) =>
        stories.GetArrayLength() > MaxStories ? $"entry {number} names {stories.GetArrayLength()} stories, over the {MaxStories} allowed"
        : stories.EnumerateArray().Any(story => Story(story).Length == 0) ? $"entry {number} has a story that is not a title or a number"
        : string.Empty;

    private static FeatureEpic Pull(JsonElement entry) =>
        new(Text(entry, "title"), Text(entry, "summary"), Text(entry, "branch"), $"#{Text(entry, "pr").TrimStart('#')}")
        {
            Commit = Text(entry, "commit").ToLowerInvariant(),
            Stories = [.. entry.GetProperty("stories").EnumerateArray().Select(Story).Distinct(StringComparer.OrdinalIgnoreCase)],
        };

    /// <summary>A story as it is counted: one line, its spaces single, so two spellings of one title are one story.</summary>
    private static string Story(JsonElement story) => story.ValueKind switch
    {
        JsonValueKind.String => Spaces().Replace((story.GetString() ?? string.Empty).Trim(), " "),
        JsonValueKind.Number => story.GetRawText(),
        _ => string.Empty,
    };

    [GeneratedRegex("^#?[1-9][0-9]{0,8}$", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    [GeneratedRegex(@"^[0-9a-fA-F]{7,64}(?:\.\.[0-9a-fA-F]{7,64})?$", RegexOptions.CultureInvariant)]
    private static partial Regex Commits();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
