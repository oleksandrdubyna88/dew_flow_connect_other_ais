using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>Which of the two ways the merge was built (epoch 3 E5 s3 t1, scenario C6): the task's result says it.</summary>
public enum CandidateMergeMode
{
    /// <summary>Git was told to read no attributes at all (<c>--attr-source</c> of the empty tree, git 2.41, and no global attributes file), so no merge driver, filter or attribute of any file takes part. The wire word is <c>attr-source-empty</c>.</summary>
    AttributeSourceEmpty,

    /// <summary>Git could not be told so (it is older than 2.41, or a file of the repository's own, <c>info/attributes</c>, names attributes; <c>check-attr --source</c> is of git 2.40, so on an older git every merge with a changed path is refused, never merged unasked): a head that names a <c>merge</c> attribute on a changed path is refused, and the merge ran only where none applies. The wire word is <c>merge-attributes-refused</c>.</summary>
    NamedAttributesRefused,
}

/// <summary>The three trailers of a candidate commit: the task, the coder job and the run, each of one strict shape (<see cref="CandidateGit.IsTrailerValue"/>).</summary>
public sealed record CandidateTrailers(string Task, string Job, string Work);

/// <summary>Why a candidate was not made. Each value has one sentence in <see cref="CandidateOutcome.Refused"/>.</summary>
public enum CandidateRefusal
{
    /// <summary>A commit id or a trailer is not of its strict shape; refused before any process starts.</summary>
    BadInput,

    /// <summary>A commit is not in the repository.</summary>
    UnknownCommit,

    /// <summary>A merge attribute could apply to a changed path and git could not be told to read no attributes: nothing was merged.</summary>
    MergeRefused,

    /// <summary>Git did not run, ran out of time, or said no.</summary>
    GitFailed,
}

/// <summary>What <see cref="CandidateGit.CandidateAsync"/> answers: a closed set, so a refusal is a value and never an exception.</summary>
public abstract record CandidateOutcome
{
    /// <summary>The merge commit is in the object store, with no ref pointing at it.</summary>
    public sealed record Made(string Commit, string Tree, CandidateMergeMode Mode) : CandidateOutcome;

    /// <summary>The two sides conflict: no commit was made, and these are the paths.</summary>
    public sealed record Conflict(IReadOnlyList<string> Paths) : CandidateOutcome
    {
        /// <summary>How many paths conflict in all; <see cref="Paths"/> holds at most <see cref="CandidateGit.MostConflictPaths"/> of them, spelled.</summary>
        public int Total { get; init; }
    }

    /// <summary>Nothing was made, and the sentence says why.</summary>
    public sealed record Refused(CandidateRefusal Reason, string Sentence) : CandidateOutcome;

    private CandidateOutcome() { }
}

/// <summary>Why <see cref="CandidateGit.AdvanceAsync"/> wrote nothing. Each value has one sentence in <see cref="AdvanceOutcome.Refused"/>.</summary>
public enum AdvanceRefusal
{
    /// <summary>The name is not a ref of <c>refs/heads/work/</c> or <c>refs/heads/coder/</c> of the strict shape, or it is a symbolic ref.</summary>
    BadRef,

    /// <summary>The new value is not a full commit id.</summary>
    BadCommit,

    /// <summary>No old value, or one that is neither a full commit id nor the zero id.</summary>
    MissingOldValue,

    /// <summary>A force was asked for. There is none.</summary>
    ForceRefused,

    /// <summary>A coder ref moves only forward, and this was not.</summary>
    NotForward,

    /// <summary>The new commit is not in the repository.</summary>
    UnknownCommit,

    /// <summary>Git did not run, ran out of time, or said no for a reason other than the ref having moved.</summary>
    GitFailed,
}

/// <summary>What <see cref="CandidateGit.AdvanceAsync"/> answers.</summary>
public abstract record AdvanceOutcome
{
    /// <summary>The ref was at <paramref name="Old"/> and is at <paramref name="New"/> now.</summary>
    public sealed record Moved(string Ref, string Old, string New) : AdvanceOutcome;

    /// <summary>The ref was not at the old value, so it was not moved; <paramref name="Actual"/> is where it is (the zero id when it is not there).</summary>
    public sealed record Stale(string Ref, string Expected, string Actual) : AdvanceOutcome;

    /// <summary>Nothing was written, and the sentence says why.</summary>
    public sealed record Refused(AdvanceRefusal Reason, string Sentence) : AdvanceOutcome;

    private AdvanceOutcome() { }
}

/// <summary>What <see cref="CandidateGit.MergedTasksAsync"/> answers.</summary>
public abstract record MergedTasksOutcome
{
    /// <summary>The tasks that coai's merge commits on the first-parent line of the branch name, oldest first.</summary>
    public sealed record Found(IReadOnlyList<string> Tasks) : MergedTasksOutcome;

