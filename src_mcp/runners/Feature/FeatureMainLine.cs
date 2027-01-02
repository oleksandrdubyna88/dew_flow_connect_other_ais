using CoaiMcp.Core.Feature;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;

namespace CoaiMcp.Runners.Feature;

/// <summary>What one pull request did to the main line: the commit before it, its last one, and every commit in between.</summary>
/// <param name="Before">The commit the pull request landed on; empty when its commit is the first of the repository.</param>
/// <param name="After">The commit it left at the top of the main line.</param>
/// <param name="Commits">Its commits on the main line, newest first — one for a squash or a merge.</param>
public sealed record FeatureChange(string Before, string After, IReadOnlyList<string> Commits)
{
    /// <summary>The branch it was written on, when the caller named one.</summary>
    public string Branch { get; init; } = string.Empty;
}

/// <summary>The commits of ONE feature on the main line of HEAD, newest first (issue #1295).</summary>
public sealed record FeatureCommits(string Head, IReadOnlyList<FeatureChange> NewestFirst)
{
    /// <summary>No feature by its commits: the review of a plan file, which compares one range.</summary>
    public static readonly FeatureCommits None = new(string.Empty, []);

    /// <summary>Whether this names a feature by its commits.</summary>
    public bool Any => NewestFirst.Count > 0;

    /// <summary>Every commit of the feature, full ids.</summary>
    public IReadOnlyList<string> All { get; } = [.. NewestFirst.SelectMany(change => change.Commits)];

    /// <summary>Each named branch and the commit it landed with.</summary>
    public IReadOnlyList<(string Branch, string Commit)> Landed => [.. NewestFirst.Where(change => change.Branch.Length > 0).Select(change => (change.Branch, change.After))];

    /// <summary>The commit before the first pull request — what a round records as its base. Empty for the first commit of a repository.</summary>
    public string Before => Any ? NewestFirst[^1].Before : string.Empty;
}

/// <summary>
/// Finds the pull requests a caller named on the main line: the first-parent history of the HEAD that is reviewed.
/// </summary>
/// <remarks>
/// <para><b>One git call, and the order is the history's.</b> The caller's order proves nothing, and two pull requests that touch one line have to be
/// taken back in the order they came. An abbreviated id is looked up in the same list, so nothing a caller wrote reaches git as an argument.</para>
/// <para><b>Why only the main line.</b> What a pull request brought is the difference between a commit of the main line and the one before it. For a commit
/// that stands somewhere else — on a branch that merged main into itself, for example — that difference is other people's work.</para>
/// </remarks>
public static class FeatureMainLine
{
    /// <summary>How far back the main line is read.</summary>
    public const int MostCommits = 20_000;

    /// <summary>The most commits one feature may have on the main line: what a session keeps to know the feature again.</summary>
    public const int MostOfAFeature = 200;

    private sealed record Line(string Commit, IReadOnlyList<string> Parents);

