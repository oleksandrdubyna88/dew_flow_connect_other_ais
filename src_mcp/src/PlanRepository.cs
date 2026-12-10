using CoaiMcp.Runners.Files;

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
/// Every folder is compared at its real path (<see cref="RealPath"/>, the one road through links): two checkout strings that name the same folder (<c>a/b/..</c> and <c>a</c>, or a symbolic link
/// to <c>a</c>) are one checkout, and a <c>.git</c> or <c>commondir</c> pointer is followed the way the disk follows it. A checkout string that cannot be resolved (<c>missing/..</c>, a link loop)
/// is placed by its commit alone, one event at a time. What this does not see: objects in an alternate object store (<c>objects/info/alternates</c>) are not looked for, and a commit that git
/// has pruned no longer places a gone checkout.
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

    /// <summary>
    /// The <paramref name="wanted"/> events of this repository, and how many wanted ones were left out and why. Every event is EVIDENCE for its checkout, wanted or not: a commit recorded under
    /// another feature still places the checkout an event of this feature was made in.
    /// </summary>
    internal PlanEvents.Read Keep(IReadOnlyList<PlanReportMode.Event> events, Func<PlanReportMode.Event, bool> wanted)
    {
        var kept = new List<PlanReportMode.Event>();
        var (another, notPlaced) = (0, 0);
        foreach (var checkout in Checkouts(events))
        {
            var mine = checkout.Where(wanted).ToList();
            if (mine.Count == 0)
            {
                continue;
            }

            switch (PlaceOf(checkout.Key, checkout))
            {
                case Place.Here:
                    kept.AddRange(mine);
                    break;
                case Place.Another:
                    another += mine.Count;
                    break;
                default:
                    notPlaced += mine.Count;
                    break;
            }
        }

        return new PlanEvents.Read(kept, new PlanEvents.LeftOut(another, notPlaced));
    }

    /// <summary>
    /// The events by the real folder they were recorded in; an event with no folder that resolves is its own group, so one commit never places another event's checkout. Each distinct spelling is
    /// resolved once: a history of many events from one checkout walks the disk once for it.
    /// </summary>
    private static IEnumerable<IGrouping<string, PlanReportMode.Event>> Checkouts(IReadOnlyList<PlanReportMode.Event> events)
    {
        var resolved = new Dictionary<string, string>(StringComparer.Ordinal);
        string Once(string spelling)
        {
            if (!resolved.TryGetValue(spelling, out var folder))
            {
                folder = Real(spelling);
                resolved[spelling] = folder;
            }

            return folder;
        }

        var byFolder = events.Select(e => (Folder: Once(e.Checkout), Event: e)).ToList();

        return byFolder.Where(one => one.Folder.Length > 0).GroupBy(one => one.Folder, one => one.Event, PathComparer)
            .Concat(byFolder.Where(one => one.Folder.Length == 0).Select(one => new[] { one.Event }.GroupBy(_ => string.Empty).Single()));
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

    /// <summary>A recorded checkout at its real path; empty when none was recorded, it is not a full path, or it cannot be resolved.</summary>
    private static string Real(string checkout) =>
        checkout.Length == 0 || checkout.Contains('\0') || !Path.IsPathFullyQualified(checkout) ? string.Empty : GitFolders.Real(checkout) ?? string.Empty;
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
            return Real(git);
        }

        return PointerOf(git) is { } pointer ? CommonOf(Real(Path.Combine(root, pointer))) : null;
    }

    /// <summary>The folder a linked worktree's <c>.git</c> file names (<c>gitdir: &lt;folder&gt;</c>), as written; null when there is no such line.</summary>
    private static string? PointerOf(string gitFile)
    {
        var line = Small(gitFile)?.Split('\n').Select(one => one.Trim()).FirstOrDefault(one => one.StartsWith("gitdir:", StringComparison.Ordinal));

        return line?["gitdir:".Length..].Trim() is { Length: > 0 } pointer ? pointer : null;
    }

    /// <summary>The common git folder of a worktree's own git folder: the folder its <c>commondir</c> file names, or the folder itself when it has none; null when it cannot be resolved.</summary>
    private static string? CommonOf(string? gitDir)
    {
        if (gitDir is null)
        {
            return null;
        }

        var common = Small(Path.Combine(gitDir, "commondir"))?.Trim();

        return string.IsNullOrEmpty(common) ? gitDir : Real(Path.Combine(gitDir, common));
    }

    /// <summary>The real path of <paramref name="path"/> with no trailing separator (<see cref="RealPath"/>), or null when it cannot be resolved; never the spelling as a fallback.</summary>
    internal static string? Real(string path) => RealPath.Resolve(path) is { Ok: true } real ? Path.TrimEndingDirectorySeparator(real.Path) : null;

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