    /// <summary>The first-parent line is longer than <see cref="CandidateGit.HistoryLimit"/> commits: nothing is read, and the number is said.</summary>
    public sealed record TooMany(int Count) : MergedTasksOutcome;

    /// <summary>The branch could not be read, or is not a branch of the strict shape.</summary>
    public sealed record Unknown(string Sentence) : MergedTasksOutcome;

    private MergedTasksOutcome() { }
}

/// <summary>One value that git was asked for: the value, or the sentence that says why there is none.</summary>
public readonly record struct GitValue(bool Ok, string Value, string Sentence);

/// <summary>The gitlinks (submodule entries, mode 160000) of a commit's tree: their paths, or the sentence that says why they could not be listed.</summary>
public readonly record struct GitlinkList(bool Ok, IReadOnlyList<string> Paths, string Sentence);

/// <summary>
/// The git of the candidate merge (epoch 3 E5 s3 t1; <c>v2/epoch-3/e5-work-scheduler/SPEC.md</c> section E; security): the merge commit of the integration head and a task's head, made in the object store of the MAIN repository, the reads that follow it, and the ONE function that writes a ref.
/// </summary>
/// <remarks>
/// <para><b>The candidate touches no worktree and no index.</b> <c>git merge-tree --write-tree</c> merges two commits into trees in the object store and <c>git commit-tree</c> makes the commit; neither reads the index nor writes a file of the main checkout (the suite proves it with bytes and with the status). No ref points at the commit: a
/// candidate that did not advance is an unreachable object that git's own pruning takes.</para>
/// <para><b>The hardened door.</b> Every command goes out as <see cref="CoderGit.Argv"/> says — <c>-c core.hooksPath=/dev/null -c core.fsmonitor=false</c> first — with <c>--no-replace-objects</c> (one ref under <c>refs/replace/</c> would change what is merged), the names that move git taken out of the environment, lazy fetching off and no
/// prompt. Identity is coai's, by the environment of the one command that needs it. Nothing of the repository's or the person's configuration is used for the commit: no signing, no template.</para>
/// <para><b>No merge driver, no hook, no filter takes part (C6, C7).</b> A merge driver is code that the configuration defines and an attribute names; git reads attributes of the checkout's own <c>.gitattributes</c> files, of <c>info/attributes</c> and of the global file (measured on git 2.53: the files of the head's tree are not read by a merge in the object store, those of the main checkout's working tree are). So: git is told to read
/// attributes from the empty tree (<c>--attr-source</c>, git 2.41) and no global file; what is left is the repository's own <c>info/attributes</c>, which is looked at, and a name there refuses the merge. <c>merge.default</c> is forced to the built-in <c>text</c> and <c>merge.renormalize</c> to false (a configured default driver, or the filters on both sides, would take part with no attribute at all), and a configured driver that is itself named text, binary or union refuses the merge (git finds a configured driver before the built-in one). When git cannot be told (an older git, or the seam of the suite), the merge is built the other way: <c>git check-attr</c> asks, for the paths either side changed, whether the checkout, the integration head or the task's head names
/// a <c>merge</c> attribute, and one that does is <see cref="CandidateRefusal.MergeRefused"/>. The result says which was built (<see cref="CandidateMergeMode"/>). A hook cannot run: <c>commit-tree</c> and <c>merge-tree</c> run none, and <c>update-ref</c> would run <c>reference-transaction</c>, which <c>core.hooksPath=/dev/null</c> prevents.</para>
/// <para><b>One function writes a ref</b> (<see cref="AdvanceAsync"/>, C5, C10): <c>git update-ref --no-deref &lt;ref&gt; &lt;new&gt; &lt;old&gt;</c>, only for <c>refs/heads/work/</c> and <c>refs/heads/coder/</c>, always with the old value (the zero id makes a new ref), never with a force, never a push; a coder ref only forward. A ref that is not at the old value is not moved, and the answer says where it is.</para>
/// </remarks>
public sealed partial class CandidateGit(IProcessLauncher launcher)
{
    /// <summary>The old value of a ref that must not be there yet.</summary>
    public const string ZeroId = "0000000000000000000000000000000000000000";

    /// <summary>The most commits of a branch's first-parent line that <see cref="MergedTasksAsync"/> reads. More is a refusal with the number.</summary>
    public const int HistoryLimit = 2000;

    /// <summary>The most conflicting paths a <see cref="CandidateOutcome.Conflict"/> lists (the count of all is in <see cref="CandidateOutcome.Conflict.Total"/>).</summary>
    public const int MostConflictPaths = 50;

    /// <summary>The prefixes of the refs coai writes.</summary>
    public const string WorkPrefix = "refs/heads/work/";

    /// <summary>The prefix of a coder job's branch.</summary>
    public const string CoderPrefix = "refs/heads/coder/";

    private const string EmptyTree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

    private const string AuthorName = "coai";

    private const string AuthorEmail = "coai@invalid";