    public static async Task<FeatureInput<FeatureCommits>> FindAsync(IProcessLauncher launcher, string repoPath, string head, IReadOnlyList<FeatureEpic> pulls, CancellationToken ct)
    {
        var listed = await launcher.RunAsync(
            new ProcessRequest("git", CoderGit.Argv(["--no-replace-objects", "rev-list", "--first-parent", "--parents", $"--max-count={MostCommits}", head]), repoPath)
            {
                Timeout = FeatureOutlineBuilder.GitDeadline,
                MaxOutputChars = 8 * 1024 * 1024,
                Environment = CoderGit.Environment,
            }, ct);
        if (Trouble(listed) is { Length: > 0 } trouble)
        {
            throw new ContextException("rev-list --first-parent", trouble);
        }

        var line = listed.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' ')).Select(ids => new Line(ids[0], ids[1..])).ToList();

        return Checked(head, pulls.Select(pull => Find(line, pull)).ToList()) switch
        {
            FeatureInput<FeatureCommits>.Accepted { Value.Before: "" } when await IsShallowAsync(launcher, repoPath, ct) =>
                Refused("the history of this checkout is cut off right before the feature (a shallow clone), so nothing says what it changed — run `git fetch --unshallow` and call again"),
            var answer => answer,
        };
    }

    private static string Trouble(ProcessResult listed) =>
        listed.TimedOut ? "git did not finish in time"
        : listed.Truncated ? "git answered more than can be read here"
        : listed.ExitCode != 0 ? $"git answered {listed.ExitCode}: {listed.StdErr.Trim()}"
        : string.Empty;

    /// <summary>In a shallow clone the oldest commit that is there looks like the first of the repository.</summary>
    private static async Task<bool> IsShallowAsync(IProcessLauncher launcher, string repoPath, CancellationToken ct) =>
        (await launcher.RunAsync(new ProcessRequest("git", ["rev-parse", "--is-shallow-repository"], repoPath) { Timeout = FeatureOutlineBuilder.GitDeadline }, ct)).StdOut.Trim() == "true";

    private static FeatureInput<FeatureCommits> Checked(string head, IReadOnlyList<FeatureInput<Placed>> found)
    {
        if (found.OfType<FeatureInput<Placed>.Refused>().FirstOrDefault() is { } refused)
        {
            return new FeatureInput<FeatureCommits>.Refused(refused.Sentence);
        }

        var placed = found.OfType<FeatureInput<Placed>.Accepted>().Select(f => f.Value).OrderBy(p => p.At).ToList();
        var twice = placed.Zip(placed.Skip(1)).FirstOrDefault(pair => pair.First.At + pair.First.Change.Commits.Count > pair.Second.At);
        var commits = new FeatureCommits(head, [.. placed.Select(p => p.Change)]);

        return twice != default ? Refused($"pull requests {twice.First.Pr} and {twice.Second.Pr} name the same commit {twice.Second.Change.After} — each pull request has commits of its own")
            : commits.All.Count > MostOfAFeature ? Refused($"the feature has {commits.All.Count} commits on the main line, over the {MostOfAFeature} one review can hold")
            : new FeatureInput<FeatureCommits>.Accepted(commits);
    }

    /// <summary>A pull request's change and where it starts on the main line, 0 being HEAD.</summary>
    private sealed record Placed(int At, string Pr, FeatureChange Change);

    private static FeatureInput<Placed> Find(List<Line> line, FeatureEpic pull)
    {
        var ends = pull.Commit.Split("..");
        var at = ends.Select(end => Position(line, end)).ToList();
        var lost = at.FindIndex(position => position < 0);

        return lost >= 0 ? NotThere(pull.Pr, ends[lost], at[lost], line.Count)
            : at.Count == 1 ? One(line, pull, at[0])
            : Range(line, pull, at[0], at[1]);
    }

    private static FeatureInput<Placed> One(List<Line> line, FeatureEpic pull, int at) =>
        new FeatureInput<Placed>.Accepted(new Placed(at, pull.Pr, new FeatureChange(Parent(line[at]), line[at].Commit, [line[at].Commit]) { Branch = pull.Branch }));

    private static FeatureInput<Placed> Range(List<Line> line, FeatureEpic pull, int before, int after)
    {
        if (before <= after)
        {
            return RefusedPull($"{pull.Commit} of pull request {pull.Pr} holds no commit — write the commit before its first one, two dots, and its last one");
        }

        var covered = line[after..before];

        return covered.FirstOrDefault(c => c.Parents.Count > 1) is { } merge
            ? RefusedPull($"{pull.Commit} of pull request {pull.Pr} holds the merge commit {merge.Commit}, which brings other work in — a..b is for a pull request merged by rebase; for a merge, give the merge commit alone")
            : new FeatureInput<Placed>.Accepted(new Placed(after, pull.Pr, new FeatureChange(line[before].Commit, line[after].Commit, [.. covered.Select(c => c.Commit)]) { Branch = pull.Branch }));
    }

    /// <summary>What <see cref="Position"/> answers for a short id that more than one commit has.</summary>
    private const int Ambiguous = -2;

    /// <summary>The place of a full or abbreviated id; -1 when no commit of the main line has it, <see cref="Ambiguous"/> when more than one has.</summary>
    private static int Position(List<Line> line, string id)
    {
        var first = line.FindIndex(l => l.Commit.StartsWith(id, StringComparison.Ordinal));

        return first >= 0 && line.FindIndex(first + 1, l => l.Commit.StartsWith(id, StringComparison.Ordinal)) >= 0 ? Ambiguous : first;
    }

    private static string Parent(Line commit) => commit.Parents.Count > 0 ? commit.Parents[0] : string.Empty;

    private static FeatureInput<Placed> NotThere(string pr, string id, int why, int read) =>
        RefusedPull(why == Ambiguous
            ? $"commit {id} of pull request {pr} is short for more than one commit of the main line — give its full id"
            : $"commit {id} of pull request {pr} is not a commit of the main line (the first-parent history) of this checkout's HEAD — merge the pull request first, "
              + "give the squash or merge commit it made there, and run the review from a checkout that has it"
              + (read == MostCommits ? $". Only the newest {MostCommits} commits were looked through" : string.Empty));

    private static FeatureInput<Placed> RefusedPull(string sentence) => new FeatureInput<Placed>.Refused(sentence);

    private static FeatureInput<FeatureCommits> Refused(string sentence) => new FeatureInput<FeatureCommits>.Refused(sentence);
}
