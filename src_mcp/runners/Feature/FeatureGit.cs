using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;

namespace CoaiMcp.Runners.Feature;

/// <summary>
/// The git calls of a feature's change set (issue #1295): protected as the candidate commit's are (<see cref="CandidateGit"/>), with every object they
/// write going to a temporary folder beside the repository's own objects.
/// </summary>
/// <remarks>
/// <para><b>The repository is read, never written.</b> The tree "HEAD without this feature" has to be an object before git can compare it, and the tool
/// says of itself that it only reads. <c>GIT_OBJECT_DIRECTORY</c> names the temporary folder and <c>GIT_ALTERNATE_OBJECT_DIRECTORIES</c> the objects of the
/// COMMON git folder, so a linked worktree works, and the folder goes away with this object.</para>
/// <para><b>A merge driver of the person's does not run</b>: the attributes are those of an empty tree, and the built-in text merge is the default. A file
/// marked <c>merge=union</c> is merged as text here; where that changes what is shown, the file is one that other work changed too, and it is named.</para>
/// </remarks>
internal sealed class FeatureGit : IDisposable
{
    private static readonly string[] Protected =
        ["--no-replace-objects", "-c", "gc.auto=0", "-c", "commit.gpgsign=false", "-c", "core.attributesFile=/dev/null", "-c", "merge.default=text", "-c", "merge.renormalize=false", "-c", "log.showSignature=false"];

    private const int AnswerCeilingChars = 8 * 1024 * 1024;

    private readonly IProcessLauncher _launcher;
    private readonly string _repoPath;
    private readonly string _objects;

    private FeatureGit(IProcessLauncher launcher, string repoPath, string objects, string commonObjects)
    {
        (_launcher, _repoPath, _objects) = (launcher, repoPath, objects);
        Environment = new Dictionary<string, string?>(CoderGit.Environment, StringComparer.Ordinal)
        {
            // The person's own repository, and no file of its worktree is read: a partial clone may fetch the old files, as every other review of it does.
            ["GIT_NO_LAZY_FETCH"] = null,
            ["GIT_OBJECT_DIRECTORY"] = objects,
            ["GIT_ALTERNATE_OBJECT_DIRECTORIES"] = commonObjects,
            ["GIT_ATTR_NOSYSTEM"] = "1",
            ["GIT_AUTHOR_NAME"] = "coai",
            ["GIT_AUTHOR_EMAIL"] = "coai@invalid",
            ["GIT_COMMITTER_NAME"] = "coai",
            ["GIT_COMMITTER_EMAIL"] = "coai@invalid",
        };
    }

    /// <summary>What a git call needs to see the objects written here.</summary>
    public IReadOnlyDictionary<string, string?> Environment { get; }

    /// <summary>A file in the temporary folder, for an index that is nobody's checkout.</summary>
    public string Scratch(string name) => Path.Combine(_objects, name);

    public static async Task<FeatureGit> OpenAsync(IProcessLauncher launcher, string repoPath, CancellationToken ct)
    {
        var asked = await launcher.RunAsync(
            new ProcessRequest("git", [.. RepositoryIdentity.CommonDirArgs], repoPath) { Timeout = FeatureOutlineBuilder.GitDeadline }, ct);
        var common = asked.StdOut.Trim();

        return asked.ExitCode == 0 && Path.IsPathRooted(common)
            ? new FeatureGit(launcher, repoPath, Directory.CreateTempSubdirectory("coai-feature-").FullName, Path.Combine(common, "objects"))
            : throw new ContextException("rev-parse --git-common-dir", $"git could not name the common git folder of '{repoPath}'");
    }

    /// <summary>Runs git and answers its output; an exit code outside <paramref name="expected"/> is a <see cref="ContextException"/>.</summary>
    public async Task<(int Exit, string Out)> RunAsync(IReadOnlyList<string> args, CancellationToken ct, string stdin = "", string index = "", int[]? expected = null)
    {
        var environment = index.Length == 0 ? Environment : new Dictionary<string, string?>(Environment, StringComparer.Ordinal) { ["GIT_INDEX_FILE"] = index };
        var result = await _launcher.RunAsync(
            new ProcessRequest("git", CoderGit.Argv([.. Protected, .. args]), _repoPath)
            {
                StdIn = stdin,
                Timeout = FeatureOutlineBuilder.GitDeadline,
                MaxOutputChars = AnswerCeilingChars,
                Environment = environment,
            }, ct);
        ct.ThrowIfCancellationRequested();

        return result.TimedOut ? throw new ContextException(Verb(args), "git did not finish in time; its process tree was killed")
            : result.Truncated ? throw new ContextException(Verb(args), "git answered more than the 8 MB that are read here: the feature began too long ago, or too much changed since")
            : !(expected ?? [0]).Contains(result.ExitCode) ? throw new ContextException(Verb(args), result.StdErr.Trim())
            : (result.ExitCode, result.StdOut);
    }

    private static string Verb(IReadOnlyList<string> args) => args.FirstOrDefault(a => !a.StartsWith('-')) ?? "git";

    public void Dispose()
    {
        try
        {
            Directory.Delete(_objects, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temporary folder that could not be removed is the system's to clean: the review is done either way.
        }
    }
}
