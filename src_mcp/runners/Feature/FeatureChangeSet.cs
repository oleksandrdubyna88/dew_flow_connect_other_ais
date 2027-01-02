using CoaiMcp.Runners.Context;

namespace CoaiMcp.Runners.Feature;

/// <summary>HEAD without one feature, as a git tree, and what a reviewer has to know about the files it is compared in.</summary>
/// <param name="Tree">The tree to compare HEAD with. It stands in the temporary objects of the <see cref="FeatureGit"/> that made it.</param>
/// <param name="ChangedLater">Files of the feature that other work changed after it, by the name they have now.</param>
/// <param name="Touched">Every file the feature changed, by the name it has now — the last name it had when it is gone.</param>
internal sealed record FeatureTree(string Tree, IReadOnlyList<string> ChangedLater, IReadOnlyList<string> Touched);

/// <summary>
/// Takes one feature's pull requests back out of HEAD, so that a comparison with HEAD shows that feature and nothing that was merged between its parts
/// (issue #1295).
/// </summary>
/// <remarks>
/// <para><b>Why not a range.</b> Other work is merged between the pull requests of a feature. On this product's own history the range from the first of two
/// pull requests to HEAD held 751 files, and the two pull requests 49.</para>
/// <para><b>How.</b> Newest first, each change is merged backwards: <c>git merge-tree</c> with the commit AFTER it as the base, the tree so far on one side
/// and the commit BEFORE it on the other. What remains is HEAD without the feature, and the difference to HEAD is the feature in the lines of today.</para>
/// <para><b>What it cannot know is said, not guessed.</b> Where other work changed the same lines later, git is told to take them out with the feature
/// (<c>-X theirs</c>), so they appear as the feature's own, with today's text. <see cref="FeatureTree.ChangedLater"/> names those files.</para>
/// </remarks>
internal static class FeatureChangeSet
{
    private sealed record Entry(string Mode, string Oid);

    public static async Task<FeatureTree> BuildAsync(FeatureGit git, FeatureCommits commits, CancellationToken ct)
    {
        var empty = (await git.RunAsync(["hash-object", "-t", "tree", "--stdin"], ct)).Out.Trim();
        var tree = commits.Head;
        empty = await CommitOfAsync(git, empty, ct);
        var walk = FeatureFiles.Follow(await HistoryAsync(git, commits, ct), commits.All.ToHashSet(StringComparer.Ordinal));
        var touched = walk.Touched.ToHashSet(StringComparer.Ordinal);
        foreach (var change in commits.NewestFirst)
        {
            tree = await WithoutAsync(git, tree, change, empty, touched, ct);
        }

        tree = (await git.RunAsync(["rev-parse", "--verify", $"{tree}^{{tree}}"], ct)).Out.Trim();

        return new FeatureTree(tree, walk.ChangedLater, walk.Touched);
    }

    /// <summary>A temporary commit over a tree: until git 2.45 <c>merge-tree</c> takes only commits for its two sides.</summary>
    private static async Task<string> CommitOfAsync(FeatureGit git, string tree, CancellationToken ct) =>
        (await git.RunAsync(["commit-tree", tree, "-m", "coai: HEAD without one feature"], ct)).Out.Trim();

    /// <summary>A commit over the tree without one change. The first step starts from HEAD itself.</summary>
    private static async Task<string> WithoutAsync(FeatureGit git, string tree, FeatureChange change, string empty, HashSet<string> touched, CancellationToken ct)
    {
        var before = change.Before.Length > 0 ? change.Before : empty;
        var (exit, output) = await MergedAsync(git, [$"--merge-base={change.After}", tree, before], empty, ct);
        var fields = output.Split('\0');
        var open = exit == 0 ? [] : fields.Skip(1).TakeWhile(path => path.Length > 0);
        string[] unsettled = [.. open.Concat(await MadeAgainAsync(git, tree, change.After, before, ct)).Distinct(StringComparer.Ordinal)];
        var without = unsettled.Length == 0 ? fields[0] : await SettledAsync(git, fields[0], unsettled, touched, tree, change.After, before, ct);

        return await CommitOfAsync(git, without, ct);
    }

    /// <summary>
    /// The files this change removed whose name somebody used again since. Git merges the removed text into the new file without a word, and the new file would
    /// look like an edit of the feature's.
    /// </summary>
    private static async Task<IEnumerable<string>> MadeAgainAsync(FeatureGit git, string now, string after, string before, CancellationToken ct)
    {
        var removed = await NamesAsync(git, "D", before, after, ct);

        return removed.Length == 0 ? [] : removed.Intersect(await NamesAsync(git, "A", after, now, ct), StringComparer.Ordinal);
    }

    private static async Task<string[]> NamesAsync(FeatureGit git, string kind, string from, string to, CancellationToken ct) =>
        (await git.RunAsync(["diff-tree", "-r", "-z", "--no-renames", "--name-only", $"--diff-filter={kind}", from, to], ct)).Out.Split('\0', StringSplitOptions.RemoveEmptyEntries);

    private static async Task<(int Exit, string Out)> MergedAsync(FeatureGit git, string[] sides, string empty, CancellationToken ct)
    {
        try
        {
            return await git.RunAsync(
                ["-c", $"attr.tree={empty}", "merge-tree", "--write-tree", "-X", "theirs", "-z", "--name-only", "--no-messages", .. sides], ct, expected: [0, 1]);
        }
        catch (ContextException e) when (e.Message.Contains("usage: git merge-tree", StringComparison.Ordinal))
        {
            throw new ContextException("merge-tree", "this git is too old to take one feature out of HEAD — git 2.43 or later is needed (`git --version` says which one this is)");
        }
    }

