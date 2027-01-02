using CoaiMcp.Core.Feature;
using CoaiMcp.Runners.Context;

namespace CoaiMcp.Runners.Feature;

/// <summary>What a reviewer is told about the change set of one feature, in the place where a range says what its base is. Pure.</summary>
internal static class FeatureNotes
{
    /// <summary>The most file names one list shows; the rest are counted.</summary>
    private const int MostNames = 80;

    public static string Of(FeatureCommits commits, FeatureTree without, IReadOnlyList<ChangedFile> shown)
    {
        var now = shown.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var gone = without.Touched.Where(path => !now.Contains(path) && !DiffExclusions.Excludes(path)).ToList();

        return string.Concat(
            $"the commit before the first of this feature's {commits.NewestFirst.Count} pull request(s). Other work was merged between and after them: it is NOT in the list below, which holds this feature alone, in the lines of head",
            List("these files were changed by OTHER work after this feature changed them, so a line shown as this feature's may carry later work, or be later work entirely", [.. without.ChangedLater.Where(now.Contains)]),
            List("this feature changed these files too, and nothing of that is left at head (reverted, replaced or removed since)", gone));
    }

    private static string List(string what, IReadOnlyList<string> paths) =>
        paths.Count == 0 ? string.Empty
        : $"\n- {what}: {string.Join(", ", paths.Take(MostNames).Select(path => $"`{path}`"))}{(paths.Count > MostNames ? $" and {paths.Count - MostNames} more" : string.Empty)}";
}
