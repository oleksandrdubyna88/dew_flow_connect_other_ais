namespace CoaiMcp.Core.Rounds;

/// <summary>What a call means for a feature review that is already on record.</summary>
public enum FeatureMeaning
{
    /// <summary>The same base, or the same commits: the review on record goes on, by its own rules.</summary>
    TheSame,

    /// <summary>More commits while the second round is owed for a blocking finding: the fix, and the second round reads it.</summary>
    TheFix,

    /// <summary>Nothing was reviewed so far, so this is a first review whatever was named before.</summary>
    AFirstReview,

    /// <summary>Other commits, or another base: another review, opened by <c>again</c>.</summary>
    Another,
}

/// <summary>
/// The commits of a feature as a session keeps them in place of a base (issue #1295), and what a later call with other commits means. Pure.
/// </summary>
/// <remarks>
/// A review by issue has no base to be known by: HEAD moves with everybody's work, and the feature does not. Its own commits are what it is, so they
/// are written down where a plan's review writes its base, and <see cref="FeatureBases"/> asks here which of the two it was given.
/// </remarks>
public static class FeatureCommitSet
{
    private const string Prefix = "commits:";

    /// <summary>The set as one line: sorted, so the order a caller named the pull requests in says nothing.</summary>
    public static string Of(IEnumerable<string> commits) => Prefix + string.Join(',', commits.Order(StringComparer.Ordinal));

    /// <summary>Whether a recorded base is a set of commits.</summary>
    public static bool IsOne(string recorded) => recorded.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Whether <paramref name="asked"/> holds every commit of <paramref name="recorded"/> and at least one more.</summary>
    public static bool Grew(string recorded, string asked) =>
        IsOne(recorded) && IsOne(asked) && Commits(asked).IsProperSupersetOf(Commits(recorded));

    /// <summary>What differs, for the sentence of a refusal: how many commits are new and how many are missing.</summary>
    public static (int Added, int Missing) Difference(string recorded, string asked) =>
        (Commits(asked).Except(Commits(recorded)).Count(), Commits(recorded).Except(Commits(asked)).Count());

    private static HashSet<string> Commits(string set) =>
        [.. (IsOne(set) ? set[Prefix.Length..] : string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries)];
}
