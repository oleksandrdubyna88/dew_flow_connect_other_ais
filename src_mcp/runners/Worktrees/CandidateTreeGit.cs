using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>
/// The door of coai's own git on a CANDIDATE's worktree (epoch 3 E5 s3, the security verify, E5-M4): the commands that run on the host, in a tree that a unit could write, and the walk that must come before them.
/// </summary>
/// <remarks>
/// <para><b>It is the coder-tree door and more.</b> <see cref="CoderGit.Refusal"/> (the pointer, the verb) and <see cref="CoderGit.Argv"/> (hooks off, fsmonitor off) still hold. Added here, so the shared door of E2 is not changed: lazy fetching off and no prompt (<c>GIT_NO_LAZY_FETCH</c>, <c>GIT_TERMINAL_PROMPT</c>).</para>
/// <para><b>The walk comes first.</b> Git looks into a gitlink folder, and runs a child <c>git status</c> there with the configuration of the repository it finds. A check step can write such a repository under a gitlink that no mount covers. So no git command runs in the tree before <see cref="Problem"/> has said the tree is plain: no <c>.git</c> entry
/// of any kind below the root, and every gitlink folder a real, empty folder (on the host a mount is only inside a unit, so the folder is empty). Every <c>status</c> also carries <c>--ignore-submodules=all</c>, so that a change inside a gitlink is the walk's to see and never git's to run.</para>
/// </remarks>
internal sealed class CandidateTreeGit(IProcessLauncher launcher)
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);

    /// <summary>The environment of every git process of a candidate's tree: the names that move git taken out, no lazy fetch and no prompt.</summary>
    internal static IReadOnlyDictionary<string, string?> Environment { get; } = new Dictionary<string, string?>(CoderGit.Environment, StringComparer.Ordinal)
    {
        ["GIT_NO_LAZY_FETCH"] = "1",
        ["GIT_TERMINAL_PROMPT"] = "0",
    };

    /// <summary>The flags a candidate's git command starts with, before the coder-tree door's own.</summary>
    internal static IReadOnlyList<string> Flags => [];

    /// <summary>
    /// One git command in the tree: refused, with a sentence and no process, when the pointer is not the file coai wrote down or the verb is not allowed (<see cref="CoderGit.Refusal"/>); otherwise run in the tree's root with <see cref="Flags"/>, <see cref="Environment"/> and the coder-tree door's flags.
    /// The caller has run <see cref="Problem"/>.
    /// </summary>
    internal async Task<GitAnswer> RunAsync(CoderTree tree, IReadOnlyList<string> args, CancellationToken ct = default)
    {
        string[] full = ["--no-replace-objects", .. args];
        var refusal = CoderGit.Refusal(tree, full);
        if (refusal.Length > 0)
        {
            return new GitAnswer(false, false, string.Empty, Refusal: refusal);
        }

        var result = await launcher.RunAsync(new ProcessRequest("git", [.. Flags, .. CoderGit.Argv(full)], tree.Root) { Timeout = Budget, Environment = Environment }, ct);

        return result.TimedOut || result.Cancelled
            ? GitAnswer.Broken
            : new GitAnswer(true, result.ExitCode == 0, result.StdOut, result.Truncated);
    }

    /// <summary>The sentence that says why the tree is not plain, or empty: a <c>.git</c> entry below the root (a file, a folder or a link, in any spelling of the case) or a gitlink folder that is not a real, empty folder. Reads the disk only; no process.</summary>
    internal static string Problem(CoderTree tree, IReadOnlyList<string> gitlinks)
    {
        try
        {
            return NestedGit(tree.Root) is { Length: > 0 } nested ? nested : GitlinkFolders(tree.Root, gitlinks);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the worktree could not be walked ({e.GetType().Name}), so the checks are not trusted and no git command was run in it";
        }
    }

    private static string NestedGit(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if (string.Equals(entry.Name, ".git", StringComparison.OrdinalIgnoreCase) && !(folder == root && entry.Name == ".git"))
                {
                    return "the worktree holds a .git entry below its root, which git would look into and run a program from, so the checks are not trusted and no git command was run in it";
                }

                if (entry is DirectoryInfo && entry.LinkTarget is null && (entry.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    pending.Push(entry.FullName);
                }
            }
        }

        return string.Empty;
    }

    private static string GitlinkFolders(string root, IReadOnlyList<string> gitlinks)
    {
        foreach (var path in gitlinks)
        {
            if (!IsPlainEmpty(root, path))
            {
                return $"the gitlink folder {PathSpelling.Spell(path)} of the worktree is not a real, empty folder, so the checks are not trusted and no git command was run in the tree";
            }
        }

        return string.Empty;
    }

    /// <summary>Whether every folder from the root down to the path is a real folder (not a link, not a file) and the last one is empty — what git leaves for a gitlink.</summary>
    private static bool IsPlainEmpty(string root, string path)
    {
        var walked = root;
        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..")
            {
                return false;
            }

            walked = Path.Combine(walked, segment);
            if (RealPath.Lstat(walked).Kind != EntryKind.Directory)
            {
                return false;
            }
        }

        return !Directory.EnumerateFileSystemEntries(walked).Any();
    }
}
