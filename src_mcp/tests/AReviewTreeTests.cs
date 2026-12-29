using Xunit;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// Real git, temp repositories — everything here is a rule that only shows up against the real tool.
/// </summary>
/// <remarks>
/// <para>The first test is the story: a tree somebody is reading must survive the gate's own
/// worktree pruning, which runs on every <c>open</c>. It is red against a tree made with the round
/// prefix under the round storage root, which is how it shows its teeth.</para>
/// <para>The submodule tests need <c>protocol.file.allow=always</c>: git refuses a file-protocol
/// submodule by default since CVE-2022-39253, and every submodule here is a local path.</para>
/// </remarks>
public sealed class AReviewTreeTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly List<string> _temps = [];
    private string _repo = string.Empty;
    private string _root = string.Empty;
    private string _roundStorage = string.Empty;
    private string _sha = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _repo = Temp("coai-repo-");
        _root = Temp("coai-review-root-");
        _roundStorage = Temp("coai-wt-storage-");
        await Git(_repo, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "v1");
        await Git(_repo, "add", ".");
        await Git(_repo, "commit", "-m", "v1");
        _sha = await ShaOf(_repo, "HEAD");
    }

    /// <summary>
    /// Unlock EVERYTHING first, then delete everything — two passes, and the order is the whole point.
    /// </summary>
    /// <remarks>
    /// One pass deleted the repository first (it is the first temp made) and then ran
    /// <c>git worktree unlock</c> for the next temp with that repository as its working directory. On
    /// Windows a missing working directory is tolerated; on Linux <c>Process.Start</c> throws
    /// <c>Win32Exception: No such file or directory</c>, which failed the TEARDOWN of all 26 tests in
    /// this class while every test body passed. Found by CI, which is the only place this class runs
    /// on Linux — the same split as `a host platform in a sentence`.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        foreach (var temp in _temps)
        {
            Unlock(temp);
        }

        foreach (var temp in _temps)
        {
            TryDelete(temp);
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// The second, independent guard. The test above keeps the review tree under its own root, so it
    /// would stay green even if the prefix were changed back to the round one — it proves the ROOT
    /// and nothing else. This one puts a review tree in the WORST place, the gate's own storage root,
    /// and shows the prefix alone is enough: <c>ListOursAsync</c> matches on it, and so does the
    /// <c>Directory.Delete</c> glob that no lock can stop.
    /// </summary>
    [Fact]
    public async Task AReviewTreeInTheGatesOwnStorageRoot_IsSparedByItsPrefix()
    {
        var made = await new ReviewWorktrees(_launcher, new GitHistory(_launcher), _roundStorage)
            .PrepareAsync(7, Place(_sha), TestContext.Current.CancellationToken);
        made.Reason.Should().BeEmpty();

        var gate = new WorktreeManager(_launcher, _roundStorage);
        var lease = await gate.AddAsync(_repo, _sha, "s1", round: 1);
        await OrphanedAsync(lease.Path);

        await gate.PruneOursAsync(_repo);

        Directory.Exists(lease.Path).Should().BeFalse("the gate must still clear its own");
        Directory.Exists(made.Path).Should().BeTrue(
            "a review tree is spared by its prefix even when it shares the gate's root");
    }

    [Fact]
    public async Task AHalfMadeTreeSomebodyEdited_IsRefusedByName()
    {
        var path = await HalfMade();
        await File.WriteAllTextAsync(
            Path.Combine(path, "notes-i-was-writing.md"), "mine", TestContext.Current.CancellationToken);
        Age(path);

        var refused = await Trees().PrepareAsync(7, Place(_sha), TestContext.Current.CancellationToken);

        refused.Reason.Should().Be(ReviewTreeReason.IncompleteAndDirty);
        refused.Path.Should().Be(path, "it is named precisely so it can be looked at by hand");
        Directory.Exists(path).Should().BeTrue("work nobody has looked at is never deleted to make room");
        File.Exists(Path.Combine(path, "notes-i-was-writing.md")).Should().BeTrue();
    }

    // ---------------------------------------------------------------------------------------
    // The row's coordinates, refused before any process.
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task AShaThatIsNotOne_NeverReachesGit()
    {
        var watching = new Watching(_launcher);
        var refused = await new ReviewWorktrees(watching, new GitHistory(watching), _root).PrepareAsync(
            7, new TreePlace(_repo, "--upload-pack=touch"), TestContext.Current.CancellationToken);

        refused.Reason.Should().Be(ReviewTreeReason.CommitUnreachable);
        watching.Ran.Should().BeEmpty("a value that could be an option must never start a process");
    }

    // ---------------------------------------------------------------------------------------

    private ReviewWorktrees Trees() => new(_launcher, new GitHistory(_launcher), _root);

    private TreePlace Place(string sha) => new(_repo, sha);

    /// <summary>A directory where the tree would go, with no record beside it — what a crash leaves.</summary>
    private async Task<string> HalfMade(bool old = true)
    {
        var made = await Trees().PrepareAsync(7, Place(_sha), TestContext.Current.CancellationToken);
        File.Delete(Path.Combine(_root, $"{Path.GetFileName(made.Path)}.json"));
        if (old)
        {
            Age(made.Path);
        }

        return made.Path;
    }

    /// <summary>Makes a directory look untouched for long enough that its maker is presumed dead.</summary>
    private static void Age(string path) =>
        Directory.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-2));

    private async Task<string> ShaOf(string repo, string rev)
    {
        var result = await Run(repo, "rev-parse", rev);
        result.ExitCode.Should().Be(0);

        return result.StdOut.Trim();
    }

    private string Temp(string prefix)
    {
        var path = CoaiMcp.Tests.TempDir.For(prefix).Path;
        _temps.Add(path);

        return path;
    }

    /// <summary>
    /// Makes a round tree what a KILLED session leaves: its owner marker now names a server that is
    /// gone (this pid with another start time — what a reused number looks like). A tree whose owner
    /// is alive is no longer swept at all (S2 of research/PLAN_a_failed_round_can_be_retried.md), so the
    /// "prune ran and did its job" half of these tests needs a tree that is genuinely an orphan.
    /// </summary>
    private static Task OrphanedAsync(string treePath) =>
        File.WriteAllTextAsync(
            treePath + ".owner",
            $$"""{"Pid":{{Environment.ProcessId}},"StartedUtc":"2001-01-01T00:00:00Z"}""");

    private Task<ProcessResult> Run(string cwd, params string[] args) =>
        _launcher.RunAsync(new ProcessRequest(
            "git",
            ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args],
            cwd));

    private async Task Git(string cwd, params string[] args)
    {
        var result = await Run(cwd, args);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)} must succeed: {result.StdErr}");
    }

    /// <summary>
    /// Unlocks every review tree under a root so the fixture can delete it.
    /// </summary>
    /// <remarks>
    /// The repository must still be there: a process started with a working directory that does not
    /// exist throws on Linux and is tolerated on Windows, so the guard is what keeps this class's
    /// teardown the same on both. The launch is wrapped because a best-effort unlock during teardown
    /// must never become the reason a test is reported as failing.
    /// </remarks>
    private void Unlock(string dir)
    {
        if (!Directory.Exists(dir) || !Directory.Exists(_repo))
        {
            return;
        }

        foreach (var tree in Directory.GetDirectories(dir, "coai-review-*"))
        {
            try
            {
                _launcher.RunAsync(new ProcessRequest("git", ["worktree", "unlock", tree], _repo))
                    .GetAwaiter().GetResult();
            }
            catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception)
            {
                // Teardown is not an assertion. Whatever could not be unlocked is deleted anyway.
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException) { /* a straggling handle on a temp dir is not a test failure */ }
        catch (UnauthorizedAccessException) { /* read-only .git files on Windows */ }
    }

    /// <summary>Real git, and a note of everything it was asked — for proving a call did NOT happen.</summary>
    private sealed class Watching(IProcessLauncher real) : IProcessLauncher
    {
        public List<string> Ran { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Ran.Add($"{request.Executable} {string.Join(' ', request.Arguments)}");

            return real.RunAsync(request, ct);
        }
    }
}