    /// <summary>
    /// The files git could not merge, or merged into somebody else's, put to what they were without the change, in an index of their own.
    /// </summary>
    /// <remarks>
    /// Git also pairs a file the feature added, and somebody removed, with a like file somebody else added later, and calls it a rename. The history says
    /// it is none, so a name the feature never had stays as it is today.
    /// </remarks>
    private static async Task<string> SettledAsync(
        FeatureGit git, string merged, IReadOnlyList<string> paths, HashSet<string> touched, string now, string after, string before, CancellationToken ct)
    {
        var index = git.Scratch("index");
        File.Delete(index);
        await git.RunAsync(["read-tree", merged], ct, index: index);

        var entries = new List<string>();
        var (atNow, atAfter, atBefore) = (await EntriesAsync(git, now, paths, ct), await EntriesAsync(git, after, paths, ct), await EntriesAsync(git, before, paths, ct));
        foreach (var path in paths)
        {
            var (today, left, was) = (atNow.GetValueOrDefault(path), atAfter.GetValueOrDefault(path), atBefore.GetValueOrDefault(path));
            var settled = left is null && was is null && !touched.Contains(path) ? today : Without(today, left, was);
            entries.Add(settled is null ? $"0 {new string('0', after.Length)}\t{path}\0" : $"{settled.Mode} {settled.Oid}\t{path}\0");
        }

        entries.AddRange((await SecondCopiesAsync(git, merged, now, paths, ct)).Select(copy => $"0 {new string('0', after.Length)}\t{copy}\0"));

        // The removals first: a folder's file has to be gone before a file may take the folder's name.
        await git.RunAsync(["update-index", "--replace", "-z", "--index-info"], ct, stdin: string.Concat(entries.OrderBy(e => e[0] != '0')), index: index);

        return (await git.RunAsync(["write-tree"], ct, index: index)).Out.Trim();
    }

    /// <summary>
    /// The copies git wrote beside a folder of the same name: a tree cannot hold a file and a folder under one name, so the file is put at
    /// <c>name~side</c> — a path that no commit ever had.
    /// </summary>
    private static async Task<IReadOnlyList<string>> SecondCopiesAsync(FeatureGit git, string merged, string now, IReadOnlyList<string> paths, CancellationToken ct)
    {
        string[] folders = [.. paths.Select(path => path[..(path.LastIndexOf('/') + 1)]).Distinct().Select(folder => folder.Length == 0 ? "." : Literal(folder))];
        var (asked, today) = (paths.ToHashSet(StringComparer.Ordinal), await ListedAsync(git, now, folders, ct));

        return [.. (await ListedAsync(git, merged, folders, ct)).Keys.Where(name => name.LastIndexOf('~') is > 0 and var at && asked.Contains(name[..at]) && !today.ContainsKey(name))];
    }

    /// <summary>What a file was without the change: gone when it is gone today, today's when the change removed it and another stands there, else the one before.</summary>
    private static Entry? Without(Entry? now, Entry? after, Entry? before) =>
        now is null ? null
        : after is null && before is not null ? now
        : before;

    /// <summary>The files among these paths that stand in a tree. A folder under one of the names is no file, and is left out.</summary>
    private static async Task<Dictionary<string, Entry>> EntriesAsync(FeatureGit git, string tree, IReadOnlyList<string> paths, CancellationToken ct) =>
        (await ListedAsync(git, tree, [.. paths.Select(Literal)], ct)).Where(found => found.Value.Mode != FolderMode).ToDictionary(StringComparer.Ordinal);

    /// <summary>Windows holds a command line to 32 767 characters. A path is far below the 1 000 that this leaves for the last one.</summary>
    private const int MostArgumentChars = 24_000;

    private const string FolderMode = "040000";

    /// <summary>A path as git is to read it: a name that starts with a colon is a name too.</summary>
    private static string Literal(string path) => $":(top,literal){path}";

    /// <summary>What a tree holds under these names, in as few git calls as the length of a command line allows.</summary>
    private static async Task<Dictionary<string, Entry>> ListedAsync(FeatureGit git, string tree, IReadOnlyList<string> names, CancellationToken ct)
    {
        var found = new Dictionary<string, Entry>(StringComparer.Ordinal);
        for (var at = 0; at < names.Count;)
        {
            var some = names.Skip(at).Take(Fits(names, at)).ToArray();
            at += some.Length;
            foreach (var line in (await git.RunAsync(["ls-tree", "-z", tree, "--", .. some], ct)).Out.Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                var (head, path) = (line[..line.IndexOf('\t')].Split(' '), line[(line.IndexOf('\t') + 1)..]);
                found[path] = new Entry(head[0], head[2]);
            }
        }

        return found;
    }

    /// <summary>How many names from here go into one command line; always one at least.</summary>
    private static int Fits(IReadOnlyList<string> names, int at)
    {
        var chars = 0;

        return Math.Max(1, names.Skip(at).TakeWhile(name => (chars += name.Length + 3) <= MostArgumentChars).Count());
    }

    private static async Task<IReadOnlyList<LandedCommit>> HistoryAsync(FeatureGit git, FeatureCommits commits, CancellationToken ct)
    {
        string[] range = commits.Before.Length > 0 ? [$"{commits.Before}..{commits.Head}"] : [commits.Head];

        return FeatureFiles.Parse((await git.RunAsync(
            ["log", "--first-parent", "--diff-merges=first-parent", "--root", "--reverse", "--name-status", "-z", "-M", "--format=%x01%H", .. range, "--"], ct)).Out);
    }
}
