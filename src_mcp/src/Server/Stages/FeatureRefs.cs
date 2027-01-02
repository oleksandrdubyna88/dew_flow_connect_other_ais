using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;

namespace CoaiMcp.Server;

/// <summary>The two commits a feature review compares — both resolved to full ids before anything is built.</summary>
/// <param name="Base">The commit before the first epic; empty when the round is skipped before it mattered (D17).</param>
/// <param name="Head">The checkout's HEAD — what the review reads and records.</param>
internal sealed record FeatureRange(string Base, string Head)
{
    /// <summary>The feature's own commits, for a review by issue; none for a plan file, which compares the whole range.</summary>
    public FeatureCommits Commits { get; init; } = FeatureCommits.None;

    /// <summary>What the session keeps to know this work again: the commits, which stay the same while HEAD moves, or else the base.</summary>
    public string Hold => Commits.Any ? FeatureCommitSet.Of(Commits.All) : Base;
}

/// <summary>
/// The git half of <c>review_feature</c>'s refusals (plan §4.5, item 4): the repository's top level
/// (asked first, before the plan is read), its HEAD, a base that resolves, is not the head, is an ancestor of it, and leaves something to review.
/// </summary>
/// <remarks>
/// <para><b>The head is the checkout's HEAD</b> (S2.2b, the coordinator's shape of D2): the caller runs
/// the review from the tree the feature is on, and a head it would have to name is a head it could
/// mistype. Resolved here to a full id and handed to the engine as that id, so the commit these checks
/// passed is the commit the round reads — not whatever HEAD has become by the time it resolves again.</para>
/// <para><b>The base ref is guarded before git sees it.</b> A value opening with <c>-</c> would be read as
/// an option; whitespace or a control character is never a ref a caller meant. Each refusal names what
/// was wrong and what to pass instead.</para>
/// <para>Every git call goes through the product's one launcher with its own deadline.</para>
/// </remarks>
internal sealed class FeatureRefs(IProcessLauncher launcher)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The range, or the sentence refusing it. With <paramref name="skipping"/> only the head is needed —
    /// a skipped round records the head it would have read — so the base is not asked about at all.
    /// </summary>
    /// <param name="headRef">
    /// The <c>head</c> the caller named, or empty. It never chooses what is read; when given it must be
    /// the checkout's HEAD, and it is held to that BEFORE the skip, so a caller on the wrong checkout is
    /// told whatever the round would have been (§9.30).
    /// </param>
    public async Task<FeatureInput<FeatureRange>> ResolveAsync(string repoPath, string baseRef, string headRef, bool skipping, CancellationToken ct)
    {
        var head = await CommitAsync(repoPath, "HEAD", ct);
        var notTheHead = head.Length == 0
            ? $"'{repoPath}' has no commit at HEAD — a feature review reads a committed head"
            : await HeadRefProblemAsync(repoPath, headRef.Trim(), head, ct);

        return notTheHead.Length > 0 ? Refused(notTheHead)
            : skipping ? new FeatureInput<FeatureRange>.Accepted(new FeatureRange(string.Empty, head))
            : await WithBaseAsync(repoPath, baseRef.Trim(), head, ct);
    }

    /// <summary>
    /// Why the caller's <c>head</c> is not the checkout's HEAD — or empty when it named none, or named that
    /// very commit in any spelling git resolves (a full id, an abbreviation, a branch, <c>HEAD</c>).
    /// </summary>
    /// <remarks>
    /// <b>An explicit refusal, not a silent default.</b> Until 2026-09-28 the tool declared no <c>head</c>,
    /// the product's own snippet told callers to pass one, and the SDK drops an undeclared argument without
    /// an error — so a caller naming another commit on another checkout got a clean review of the tree it
    /// was on (found by the D26 live run, §9.30). Declared now, and held to the one commit it may name.
    /// </remarks>
    private async Task<string> HeadRefProblemAsync(string repoPath, string headRef, string head, CancellationToken ct)
    {
        if (headRef.Length == 0)
        {
            return string.Empty;
        }

        var shape = RefShapeProblem("head", headRef);

        return shape.Length > 0 ? shape : NotTheCheckoutsHead(repoPath, headRef, await CommitAsync(repoPath, headRef, ct), head);
    }

    /// <summary>The sentence for a <c>head</c> that resolved to <paramref name="named"/> (empty: to nothing), or empty when it is the checkout's.</summary>
    private static string NotTheCheckoutsHead(string repoPath, string headRef, string named, string head) =>
        (named.Length == 0, string.Equals(named, head, StringComparison.OrdinalIgnoreCase)) switch
        {
            (true, _) => $"head '{headRef}' does not resolve to a commit in '{repoPath}' — the head reviewed is this checkout's HEAD ({head}); check out the commit that holds the feature and run the review from that checkout, or omit head",
            (false, true) => string.Empty,
            (false, false) => $"head '{headRef}' is commit {named}, but this checkout's HEAD is {head} — the head reviewed is always the checkout's HEAD, never an argument; check out {named} (or run the review from the checkout that holds it) and call again, or omit head",
        };

    private async Task<FeatureInput<FeatureRange>> WithBaseAsync(string repoPath, string baseRef, string head, CancellationToken ct)
    {
        var problem = BaseRefProblem(baseRef);
        var baseSha = problem.Length == 0 ? await CommitAsync(repoPath, baseRef, ct) : string.Empty;

        return problem.Length > 0 ? Refused(problem)
            : baseSha.Length == 0 ? Refused($"baseRef '{baseRef}' does not resolve to a commit in '{repoPath}' — pass the commit before the first epic (a SHA, a tag, or a branch that still points at it)")
            : string.Equals(baseSha, head, StringComparison.OrdinalIgnoreCase) ? Refused($"baseRef '{baseRef}' is HEAD itself ({head}) — there is nothing between them to review; pass the commit before the first epic")
            : await AncestryAsync(repoPath, baseRef, new FeatureRange(baseSha, head), ct);
    }

    private async Task<FeatureInput<FeatureRange>> AncestryAsync(string repoPath, string baseRef, FeatureRange range, CancellationToken ct)
    {
        var ancestor = await GitAsync(repoPath, ["merge-base", "--is-ancestor", range.Base, range.Head], ct);

        return ancestor.ExitCode == 0
            ? await ReviewableAsync(repoPath, baseRef, range, ct)
            : Refused($"baseRef '{baseRef}' ({range.Base}) is not an ancestor of HEAD ({range.Head}) — a feature review compares the commit before the first epic with the head the epics led to; check out the branch the feature is on, or pass the right base");
    }

    /// <summary>The range, when it changes a file a reviewer is shown — lock files and build output are not (<c>DiffExclusions</c>).</summary>
    private async Task<FeatureInput<FeatureRange>> ReviewableAsync(string repoPath, string baseRef, FeatureRange range, CancellationToken ct)
    {
        var change = await new ContextAssembler(launcher).ReviewableAsync(repoPath, range.Base, range.Head, ct: ct);

        return change.IsEmpty
            ? Refused(NothingBetween(baseRef, range, change.ChangedButExcluded))
            : new FeatureInput<FeatureRange>.Accepted(range);
    }

    private static string NothingBetween(string baseRef, FeatureRange range, IReadOnlyList<string> excluded) =>
        $"nothing reviewable changed between baseRef '{baseRef}' ({range.Base}) and HEAD ({range.Head})"
        + (excluded.Count == 0 ? string.Empty : $" — only files a reviewer is never shown: {string.Join(", ", excluded.Take(10))}{(excluded.Count > 10 ? ", …" : string.Empty)}");

    /// <summary>Why <paramref name="baseRef"/> cannot be put to git, or empty when it can.</summary>
    internal static string BaseRefProblem(string baseRef) =>
        baseRef.Length == 0 ? "baseRef was not given — pass the commit before the first epic (the plan's merge base with main before epic 1)"
        : RefShapeProblem("baseRef", baseRef);

    /// <summary>
    /// Why a ref the caller wrote cannot be put to git — it opens with <c>-</c> (git would read an option) or
    /// carries whitespace or a control character (never a ref anyone meant) — or empty when it can. One guard
    /// for both refs the tool takes, <paramref name="argument"/> naming which.
    /// </summary>
    private static string RefShapeProblem(string argument, string value) => value switch
    {
        _ when value.StartsWith('-') => $"{argument} '{value}' starts with '-', which git would read as an option — pass a commit, a tag or a branch",
        _ when value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) => $"{argument} '{value}' contains whitespace or a control character — pass a commit, a tag or a branch",
        _ => string.Empty,
    };

    /// <summary>Why <paramref name="repoPath"/> is not a repository's top level, or empty when it is — asked before the plan is read from it.</summary>
    /// <remarks>
    /// <b>Git answers the REAL path, the caller holds a spelling</b>, so the two are compared with every
    /// link resolved (<see cref="WorktreePaths.Same"/>). On macOS they always differ: a repository under
    /// <c>/var/folders/…</c> is <c>/private/var/folders/…</c> to git, because <c>/var</c> is a link, and a
    /// comparison that only normalised spelling refused every such repository as being inside itself. The
    /// same holds for a checkout reached through any symlink or a Windows junction.
    /// </remarks>
    internal async Task<string> TopLevelProblemAsync(string repoPath, CancellationToken ct)
    {
        var top = Directory.Exists(repoPath) ? await GitAsync(repoPath, ["rev-parse", "--show-toplevel"], ct) : null;

        return top is null ? $"'{repoPath}' is not a directory on this machine"
            : top.ExitCode != 0 ? $"'{repoPath}' is not a git repository: {top.StdErr.Trim()}"
            : WorktreePaths.Same(top.StdOut.Trim(), repoPath) ? string.Empty
            : $"'{repoPath}' is inside a repository whose top level is '{top.StdOut.Trim()}' — pass the top level (git rev-parse --show-toplevel), which is what the review's paths are read from";
    }

    /// <summary>The full id of <paramref name="rev"/>'s commit, or empty when git cannot resolve one.</summary>
    private async Task<string> CommitAsync(string repoPath, string rev, CancellationToken ct)
    {
        var result = await GitAsync(repoPath, ["rev-parse", "--verify", "--quiet", $"{rev}^{{commit}}"], ct);

        return result.ExitCode == 0 ? result.StdOut.Trim() : string.Empty;
    }

    private async Task<ProcessResult> GitAsync(string repoPath, IReadOnlyList<string> args, CancellationToken ct) =>
        await launcher.RunAsync(new ProcessRequest("git", args, repoPath) { Timeout = Deadline }, ct);

    private static FeatureInput<FeatureRange>.Refused Refused(string sentence) => new(sentence);
}
