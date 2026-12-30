using System.ComponentModel;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Snapshots;
using CoaiMcp.Runners.Worktrees;
using Serilog;

namespace CoaiMcp.Server.Gates;

/// <summary>What one gate round, or one pick, has of the project's code.</summary>
/// <param name="Scratch">The round's scratch, the copy in it when there is one; the round disposes it.</param>
/// <param name="Folder">Where the reviewers start: the copy's root, or the empty folder the round goes on in.</param>
/// <param name="Commit">The commit the copy was made from, shortened — empty when there is no copy.</param>
/// <param name="Why">Why there is no copy — empty when there is one.</param>
internal sealed record GateCopy(RoundScratch Scratch, string Folder, string Commit, string Why)
{
    public bool Made => Commit.Length > 0;

    /// <summary>Whether every reviewer dealt had the code: the copy was made and each of them reads files.</summary>
    public bool SeenByAll(IReadOnlyList<ReviewerWork> reviewers) => Made && Without(reviewers).Length == 0;

    /// <summary>What the round's answer says about the code: the commit the reviewers were given and who was given none, or why nobody was.</summary>
    public string Sentence(IReadOnlyList<ReviewerWork> reviewers)
    {
        if (!Made)
        {
            return $"no reviewer saw the project's code: {Why}";
        }

        var without = Without(reviewers);

        return $"the reviewers were given the project's committed files at {Commit} (uncommitted work is not in them)"
            + (without.Length > 0 ? $"; without the code: {without}" : string.Empty);
    }

    /// <summary>The providers whose reviewers read no files — an API row, a local engine, a Team server.</summary>
    private static string Without(IReadOnlyList<ReviewerWork> reviewers) => string.Join(", ", reviewers
        .Where(work => work.Invocation.Adapter?.ReadsTheCheckout != true)
        .Select(work => work.Invocation.Provider)
        .Distinct(StringComparer.OrdinalIgnoreCase));
}

/// <summary>
/// The project's code for a design or architecture gate (issue #1199): a read-only copy of the files of one commit. When it can
/// be made, every reviewer and every model of the pick that reads files starts in it, whatever <c>COAI_CODE_WORKSPACE</c> says.
/// </summary>
/// <remarks>
/// <para><b>The copy, never the worktree.</b> A worktree carries the reviewed branch's own configuration, and three of the CLIs
/// act on it: claude runs the project's hooks; codex loads the branch's <c>.codex/config.toml</c>, MCP servers included, when
/// the person trusted the main repository (measured on 0.171); git itself runs a <c>post-checkout</c> script of the branch when
/// <c>core.hooksPath</c> is relative, or a filter with a relative command. So the tree is made with both off, copied without those files
/// (<see cref="SnapshotOptions.Gates"/>) into the round's scratch, and given back before the first reviewer starts.</para>
/// <para><b>No copy is a reason, not an error.</b> The round runs in an empty folder, and its prompt and its answer say so.</para>
/// </remarks>
internal sealed class GateCode(IProcessLauncher launcher, string treeRoot, ILogger log)
{
    private readonly WorktreeManager _trees = new(launcher, treeRoot, message => log.Warning("gate worktrees: {Detail}", message), guarded: true);

    /// <param name="readers">The runtimes about to be asked: with none that reads files, no copy is made.</param>
    /// <param name="scratch">The round's own scratch; disposed here only when a cancellation leaves with it.</param>
    /// <param name="at">The commit to copy — empty when the review round recorded none.</param>
    /// <param name="owner">Names the tree. A round and a pick of one session differ, so neither sweeps the other's.</param>
    /// <param name="empty">The empty folder the reviewers start in when there is no copy.</param>
    public async Task<GateCopy> CopyAsync(
        IReadOnlyList<IReviewerRuntime> readers, RoundScratch scratch, string repoPath, string at, string owner, string empty, CancellationToken ct)
    {
        if (!readers.Any(runtime => runtime.ReadsTheCheckout))
        {
            // The configuration, not a failure: said in the answer, no warning in the log.
            return new GateCopy(scratch, empty, string.Empty, "none of the models asked here reads files (an API, local or Team server reviewer gets the prompt only)");
        }

        if (at.Length == 0)
        {
            return Without(scratch, empty, "the review round recorded no commit");
        }

        try
        {
            var sha = await _trees.ResolveShaAsync(repoPath, at);
            await using var tree = await _trees.AddAsync(repoPath, sha, owner, round: 1);
            var outcome = await new ReviewSnapshots(launcher, SnapshotOptions.Gates, SnapshotBudget.Shared, note => log.Warning("{Note}", note))
                .MakeAsync(new SnapshotSource.Pinned(tree.Path), scratch.Directory, ct);

            return outcome is SnapshotOutcome.Made made
                ? new GateCopy(scratch.With(made, Short(sha)), made.Snapshot.Root, Short(sha), string.Empty)
                : Without(scratch, empty, ((SnapshotOutcome.Refused)outcome).Reason);
        }
        catch (Exception e) when (e is WorktreeException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            return Without(scratch, empty, e.Message);
        }
        catch
        {
            scratch.Dispose();
            throw;
        }
    }

    private GateCopy Without(RoundScratch scratch, string empty, string why)
    {
        log.Warning("the gate runs without the project's code: {Reason}", why);

        return new GateCopy(scratch, empty, string.Empty, why);
    }

    private static string Short(string sha) => sha[..12];
}
