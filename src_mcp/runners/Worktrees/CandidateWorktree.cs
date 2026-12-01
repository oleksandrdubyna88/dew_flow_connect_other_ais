using System.Text.RegularExpressions;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>Why a candidate worktree was not made or not removed. Each value has one sentence in <see cref="CandidateWorktreeOutcome.Refused"/>.</summary>
public enum CandidateWorktreeRefusal
{
    /// <summary>The run id or the number is not of the strict shape; refused before any process starts.</summary>
    BadName,

    /// <summary>The commit is not a full commit id; refused before any process starts.</summary>
    BadCommit,

    /// <summary>The repository path is not a git repository with a commit.</summary>
    NotARepository,

    /// <summary>The coder root lies inside the main checkout, so a unit could write into it.</summary>
    RootInsideCheckout,

    /// <summary>The coder root cannot be used, or another start holds the one creation lock too long.</summary>
    RootUnusable,

    /// <summary>The commit is not in this repository.</summary>
    UnknownCommit,

    /// <summary>The folder of this name is already there.</summary>
    AlreadyExists,

    /// <summary>The repository already holds the most live worktrees (coder and candidate together); none is removed to make room.</summary>
    Full,

    /// <summary>The folder is not a candidate worktree of this repository, so coai does not remove it.</summary>
    NotOurs,

    /// <summary>Git did not run, ran out of time, or said no.</summary>
    GitFailed,
}

/// <summary>What <see cref="CandidateWorktree"/> answers: a closed set, so a refusal is a value and never an exception.</summary>
public abstract record CandidateWorktreeOutcome
{
    /// <summary>The worktree is made, detached at exactly the commit.</summary>
    public sealed record Started(string Path, string Commit) : CandidateWorktreeOutcome
    {
        /// <summary>The hold that says "this run is alive" (E5-S15), when <c>StartAsync</c> was asked for one: the caller disposes it after the removal. Null for a worktree made with no hold.</summary>
        public LiveHold? Live { get; init; }
    }

    /// <summary>The worktree is gone (or was never there).</summary>
    public sealed record Removed(string Path) : CandidateWorktreeOutcome;

    /// <summary>Nothing was changed, and the sentence says why.</summary>
    public sealed record Refused(CandidateWorktreeRefusal Reason, string Sentence) : CandidateWorktreeOutcome;

    private CandidateWorktreeOutcome() { }
}

/// <summary>
/// A file held open and exclusively beside a candidate worktree for as long as its round is alive (E5-S15 of the security verify): the kernel lets it go when the process dies, so a sweep that finds the file held knows the run is alive — in this process or another — and leaves its tree alone; a sweep that can take it knows the run is dead.
/// </summary>
public sealed class LiveHold(FileStream stream, string path) : IDisposable
{
    /// <summary>Lets the hold go and takes the file away.</summary>
    public void Dispose()
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A file that stays is only an empty file; the next sweep takes it and removes it.
        }

        stream.Dispose();
    }
}

/// <summary>
/// The worktree a candidate is checked in (epoch 3 E5 s3 t3; SPEC section E and J; security): <c>git worktree add --detach &lt;root&gt;/coai-cand-&lt;run id&gt;-&lt;n&gt; &lt;candidate commit&gt;</c> by the hardened git, removed by coai when its round is over — after green, after red and after an exception — and found and
/// removed by <see cref="SweepAsync"/> when a run was killed before it could.
/// </summary>
/// <remarks>
/// <para><b>The same root and the same cap as a coder's.</b> The folder is under the coder root (<see cref="CoderWorktree.DefaultIn"/>), outside the main checkout (a root inside it is refused), and counts in the <see cref="CoderWorktree.Cap"/> live worktrees of a repository with the coder ones: count and creation are one step under the coder root's one lock file, so a coder start and a candidate start cannot both read nineteen.
/// A full repository refuses and never evicts.</para>
/// <para><b>Names.</b> The run id (<see cref="IsRunId"/>) and the number are the only free parts of the folder, each of one strict shape, checked before any process starts. No branch is made: the tree is detached at the commit.</para>
/// <para><b>The hardened git.</b> Every command goes through <see cref="CoderGit.Argv"/> (hooks off, fsmonitor off, <c>--no-replace-objects</c>, the names that move git taken out of the environment), so a hook of the repository does not run on the checkout. <b>No attribute is read in a candidate's tree (E5-M6 of the security verify)</b>: a candidate is checked out at the CANDIDATE, so its <c>.gitattributes</c> is what the coder's head wrote — unlike a coder's worktree, which is checked out at the base, whose file is the person's — and it must not choose which filter program of the
/// person's configuration (smudge at the checkout, clean at the status) runs on the host. Every command carries <see cref="CandidateTreeGit.Environment"/> and <see cref="CandidateTreeGit.Flags"/>: the attribute source is the empty tree, the system file is off and the global file is <c>/dev/null</c> (measured for <c>worktree add</c>, <c>clean</c> and <c>status</c>).
/// A repository that needs filtered content in its tests has a red candidate, which is seen.</para>
/// <para><b>Only coai's own.</b> A removal is of a folder that git lists as a worktree of this repository, with the strict name; a folder that is there and is not listed is not ours to delete.</para>
/// </remarks>
public sealed partial class CandidateWorktree(IProcessLauncher launcher, string root)
{
    /// <summary>The first part of every candidate folder; the run id, <c>-</c> and the number follow.</summary>
    public const string FolderPrefix = "coai-cand-";

