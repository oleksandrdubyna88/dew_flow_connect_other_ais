using CoaiMcp.Runners.Git;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>
/// Fills a round worktree's submodules from the PARENT checkout's own copies.
/// </summary>
/// <remarks>
/// <para>git does not populate submodules in a linked worktree, and a repository may keep written
/// rules (or code a change depends on) in a submodule — so a conventions pass would read an empty
/// directory where the rules were supposed to be, and report compliance with a body of rules it had
/// never seen. Measured 2026-09-04 on a repository whose <c>.claude/rules/</c> held nothing but a mount.</para>
/// <para><b>From the parent, not from the remote.</b> The parent's object store already holds every
/// commit the reviewed SHA pins, so cloning from it is offline, faster, and immune to a private
/// submodule or an unreachable host. `git worktree add` has no `--recurse-submodules` to do this
/// (git 2.55), and the plain `submodule update --init` goes to the network — this is the same
/// command with its source pointed at the checkout beside it.</para>
/// <para><b>A failure is not a failed round.</b> A round with fewer rules is worse than a round with
/// all of them, and far better than no round at all — so nothing here throws. The absence is not
/// silent either: <see cref="Context.RuleFiles"/> names a declared rules mount that stayed empty, in
/// the prompt, where the reviewer can act on it.</para>
/// </remarks>
/// <param name="lfs">Whether git-LFS stays on in the submodules (<see cref="TreeGit.FiltersOffAsync"/>).</param>
internal sealed class SubmodulePopulator(IProcessLauncher launcher, bool lfs)
{
    /// <summary>A local clone that has not finished in a minute is not going to.</summary>
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);

    public async Task PopulateAsync(string repoPath, string worktreePath)
    {
        var mounts = GitModules.In(worktreePath);
        IReadOnlyList<string> filters = [];
        // Asked once for all of them, in both folders, because an include can depend on the branch or the git folder. Without
        // the answer nothing is checked out: every mount stays empty.
        if (mounts.Count == 0 || !await TriedAsync(async () => filters =
            [.. await TreeGit.FiltersOffAsync(launcher, repoPath, lfs), .. await TreeGit.FiltersOffAsync(launcher, worktreePath, lfs)]))
        {
            return;
        }

        foreach (var mount in mounts)
        {
            await TriedAsync(() => OneAsync(repoPath, worktreePath, mount, filters));
        }
    }

    /// <summary>
    /// One step's worth of trying, and whether it went through. Nothing thrown here may end the round, and nothing thrown by
    /// one mount may stop the next: a launcher that cannot start git, a path deleted underneath us,
    /// a permission — every one of them is a round with fewer rules, and the bundle says which.
    /// </summary>
    private static async Task<bool> TriedAsync(Func<Task> step)
    {
        try
        {
            await step();
            return true;
        }
        catch (Exception e) when (e is IOException
            or UnauthorizedAccessException
            or InvalidOperationException
            or System.ComponentModel.Win32Exception
            or OperationCanceledException
            or WorktreeException)
        {
            // Named to the reviewer by RuleFiles.MissingMounts, not lost here.
            return false;
        }
    }

    private async Task OneAsync(string repoPath, string worktreePath, SubmoduleMount mount, IReadOnlyList<string> filters)
    {
        var source = LocalSource(repoPath, mount);
        if (source.Length == 0)
        {
            return;
        }

        await launcher.RunAsync(TreeGit.Request(
            worktreePath,
            Budget,
            [
                .. filters,
                // The mitigation this lifts (CVE-2022-39253) is about a submodule URL the REPOSITORY
                // supplies; the URL below is one we computed and contained. It is set for this one
                // invocation, never for a repository.
                "-c", "protocol.file.allow=always",
                "-c", $"submodule.{mount.Name}.url={source}",
                // --checkout, whatever way of updating is configured: that one can be a command.
                "submodule", "update", "--init", "--checkout", "--", mount.Path,
            ]));
    }

    /// <summary>
    /// The parent's own working copy of this submodule, or nothing when it cannot serve as one.
    /// </summary>
    /// <remarks>
    /// Two ways it cannot. The path may resolve outside the parent checkout — <c>.gitmodules</c> is
    /// a file inside the repository under review, so its paths are input, not fact. Or the parent
    /// may never have initialised the submodule itself, in which case there is no object store to
    /// clone and the honest answer is to leave the mount empty and let the bundle say so.
    /// </remarks>
    private static string LocalSource(string repoPath, SubmoduleMount mount)
    {
        var root = Path.GetFullPath(repoPath);
        var candidate = Path.GetFullPath(Path.Combine(root, mount.Path));
        var inside = candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        return inside && NoLinksBetween(root, candidate) && GitMarker.HasGit(candidate)
            ? candidate.Replace('\\', '/')
            : string.Empty;
    }

    /// <summary>
    /// No directory between the checkout and the source is a junction or symlink.
    /// </summary>
    /// <remarks>
    /// <see cref="Path.GetFullPath(string)"/> collapses <c>..</c> but cannot see a reparse point, so
    /// a path that reads as "inside the checkout" can land anywhere on the disk. That matters here
    /// and nowhere else in this file: the result becomes a clone SOURCE with
    /// <c>protocol.file.allow</c> lifted, so an unresolved junction is any local repository's
    /// contents arriving in a reviewer's prompt.
    /// </remarks>
    private static bool NoLinksBetween(string root, string candidate) => Ancestry(root, candidate).All(IsNotLink);

    /// <summary>Every directory from the candidate up to, but not including, the checkout root.</summary>
    private static IEnumerable<DirectoryInfo> Ancestry(string root, string candidate)
    {
        for (var dir = new DirectoryInfo(candidate); dir is not null; dir = dir.Parent)
        {
            if (string.Equals(dir.FullName, root, StringComparison.OrdinalIgnoreCase))
            {
                yield break;
            }

            yield return dir;
        }
    }

    private static bool IsNotLink(DirectoryInfo dir) =>
        !dir.Exists || !dir.Attributes.HasFlag(FileAttributes.ReparsePoint);
}