    private const string ReflogMessage = "coai: the work scheduler's advance";

    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);

    private static readonly string[] Quiet = ["-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false", "-c", "gc.auto=0", "-c", "core.attributesFile=/dev/null", "-c", "merge.default=text", "-c", "merge.renormalize=false", "-c", "log.showSignature=false"];

    private readonly SemaphoreSlim _probe = new(1, 1);

    private bool? _probed;

    [GeneratedRegex(@"^[0-9a-f]{40}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FullId { get; }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,79}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TrailerShape { get; }

    [GeneratedRegex(@"^refs/heads/(?:work|coder)/(?:[A-Za-z0-9](?:[A-Za-z0-9_-]|\.(?!\.))*)(?:/[A-Za-z0-9](?:[A-Za-z0-9_-]|\.(?!\.))*)*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RefShape { get; }

    /// <summary>
    /// A test seam: true or false decides how the merge is built (<c>null</c>, the default, asks git once whether it knows <c>--attr-source</c>). The product never sets it.
    /// </summary>
    internal bool? AttributeSource { get; init; }

    /// <summary>The process launcher this git runs through (the suite reads its record).</summary>
    internal IProcessLauncher Launcher => launcher;

    /// <summary>True only for a full lower-case commit or tree id; nothing is trimmed or folded.</summary>
    public static bool IsFullId(string? value) => value is not null && FullId.IsMatch(value);

    /// <summary>True only for the shape a trailer value may have: 1 to 80 characters of letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, starting with a letter or a digit — so no line break, colon, space or leading dash can reach the commit message.</summary>
    public static bool IsTrailerValue(string? value) => value is not null && TrailerShape.IsMatch(value);

    /// <summary>True only for a ref coai may write: <c>refs/heads/work/…</c> or <c>refs/heads/coder/…</c>, segments of letters, digits, <c>_</c>, <c>-</c> and single inner dots, none ending in a dot or in <c>.lock</c>, at most 200 characters.</summary>
    public static bool IsWritableRef(string? name) =>
        name is { Length: <= 200 } && RefShape.IsMatch(name) && name.Split('/').All(segment => !segment.EndsWith('.') && !segment.EndsWith(".lock", StringComparison.Ordinal));

    /// <summary>
    /// The candidate: a merge commit with the parents <paramref name="integrationHead"/> (B1) then <paramref name="head"/> (H), in the object store of <paramref name="repoPath"/>, with coai's identity and the trailers. No ref, worktree or index is touched. A conflict gives no commit and the paths.
    /// </summary>
    public async Task<CandidateOutcome> CandidateAsync(string repoPath, string integrationHead, string head, CandidateTrailers trailers, CancellationToken ct = default)
    {
        if (!IsFullId(integrationHead) || !IsFullId(head))
        {
            return Bad(CandidateRefusal.BadInput, "The integration head and the task's head must be full 40-character commit ids; a name or a short id is not accepted.");
        }

        if (!IsTrailerValue(trailers.Task) || !IsTrailerValue(trailers.Job) || !IsTrailerValue(trailers.Work))
        {
            return Bad(CandidateRefusal.BadInput, "A trailer value must be 1 to 80 characters of letters, digits, '.', '_' and '-', starting with a letter or a digit.");
        }

        if (!Directory.Exists(repoPath))
        {
            return Bad(CandidateRefusal.GitFailed, $"{repoPath} is not a folder, so no candidate was made.");
        }

        var known = await BothCommitsAsync(repoPath, integrationHead, head, ct);
        if (known is not null)
        {
            return known;
        }

        var (stop, tree, mode) = await MergeAsync(repoPath, integrationHead, head, ct);

        return stop is not null ? stop : tree is null ? Bad(CandidateRefusal.GitFailed, "git gave no tree for the merge.") : await CommitAsync(repoPath, tree, integrationHead, head, trailers, mode, ct);
    }

    /// <summary>The tree id of <paramref name="commit"/>: one <c>rev-parse</c> in the object store. A name or a short id is refused before a process starts.</summary>
    public async Task<GitValue> TreeOfAsync(string repoPath, string commit, CancellationToken ct = default)
    {
        if (!IsFullId(commit))
        {
            return new GitValue(false, string.Empty, "A commit must be a full 40-character id.");
        }

        var shown = await RunAsync(repoPath, ["rev-parse", "--verify", "--quiet", $"{commit}^{{tree}}"], ct: ct);

        return shown.Answered && shown.Ok && IsFullId(shown.Out.Trim())
            ? new GitValue(true, shown.Out.Trim(), string.Empty)
            : new GitValue(false, string.Empty, shown.Answered ? $"{commit} is not a commit of this repository." : "git did not answer in time.");
    }

    /// <summary>The paths of every gitlink (mode 160000) in the tree of <paramref name="commit"/>: <c>ls-tree -r</c> in the object store, never a worktree. A listing that is cut is a failure, not a short list.</summary>
    public async Task<GitlinkList> GitlinksOfAsync(string repoPath, string commit, CancellationToken ct = default)
    {
        if (!IsFullId(commit))
        {
            return new GitlinkList(false, [], "A commit must be a full 40-character id.");
        }

        var listed = await RunAsync(repoPath, ["ls-tree", "-r", "-z", "--full-tree", commit], ct: ct);
        if (!listed.Answered || !listed.Ok || listed.Truncated)
        {
            return new GitlinkList(false, [], listed.Answered ? "git could not list the tree of the candidate in full." : "git did not answer in time while the tree of the candidate was listed.");
        }

        var paths = new List<string>();
        foreach (var record in listed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf('\t', StringComparison.Ordinal);
            if (tab > 0 && record.StartsWith("160000 ", StringComparison.Ordinal))
            {
                paths.Add(record[(tab + 1)..]);
            }
        }

        return new GitlinkList(true, paths, string.Empty);
    }

    /// <summary>The commit that <paramref name="refName"/> (a ref of the strict shape of <see cref="IsWritableRef"/>) names, or why there is none: it is not there, or git did not answer.</summary>
    public async Task<GitValue> ValueOfAsync(string repoPath, string refName, CancellationToken ct = default)
    {
        if (!IsWritableRef(refName))
        {
            return new GitValue(false, string.Empty, "The ref is not one of refs/heads/work/ or refs/heads/coder/ of the strict shape.");
        }

        var shown = await RunAsync(repoPath, ["rev-parse", "--verify", "--quiet", $"{refName}^{{commit}}"], ct: ct);

        return shown.Answered && shown.Ok && IsFullId(shown.Out.Trim())
            ? new GitValue(true, shown.Out.Trim(), string.Empty)
            : new GitValue(false, string.Empty, shown.Answered ? $"{refName} is not there." : "git did not answer in time.");
    }

    /// <summary>True when <paramref name="value"/> says the ref is not there (and not that git failed): the answer of <see cref="ValueOfAsync"/> for a branch that was never made.</summary>
    public static bool IsAbsent(GitValue value) => !value.Ok && value.Sentence.EndsWith(" is not there.", StringComparison.Ordinal);

    /// <summary>
    /// The common git folder of the repository at <paramref name="repoPath"/>, absolute — the same for every worktree of it (<c>rev-parse --git-common-dir</c>), through the hardened door. The folder where <c>coai/work.lock</c> and the claims of the branches of a run live. Not ok when git did not answer.
    /// </summary>
    public async Task<GitValue> CommonGitDirAsync(string repoPath, CancellationToken ct = default)
    {
        var asked = await RunAsync(repoPath, [.. CoaiMcp.Runners.Context.RepositoryIdentity.CommonDirArgs], ct: ct);
        var line = asked.Out.Trim();

        return asked.Answered && asked.Ok && line.Length > 0 && !line.Contains('\n') && Path.IsPathRooted(line)
            ? new GitValue(true, line, string.Empty)
            : new GitValue(false, string.Empty, asked.Answered ? "git could not name the common git folder of the repository." : "git did not answer in time while the common git folder was asked for.");
    }

    /// <summary>Whether a worktree of the repository (the main checkout included) has <paramref name="refName"/> checked out — also a branch with no commit yet. Null when git did not say.</summary>
    public async Task<bool?> IsCheckedOutAsync(string repoPath, string refName, CancellationToken ct = default)
    {
        var listed = await RunAsync(repoPath, ["worktree", "list", "--porcelain"], ct: ct);
        if (!listed.Answered || !listed.Ok)
        {
            return null;
        }

        return listed.Out.Split('\n').Any(line => string.Equals(line.TrimEnd('\r'), "branch " + refName, StringComparison.Ordinal));
    }

    /// <summary>Whether <paramref name="ancestor"/> is an ancestor of <paramref name="descendant"/> (a commit is its own): true, false, or null when git could not say — a commit that is not there, a name that is not a full id, no answer.</summary>
    public async Task<bool?> IsAncestorAsync(string repoPath, string ancestor, string descendant, CancellationToken ct = default)
    {
        if (!IsFullId(ancestor) || !IsFullId(descendant))
        {
            return null;
        }

        var asked = await RunAsync(repoPath, ["merge-base", "--is-ancestor", ancestor, descendant], ct: ct);

        return !asked.Answered ? null : asked.ExitCode switch
        {
            0 => true,
            1 => false,
            _ => null,
        };
    }

    /// <summary>
    /// The <c>Coai-Task</c> trailers of the merge commits on the first-parent line of <paramref name="branch"/> (<c>refs/heads/work/…</c>), oldest first — what was merged. A trailer counts only on a commit with two parents and only once on it; a coder's own commits are on the second parent's side and never read.
    /// More than <see cref="HistoryLimit"/> commits on the line is <see cref="MergedTasksOutcome.TooMany"/> with the number: nothing is read from a history that long.
    /// </summary>
    public async Task<MergedTasksOutcome> MergedTasksAsync(string repoPath, string branch, CancellationToken ct = default)
    {
        if (!IsWritableRef(branch) || !branch.StartsWith(WorkPrefix, StringComparison.Ordinal))
        {
            return new MergedTasksOutcome.Unknown("The branch is not a refs/heads/work/ ref of the strict shape.");
        }

        var counted = await RunAsync(repoPath, ["rev-list", "--first-parent", "--count", branch], ct: ct);
        if (!counted.Answered || !counted.Ok || !int.TryParse(counted.Out.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count))
        {
            return new MergedTasksOutcome.Unknown(counted.Answered ? $"{branch} could not be read." : "git did not answer in time.");
        }

        if (count > HistoryLimit)
        {
            return new MergedTasksOutcome.TooMany(count);
        }

        var logged = await RunAsync(repoPath, ["log", "--first-parent", "-z", "--format=%H%x1f%P%x1f%(trailers:key=Coai-Task,valueonly,unfold,separator=%x1e)", branch], ct: ct);
        if (!logged.Answered || !logged.Ok || logged.Truncated)
        {
            return new MergedTasksOutcome.Unknown("git could not list the history of the branch.");
        }

        var tasks = new List<string>();
        foreach (var record in logged.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = record.Split('\x1f');
            var values = fields.Length == 3 ? fields[2].Split('\x1e', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];
            if (fields.Length == 3 && fields[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == 2 && values is [var one] && IsTrailerValue(one))
            {
                tasks.Add(one);
            }
        }

        tasks.Reverse();

        return new MergedTasksOutcome.Found(tasks);
    }

    /// <summary>
    /// The ONE function that writes a ref (C5, C10): <c>git update-ref --no-deref &lt;ref&gt; &lt;new&gt; &lt;old&gt;</c>. Only <c>refs/heads/work/</c> and <c>refs/heads/coder/</c>; the old value is always named (the zero id makes a new ref); a coder ref moves only forward, so its old value must be an ancestor of the new commit;
    /// <paramref name="force"/> is refused whatever else is right. A ref that is not at the old value is not moved and the answer says where it is.
    /// </summary>
    public async Task<AdvanceOutcome> AdvanceAsync(string repoPath, string refName, string newCommit, string? oldValue, bool force = false, CancellationToken ct = default)
    {
        var refused = LexicalRefusal(refName, newCommit, oldValue, force) ?? await ProofsAsync(repoPath, refName, newCommit, oldValue!, ct);
        if (refused is not null)
        {
            return refused;
        }

        var old = oldValue!;
        var written = await RunAsync(repoPath, ["update-ref", "-m", ReflogMessage, "--no-deref", refName, newCommit, old], ct: ct);
        if (written.Answered && written.Ok)
        {
            return new AdvanceOutcome.Moved(refName, old, newCommit);
        }

        return await WhyNotAsync(repoPath, refName, old, written, ct);
    }

    /// <summary>What git is asked before a write: the new commit is there, the ref moves forward, and the ref is not symbolic. Null when every proof held.</summary>
    private async Task<AdvanceOutcome.Refused?> ProofsAsync(string repoPath, string refName, string newCommit, string old, CancellationToken ct) =>
        await CommitIsThereAsync(repoPath, refName, newCommit, ct)
        ?? await IsForwardAsync(repoPath, refName, old, newCommit, ct)
        ?? (refName.StartsWith(WorkPrefix, StringComparison.Ordinal) ? await IsNotCheckedOutAsync(repoPath, refName, ct) : null)
        ?? await IsNotSymbolicAsync(repoPath, refName, ct);

    /// <summary>
    /// E5-S10: a work ref that a worktree has checked out (the main checkout included) is not moved: the write would leave that worktree's index and files behind the branch, and the person's next commit there would take the merged work out again. A coder ref is checked out in its coder's worktree by design;
    /// after the merge that worktree is behind its branch, so nothing may commit in it (E5 has no later turn; a later epic must know).
    /// </summary>
    private async Task<AdvanceOutcome.Refused?> IsNotCheckedOutAsync(string repoPath, string refName, CancellationToken ct)
    {
        var listed = await RunAsync(repoPath, ["worktree", "list", "--porcelain"], ct: ct);
        if (!listed.Answered || !listed.Ok)
        {
            return Refuse(AdvanceRefusal.GitFailed, listed.Answered ? "git worktree list failed, so it is not known whether the ref is checked out." : "git did not answer in time while the worktrees were listed.");
        }

        return listed.Out.Split('\n').Any(line => string.Equals(line.TrimEnd('\r'), "branch " + refName, StringComparison.Ordinal))
            ? Refuse(AdvanceRefusal.BadRef, $"{refName} is checked out in a worktree of this repository, so it was not moved under it.")
            : null;
    }

    private async Task<AdvanceOutcome.Refused?> CommitIsThereAsync(string repoPath, string refName, string newCommit, CancellationToken ct)
    {
        var exists = await RunAsync(repoPath, ["cat-file", "-e", $"{newCommit}^{{commit}}"], ct: ct);

        return !exists.Answered
            ? Refuse(AdvanceRefusal.GitFailed, "git did not answer in time while the new commit was looked for.")
            : exists.Ok ? null : Refuse(AdvanceRefusal.UnknownCommit, $"The commit {newCommit} is not in this repository, so {refName} was not moved.");
    }

    private async Task<AdvanceOutcome.Refused?> IsNotSymbolicAsync(string repoPath, string refName, CancellationToken ct)
    {
        var symbolic = await RunAsync(repoPath, ["symbolic-ref", "--quiet", refName], ct: ct);

        // Only exit code 1 says "not a symbolic ref": 128 is a broken repository, and goes no further to a write.
        return symbolic.Answered && symbolic.ExitCode == 1
            ? null
            : Refuse(AdvanceRefusal.BadRef, symbolic.Answered ? $"{refName} is a symbolic ref; writing it would move the ref it points at." : "git did not answer in time while the ref was looked at.");
    }

    private static AdvanceOutcome.Refused? LexicalRefusal(string refName, string newCommit, string? oldValue, bool force) =>
        force
            ? Refuse(AdvanceRefusal.ForceRefused, "A ref is never written with a force.")
            : !IsWritableRef(refName)
                ? Refuse(AdvanceRefusal.BadRef, "Only refs/heads/work/ and refs/heads/coder/ of the strict shape are written.")
                : !IsFullId(newCommit)
                    ? Refuse(AdvanceRefusal.BadCommit, "The new value must be a full 40-character commit id.")
                    : !IsFullId(oldValue)
                        ? Refuse(AdvanceRefusal.MissingOldValue, "A write names the old value of the ref: a full commit id, or the zero id for a ref that is not there yet.")
                        : null;

    /// <summary>E5-S9: a ref moves only forward — the old value is an ancestor of the new commit. A work ref may start from the zero id (coai makes it); a coder ref may not.</summary>
    private async Task<AdvanceOutcome.Refused?> IsForwardAsync(string repoPath, string refName, string old, string newCommit, CancellationToken ct)
    {
        if (old == ZeroId)
        {
            return refName.StartsWith(CoderPrefix, StringComparison.Ordinal)
                ? Refuse(AdvanceRefusal.NotForward, "A coder ref moves only forward from a commit it already holds; coai makes none here.")
                : null;
        }

        var ancestor = await IsAncestorAsync(repoPath, old, newCommit, ct);

        return ancestor == true
            ? null
            : Refuse(AdvanceRefusal.NotForward, ancestor is null ? "git could not say whether the old value is an ancestor of the new commit, so the ref was not moved." : "A ref moves only forward: its old value is not an ancestor of the new commit.");
    }

    private async Task<AdvanceOutcome> WhyNotAsync(string repoPath, string refName, string old, GitResult written, CancellationToken ct)
    {
        if (!written.Answered)
        {
            return Refuse(AdvanceRefusal.GitFailed, "git update-ref did not finish in time.");
        }

        var now = await RunAsync(repoPath, ["rev-parse", "--verify", "--quiet", $"{refName}^{{commit}}"], ct: ct);
        var actual = now.Answered && now.Ok && IsFullId(now.Out.Trim()) ? now.Out.Trim() : now.Answered && now.ExitCode == 1 ? ZeroId : string.Empty;

        return actual.Length > 0 && actual != old
            ? new AdvanceOutcome.Stale(refName, old, actual)
            : Refuse(AdvanceRefusal.GitFailed, $"git update-ref failed: {LastLine(written.Err)}");
    }

    // ---------- the merge ----------

    private async Task<CandidateOutcome?> BothCommitsAsync(string repoPath, string integrationHead, string head, CancellationToken ct)
    {
        var asked = await RunAsync(repoPath, ["cat-file", "--batch-check"], $"{integrationHead}^{{commit}}\n{head}^{{commit}}\n", ct);
        if (!asked.Answered)
        {
            return Bad(CandidateRefusal.GitFailed, "git did not answer in time while the commits were looked for.");
        }

        var lines = asked.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        return asked.Ok && lines.Length == 2 && lines.All(line => line.Contains(" commit ", StringComparison.Ordinal))
            ? null
            : Bad(CandidateRefusal.UnknownCommit, "A commit of the candidate is not in this repository, so nothing was merged.");
    }

    private async Task<(CandidateOutcome? Stop, string? Tree, CandidateMergeMode Mode)> MergeAsync(string repoPath, string b1, string h, CancellationToken ct)
    {
        if (await BuiltInNamedDriverAsync(repoPath, ct) is { } builtIn)
        {
            return (builtIn, null, CandidateMergeMode.AttributeSourceEmpty);
        }

        var told = AttributeSource ?? await CanBeToldAsync(repoPath, ct);
        var mode = told ? CandidateMergeMode.AttributeSourceEmpty : CandidateMergeMode.NamedAttributesRefused;
        var named = told ? await InfoAttributesNameMergeAsync(repoPath, b1, h, ct) : await ChangedPathsNameMergeAsync(repoPath, b1, h, ct);
        if (named is not null)
        {
            return (named, null, mode);
        }

        string[] verb = told
            ? [$"--attr-source={EmptyTree}", "merge-tree", "--write-tree", "-z", "--name-only", "--no-messages", b1, h]
            : ["merge-tree", "--write-tree", "-z", "--name-only", "--no-messages", b1, h];
        var merged = await RunAsync(repoPath, verb, ct: ct);
        if (!merged.Answered)
        {
            return (Bad(CandidateRefusal.GitFailed, "git merge-tree did not finish in time."), null, mode);
        }

        var fields = merged.Out.Split('\0');
        if (merged.ExitCode is not (0 or 1) || fields.Length == 0 || !IsFullId(fields[0]))
        {
            return (Bad(CandidateRefusal.GitFailed, $"git merge-tree failed: {LastLine(merged.Err)}"), null, mode);
        }

        return merged.ExitCode == 1
            ? (ConflictOf(fields.Skip(1).TakeWhile(path => path.Length > 0).Distinct(StringComparer.Ordinal).ToList()), null, mode)
            : (null, fields[0], mode);
    }

    /// <summary>
    /// E5-M7: git finds a driver of the configuration by its name BEFORE the built-in one, so a <c>merge.text.driver</c>, <c>merge.binary.driver</c> or <c>merge.union.driver</c> of the person's would run for the paths that the built-in merges (<c>merge.default=text</c> and the empty attribute source send every path there). When one is defined, nothing is merged.
    /// </summary>
    private async Task<CandidateOutcome?> BuiltInNamedDriverAsync(string repoPath, CancellationToken ct)
    {
        var asked = await RunAsync(repoPath, ["config", "--get-regexp", @"^merge\.(text|binary|union)\.driver$"], ct: ct);
        if (!asked.Answered)
        {
            return Bad(CandidateRefusal.GitFailed, "git config did not answer in time while the merge drivers were looked for.");
        }

        return asked.ExitCode == 1
            ? null
            : asked.ExitCode == 0
                ? Bad(CandidateRefusal.MergeRefused, "The configuration defines a merge driver named text, binary or union, which git would run in place of the built-in merge, so nothing was merged.")
                : Bad(CandidateRefusal.GitFailed, "git could not say which merge drivers the configuration defines, so nothing was merged.");
    }

    /// <summary>E5-S13: the paths are the head's text, so each is spelled by <see cref="PathSpelling.Bare"/> (a name with unusual characters is a fixed phrase) and the list is cut at <see cref="MostConflictPaths"/>; the whole count is kept.</summary>
    private static CandidateOutcome.Conflict ConflictOf(IReadOnlyList<string> paths) =>
        new([.. paths.Take(MostConflictPaths).Select(path => PathSpelling.Bare(path))]) { Total = paths.Count };

    /// <summary>Whether this git knows <c>--attr-source</c> (git 2.41): asked once, with a command that reads nothing.</summary>
    private async Task<bool> CanBeToldAsync(string repoPath, CancellationToken ct)
    {
        await _probe.WaitAsync(ct);
        try
        {
            _probed ??= (await RunAsync(repoPath, [$"--attr-source={EmptyTree}", "rev-parse", "--git-dir"], ct: ct)) is { Answered: true, Ok: true };

            return _probed.Value;
        }
        finally
        {
            _probe.Release();
        }
    }

    /// <summary>In the first mode git reads only the repository's own <c>info/attributes</c>: when that file has anything in it, the paths either side changed are looked at as in the second mode, against that file alone.</summary>
    private async Task<CandidateOutcome?> InfoAttributesNameMergeAsync(string repoPath, string b1, string h, CancellationToken ct)
    {
        var where = await RunAsync(repoPath, ["rev-parse", "--path-format=absolute", "--git-path", "info/attributes"], ct: ct);
        if (!where.Answered || !where.Ok || where.Out.Trim().Length == 0)
        {
            return Bad(CandidateRefusal.GitFailed, "git could not say where the repository's info/attributes is.");
        }

        var file = where.Out.Trim();
        string text;
        try
        {
            if (!File.Exists(file))
            {
                return null;
            }

            text = new FileInfo(file).Length > 64 * 1024 ? "too big to be read" : await File.ReadAllTextAsync(file, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            text = "not readable";
        }

        return text.Trim().Length == 0 ? null : await NamedOnChangedPathsAsync(repoPath, b1, h, [EmptyTree], ct);
    }

    /// <summary>In the second mode the three places a merge attribute can come from — the checkout, the integration head and the task's head — are asked about the paths either side changed.</summary>
    private Task<CandidateOutcome?> ChangedPathsNameMergeAsync(string repoPath, string b1, string h, CancellationToken ct) =>
        NamedOnChangedPathsAsync(repoPath, b1, h, [string.Empty, b1, h], ct);

    private async Task<CandidateOutcome?> NamedOnChangedPathsAsync(string repoPath, string b1, string h, string[] sources, CancellationToken ct)
    {
        var mergeBase = await RunAsync(repoPath, ["merge-base", b1, h], ct: ct);
        var baseId = mergeBase.Out.Trim();
        if (!mergeBase.Answered || !mergeBase.Ok || !IsFullId(baseId))
        {
            return Bad(CandidateRefusal.GitFailed, mergeBase.Answered ? "The two commits have no common ancestor, so nothing was merged." : "git did not answer in time while the merge base was looked for.");
        }

        var paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var side in new[] { b1, h })
        {
            var changed = await RunAsync(repoPath, ["diff-tree", "-r", "--name-only", "-z", "--no-renames", baseId, side], ct: ct);
            if (!changed.Answered || !changed.Ok || changed.Truncated)
            {
                return Bad(CandidateRefusal.GitFailed, "git could not list the paths the commits changed.");
            }

            paths.UnionWith(changed.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries));
        }

        if (paths.Count == 0)
        {
            return null;
        }

        var input = string.Concat(paths.Select(path => path + "\0"));
        foreach (var source in sources)
        {
            string[] args = source.Length == 0 ? ["check-attr", "-z", "--stdin", "merge"] : ["check-attr", $"--source={source}", "-z", "--stdin", "merge"];
            var asked = await RunAsync(repoPath, args, input, ct);
            if (!asked.Answered || !asked.Ok || asked.Truncated)
            {
                return Bad(CandidateRefusal.MergeRefused, "git could not say which merge attributes apply (a git older than 2.40 has no check-attr --source), so nothing was merged.");
            }

            var fields = asked.Out.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            for (var at = 0; at + 2 < fields.Length; at += 3)
            {
                if (fields[at + 2] != "unspecified")
                {
                    return Bad(CandidateRefusal.MergeRefused, $"A merge attribute is named for {PathSpelling.Spell(fields[at])}, and this git cannot be told to read no attributes, so nothing was merged.");
                }
            }
        }

        return null;
    }

    private async Task<CandidateOutcome> CommitAsync(string repoPath, string tree, string b1, string h, CandidateTrailers trailers, CandidateMergeMode mode, CancellationToken ct)
    {
        var message = $"coai: merge task {trailers.Task} into the integration branch\n\nCoai-Task: {trailers.Task}\nCoai-Job: {trailers.Job}\nCoai-Work: {trailers.Work}\n";
        var made = await RunAsync(repoPath, ["commit-tree", tree, "-p", b1, "-p", h, "-F", "-"], message, ct, identity: true);
        var commit = made.Out.Trim();

        return made.Answered && made.Ok && IsFullId(commit)
            ? new CandidateOutcome.Made(commit, tree, mode)
            : Bad(CandidateRefusal.GitFailed, made.Answered ? $"git commit-tree failed: {LastLine(made.Err)}" : "git commit-tree did not finish in time.");
    }

    // ---------- the process ----------

    private readonly record struct GitResult(bool Answered, int ExitCode, string Out, string Err, bool Truncated)
    {
        public bool Ok => Answered && ExitCode == 0;
    }

    private async Task<GitResult> RunAsync(string repoPath, IReadOnlyList<string> args, string stdIn = "", CancellationToken ct = default, bool identity = false)
    {
        var environment = new Dictionary<string, string?>(CoderGit.Environment, StringComparer.Ordinal)
        {
            ["GIT_NO_LAZY_FETCH"] = "1",
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GIT_ATTR_NOSYSTEM"] = "1",
        };
        if (identity)
        {
            environment["GIT_AUTHOR_NAME"] = AuthorName;
            environment["GIT_AUTHOR_EMAIL"] = AuthorEmail;
            environment["GIT_COMMITTER_NAME"] = AuthorName;
            environment["GIT_COMMITTER_EMAIL"] = AuthorEmail;
        }

        var result = await launcher.RunAsync(new ProcessRequest("git", CoderGit.Argv(["--no-replace-objects", .. Quiet, .. args]), repoPath)
        {
            Timeout = Budget,
            Environment = environment,
            StdIn = stdIn,
        }, ct);

        return result.TimedOut || result.Cancelled
            ? new GitResult(false, -1, string.Empty, string.Empty, false)
            : new GitResult(true, result.ExitCode, result.StdOut, result.StdErr, result.Truncated);
    }

    private static string LastLine(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "no message";


    private static CandidateOutcome.Refused Bad(CandidateRefusal reason, string sentence) => new(reason, sentence);

    private static AdvanceOutcome.Refused Refuse(AdvanceRefusal reason, string sentence) => new(reason, sentence);
}