    private const string LockName = ".coder-start.lock";

    private const int MostPerRun = 99999;

    private static readonly TimeSpan ForTheLock = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan Asking = TimeSpan.FromSeconds(60);

    private readonly ReviewTreeRoot _at = new(launcher, root);

    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,23}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RunIdShape { get; }

    [GeneratedRegex(@"^coai-cand-[a-z0-9][a-z0-9-]{0,23}-[0-9]{1,5}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FolderShape { get; }

    /// <summary>True only for the shape of a run id: 1 to 24 characters of <c>a-z</c>, <c>0-9</c> and <c>-</c>, starting with a letter or a digit (a role job id is 24).</summary>
    public static bool IsRunId(string? id) => id is not null && RunIdShape.IsMatch(id);

    /// <summary>True only for the strict folder name of a candidate worktree.</summary>
    public static bool IsFolderName(string? name) => name is not null && FolderShape.IsMatch(name);

    /// <summary>The folder name of the <paramref name="number"/>-th candidate of a run: the prefix, the run id, <c>-</c> and the number.</summary>
    public static string FolderOf(string runId, int number) => $"{FolderPrefix}{runId}-{number.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Makes the worktree, detached at <paramref name="commit"/>, or refuses with a sentence and changes nothing.</summary>
    public async Task<CandidateWorktreeOutcome> StartAsync(string repoPath, string runId, int number, string commit, CancellationToken ct = default, bool holdLive = false)
    {
        if (!IsRunId(runId) || number is < 1 or > MostPerRun)
        {
            return Refuse(CandidateWorktreeRefusal.BadName, "The run id must be 1 to 24 characters of a-z, 0-9 and '-', starting with a letter or a digit, and the number from 1 to 99999.");
        }

        if (!CandidateGit.IsFullId(commit))
        {
            return Refuse(CandidateWorktreeRefusal.BadCommit, "The commit must be a full 40-character commit id; a branch name or a short id is not accepted.");
        }

        var place = await RepositoryAsync(repoPath, ct);

        return place is not null ? place : await UnderTheLockAsync(repoPath, runId, number, commit, holdLive, ct);
    }

    /// <summary>Removes the worktree of that run and number with whatever the checks left in it. Nothing there is also success; a folder that git does not list as a worktree of this repository is refused.</summary>
    public async Task<CandidateWorktreeOutcome> RemoveAsync(string repoPath, string runId, int number, CancellationToken ct = default)
    {
        if (!IsRunId(runId) || number is < 1 or > MostPerRun)
        {
            return Refuse(CandidateWorktreeRefusal.BadName, "The run id must be 1 to 24 characters of a-z, 0-9 and '-', starting with a letter or a digit, and the number from 1 to 99999.");
        }

        var listing = await ListAsync(repoPath, ct);
        if (listing.Refusal is not null)
        {
            return listing.Refusal;
        }

        var path = _at.TreeAt(FolderOf(runId, number));
        var listed = listing.Worktrees.Any(tree => WorktreePaths.Same(tree.Path, path));

        return listed || !IsThere(path)
            ? await EraseAsync(repoPath, path, registered: listed, ct)
            : Refuse(CandidateWorktreeRefusal.NotOurs, $"The folder {path} is not a worktree of this repository, so it was not removed.");
    }

    /// <summary>The paths of the candidate worktrees that git lists for this repository, under this root or an earlier one — what a killed run left (C9); the tree of a run that is alive (its live mark is held) is not. A coder's worktree is never in it.</summary>
    public async Task<IReadOnlyList<string>> StrandedAsync(string repoPath, CancellationToken ct = default)
    {
        var listing = await ListAsync(repoPath, ct);

        return listing.Refusal is not null ? [] : [.. listing.Worktrees.Where(IsOurs).Where(tree => !HeldFile.IsHeld(LiveFileOf(tree.Path))).Select(tree => tree.Path)];
    }

    /// <summary>The sweep of E2 for candidates: every stranded candidate worktree is removed (and git's registration of a folder that is already gone is pruned). Answers how many were removed.</summary>
    public async Task<int> SweepAsync(string repoPath, CancellationToken ct = default)
    {
        var listing = await ListAsync(repoPath, ct);
        if (listing.Refusal is not null)
        {
            return 0;
        }

        var removed = 0;
        foreach (var tree in listing.Worktrees.Where(IsOurs))
        {
            // A tree whose live mark is held belongs to a run that is alive (here or in another process): it is not ours to remove (E5-S15).
            using var live = TakeLive(LiveFileOf(tree.Path));
            if (live is null)
            {
                continue;
            }

            if (await EraseAsync(repoPath, tree.Path, registered: true, ct) is CandidateWorktreeOutcome.Removed)
            {
                removed++;
            }
        }

        return removed;
    }

    /// <summary>The file a live round holds beside its worktree: the folder's name with a leading dot and <c>.live</c>.</summary>
    private static string LiveFileOf(string treePath) => Path.Combine(Path.GetDirectoryName(treePath) ?? string.Empty, "." + Path.GetFileName(treePath) + ".live");

    /// <summary>The live mark taken, or null when somebody holds it (a run that is alive) or it cannot be opened.</summary>
    private static LiveHold? TakeLive(string file) => HeldFile.Take(file) is Hold.Taken taken ? new LiveHold(taken.Stream, file) : null;

    private static bool IsOurs(ListedWorktree tree) => IsFolderName(Path.GetFileName(tree.Path));

    /// <summary>One of the worktrees that count in the cap: a coder's or a candidate's, by its folder name, whose folder is still there.</summary>
    private static bool IsLive(ListedWorktree tree) =>
        !tree.Prunable && Path.GetFileName(tree.Path) is var name && (name.StartsWith(CoderWorktree.FolderPrefix, StringComparison.Ordinal) || name.StartsWith(FolderPrefix, StringComparison.Ordinal));

    private async Task<CandidateWorktreeOutcome.Refused?> RepositoryAsync(string repoPath, CancellationToken ct)
    {
        if (!Directory.Exists(repoPath))
        {
            return Refuse(CandidateWorktreeRefusal.NotARepository, $"{repoPath} is not a git repository with a commit.");
        }

        var asked = await GitAsync(repoPath, ["rev-parse", "--show-toplevel"], ct);
        if (!asked.Ran)
        {
            return Refuse(CandidateWorktreeRefusal.GitFailed, "git did not answer in time while the repository was looked at.");
        }

        if (!asked.Ok || asked.Lines.Count == 0)
        {
            return Refuse(CandidateWorktreeRefusal.NotARepository, $"{repoPath} is not a git repository with a commit.");
        }

        var rootReal = RealPath.Resolve(root);
        var checkoutReal = RealPath.Resolve(asked.Lines[0]);
        if (!Path.IsPathFullyQualified(root) || !rootReal.Ok || !checkoutReal.Ok)
        {
            return Refuse(CandidateWorktreeRefusal.RootUnusable, $"The coder root '{root}' is not an absolute path that can be resolved.");
        }

        return Within(checkoutReal.Path, rootReal.Path)
            ? Refuse(CandidateWorktreeRefusal.RootInsideCheckout, $"The coder root {root} is inside the main checkout {asked.Lines[0]}; set {CoderWorktree.RootVariable} to a folder outside it.")
            : null;
    }

    private static bool Within(string parent, string child)
    {
        var relative = Path.GetRelativePath(parent, child);

        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }

    private async Task<CandidateWorktreeOutcome> UnderTheLockAsync(string repoPath, string runId, int number, string commit, bool holdLive, CancellationToken ct)
    {
        var hold = await Task.Run(TakeTheLock, ct);
        if (hold is not Hold.Taken taken)
        {
            return Refuse(CandidateWorktreeRefusal.RootUnusable, hold is Hold.Unusable unusable
                ? $"The coder root {root} cannot be used: {unusable.Cause.Message}"
                : $"Another worktree is being made in {root} and did not finish within {ForTheLock.TotalSeconds:0} seconds; try again.");
        }

        using (taken.Stream)
        {
            return await GuardedAddAsync(repoPath, runId, number, commit, holdLive, ct);
        }
    }

    private Hold TakeTheLock()
    {
        try
        {
            Directory.CreateDirectory(root);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Hold.Unusable(e);
        }

        return HeldFile.TakeWithin(Path.Combine(root, LockName), ForTheLock);
    }

    private async Task<CandidateWorktreeOutcome> GuardedAddAsync(string repoPath, string runId, int number, string commit, bool holdLive, CancellationToken ct)
    {
        var has = await GitAsync(repoPath, ["cat-file", "-e", $"{commit}^{{commit}}"], ct);
        if (!has.Ran)
        {
            return Refuse(CandidateWorktreeRefusal.GitFailed, "git did not answer in time while the commit was looked for.");
        }

        if (!has.Ok)
        {
            return Refuse(CandidateWorktreeRefusal.UnknownCommit, $"The commit {commit} does not exist in this repository, so no candidate worktree was made.");
        }

        var path = _at.TreeAt(FolderOf(runId, number));
        if (IsThere(path))
        {
            return Refuse(CandidateWorktreeRefusal.AlreadyExists, $"The folder {path} is already there; it was not touched.");
        }

        var listing = await ListAsync(repoPath, ct);
        if (listing.Refusal is not null)
        {
            return listing.Refusal;
        }

        var live = listing.Worktrees.Count(IsLive);
        if (live >= CoderWorktree.Cap)
        {
            return Refuse(CandidateWorktreeRefusal.Full, $"This repository already has {live} live worktrees, the most allowed ({CoderWorktree.Cap}); remove one before starting another. None was removed to make room.");
        }

        // The hold is taken BEFORE the tree exists, so a sweep never finds a live run's tree with nobody holding it.
        var hold = holdLive ? TakeLive(LiveFileOf(path)) : null;
        if (holdLive && hold is null)
        {
            return Refuse(CandidateWorktreeRefusal.RootUnusable, $"The live mark of the worktree {path} could not be taken in {root}, so no worktree was made.");
        }

        var added = await GitAsync(repoPath, ["worktree", "add", "--detach", path, commit], ct, ReviewTreeRoot.Checking);
        if (added.Ran && added.Ok)
        {
            return new CandidateWorktreeOutcome.Started(_at.Real(path) is { Ok: true } real ? real.Path : path, commit) { Live = hold };
        }

        // The folder was proved free under the lock a moment ago, so whatever is there now is what this call made.
        await EraseAsync(repoPath, path, registered: true, CancellationToken.None);
        hold?.Dispose();

        return Refuse(CandidateWorktreeRefusal.GitFailed, added.Ran ? $"git worktree add: {WorktreeFailure.Sentence(added.Err, path)}" : "git worktree add did not finish in time; what it had made was removed.");
    }

    private async Task<CandidateWorktreeOutcome> EraseAsync(string repoPath, string path, bool registered, CancellationToken ct)
    {
        await GitAsync(repoPath, ["worktree", "remove", "--force", path], ct, ReviewTreeRoot.Erasing);
        var gone = !IsThere(path) || await _at.EnsureGoneAsync(path, ct);
        if (gone && registered)
        {
            await GitAsync(repoPath, ["worktree", "prune"], ct);
        }

        return gone
            ? new CandidateWorktreeOutcome.Removed(path)
            : Refuse(CandidateWorktreeRefusal.GitFailed, $"The folder {path} could not be removed; it is still there.");
    }

    /// <summary>The listing without its first entry: git lists the main working tree first, and its folder is the person's, whatever it is called.</summary>
    private async Task<Listing> ListAsync(string repoPath, CancellationToken ct)
    {
        if (!Directory.Exists(repoPath))
        {
            return new Listing(Refuse(CandidateWorktreeRefusal.NotARepository, $"{repoPath} is not a git repository with a commit."), []);
        }

        var asked = await GitAsync(repoPath, ["worktree", "list", "--porcelain", "-z"], ct);

        return !asked.Ran
            ? new Listing(Refuse(CandidateWorktreeRefusal.GitFailed, "git worktree list did not finish in time."), [])
            : !asked.Ok
                ? new Listing(Refuse(CandidateWorktreeRefusal.GitFailed, "git worktree list failed."), [])
                : new Listing(null, [.. CoderWorktreeList.Parse(asked.Out).Skip(1)]);
    }

    /// <summary>Whether ANYTHING is at the path — a folder, a file or a link, even a dangling one — looked at without following it. A path that cannot be looked at counts as taken.</summary>
    private static bool IsThere(string path)
    {
        try
        {
            return RealPath.Lstat(path).Kind != EntryKind.Missing;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private async Task<GitRun> GitAsync(string repoPath, string[] args, CancellationToken ct, TimeSpan? budget = null)
    {
        var result = await launcher.RunAsync(new ProcessRequest("git", [.. CandidateTreeGit.Flags, .. CoderGit.Argv(["--no-replace-objects", .. args])], repoPath) { Timeout = budget ?? Asking, Environment = CandidateTreeGit.Environment }, ct);

        return result.TimedOut || result.Cancelled
            ? new GitRun(false, false, string.Empty, string.Empty)
            : new GitRun(true, result.ExitCode == 0, result.StdOut, result.StdErr);
    }

    private readonly record struct GitRun(bool Ran, bool Ok, string Out, string Err)
    {
        public IReadOnlyList<string> Lines => Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static CandidateWorktreeOutcome.Refused Refuse(CandidateWorktreeRefusal reason, string sentence) => new(reason, sentence);

    private sealed record Listing(CandidateWorktreeOutcome.Refused? Refusal, IReadOnlyList<ListedWorktree> Worktrees);
}
