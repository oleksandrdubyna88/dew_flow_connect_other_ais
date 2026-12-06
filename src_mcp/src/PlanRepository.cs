namespace CoaiMcp;

/// <summary>
/// Which recorded checkouts belong to the repository a plan is read in (<see cref="PlanEvents"/>). A checkout is placed by the files git keeps, never by starting git:
/// <list type="bullet">
/// <item>a checkout that EXISTS is this repository's when its git folder is this repository's common git folder — <c>.git</c> as a folder, or the <c>.git</c> file of a linked worktree and the
/// <c>commondir</c> file it leads to;</item>
/// <item>a checkout that is GONE (or was never recorded) is this repository's when a commit recorded in it is an object of this repository: a loose object file, or a name in a pack index
/// (<see cref="GitObjectNames"/>);</item>
/// <item>anything else is not this repository's, and is counted as left out.</item>
/// </list>
/// Two checkout strings that name the same folder (<c>a/b/..</c> and <c>a</c>) are one checkout. What this does not see: a symbolic link to a checkout counts as a different folder, objects in an
/// alternate object store (<c>objects/info/alternates</c>) are not looked for, and a commit that git has pruned no longer places a gone checkout.
/// </summary>
internal sealed class PlanRepository
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly string? _commonDir;
    private readonly GitObjectNames? _objects;

    private PlanRepository(string? commonDir)
    {
        _commonDir = commonDir;
        _objects = commonDir is null ? null : new GitObjectNames(Path.Combine(commonDir, "objects"));
    }

    private enum Place
    {
        Here,
        Another,
        Gone,
    }

    internal static PlanRepository At(string repositoryRoot) => new(GitFolders.CommonDir(repositoryRoot));

    /// <summary>The events of this repository, and how many of the others were left out and why.</summary>
    internal PlanEvents.Read Keep(IReadOnlyList<PlanReportMode.Event> events)
    {
        var kept = new List<PlanReportMode.Event>();
        var (another, notPlaced) = (0, 0);
        foreach (var checkout in events.GroupBy(e => Normal(e.Checkout), PathComparer))
        {
            switch (PlaceOf(checkout.Key, checkout))
            {
                case Place.Here:
                    kept.AddRange(checkout);
                    break;
                case Place.Another:
                    another += checkout.Count();
                    break;
                default:
                    notPlaced += checkout.Count();
                    break;
            }
        }

        return new PlanEvents.Read(kept, new PlanEvents.LeftOut(another, notPlaced));
    }

    private Place PlaceOf(string checkout, IEnumerable<PlanReportMode.Event> recorded)
    {
        if (_commonDir is null)
        {
            return Place.Gone;
        }

        if (checkout.Length > 0 && Directory.Exists(checkout))
        {
            var root = PlanReportMode.RepositoryRoot(checkout);
            if (root is not null && GitFolders.CommonDir(root) is { } common)
            {
                return string.Equals(common, _commonDir, PathComparison) ? Place.Here : Place.Another;
            }
        }

        return recorded.Select(e => e.Commit).Where(commit => commit.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Any(_objects!.Has) ? Place.Here : Place.Gone;
    }

    /// <summary>A recorded checkout as one spelling: the full path with no trailing separator; empty when none was recorded or it is not a full path.</summary>
    private static string Normal(string checkout)
    {
        if (checkout.Length == 0 || checkout.Contains('\0') || !Path.IsPathFullyQualified(checkout))
        {
            return string.Empty;
        }

        return GitFolders.Normal(checkout);
    }
}

/// <summary>The common git folder of a checkout, read from the files git keeps.</summary>
internal static class GitFolders
{
    /// <summary>The longest <c>.git</c> file or <c>commondir</c> file read; a real one is one short line.</summary>
    private const long MaxPointerBytes = 4096;

    /// <summary>
    /// The common git folder of the checkout at <paramref name="root"/> (the folder that holds <c>.git</c>): <c>.git</c> itself when it is a folder; for a linked worktree, whose <c>.git</c> is a file
    /// <c>gitdir: &lt;folder&gt;</c>, the folder its <c>commondir</c> file names (relative to that folder), or that folder when it has none. Null when there is no git folder to read.
    /// </summary>
    internal static string? CommonDir(string root)
    {
        var git = Path.Combine(root, ".git");
        if (Directory.Exists(git))
        {
            return Normal(git);
        }

        var line = Small(git)?.Split('\n').Select(one => one.Trim()).FirstOrDefault(one => one.StartsWith("gitdir:", StringComparison.Ordinal));
        if (line is null || line["gitdir:".Length..].Trim() is not { Length: > 0 } pointer)
        {
            return null;
        }

        var gitDir = Normal(Path.Combine(root, pointer));
        var common = Small(Path.Combine(gitDir, "commondir"))?.Trim();

        return string.IsNullOrEmpty(common) ? gitDir : Normal(Path.Combine(gitDir, common));
    }

    internal static string Normal(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    /// <summary>The text of a small file, or null when it is not a file, is larger than a pointer file can be, or cannot be read.</summary>
    private static string? Small(string file)
    {
        try
        {
            var info = new FileInfo(file);

            return info.Exists && info.Length <= MaxPointerBytes ? File.ReadAllText(file) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
