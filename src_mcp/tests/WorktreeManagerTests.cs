using Xunit;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// Real git, temp repositories — the lifecycle rules are exactly the ones that only show up
/// against the real tool.
/// </summary>
public sealed class WorktreeManagerTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly List<string> _temps = [];
    private string _repo = string.Empty;
    private string _storage = string.Empty;
    private WorktreeManager _manager = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = CoaiMcp.Tests.TempDir.For("coai-repo-").Path;
        _storage = CoaiMcp.Tests.TempDir.For("coai-wt-storage-").Path;
        _manager = new WorktreeManager(_launcher, _storage);
        await Git(_repo, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "v1");
        await Git(_repo, "add", ".");
        await Git(_repo, "commit", "-m", "v1");
    }

    public ValueTask DisposeAsync()
    {
        TryDelete(_repo);
        TryDelete(_storage);
        foreach (var temp in _temps)
        {
            TryDelete(temp);
        }

        return ValueTask.CompletedTask;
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

    private async Task Git(string cwd, params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git",
            ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args],
            cwd));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)} must succeed: {result.StdErr}");
    }

    [Fact]
    public async Task RoundWorktree_IsPinnedToTheShaResolvedAtRoundStart()
    {
        var sha = await _manager.ResolveShaAsync(_repo, "main");
        await using var lease = await _manager.AddAsync(_repo, sha, "s1", round: 1);

        // The branch moves mid-round — the main AI keeps editing. The worktree must not.
        await File.WriteAllTextAsync(Path.Combine(_repo, "a.txt"), "v2", TestContext.Current.CancellationToken);
        await Git(_repo, "add", ".");
        await Git(_repo, "commit", "-m", "v2");

        (await File.ReadAllTextAsync(Path.Combine(lease.Path, "a.txt"), TestContext.Current.CancellationToken)).Should().Be("v1");
    }

    [Fact]
    public async Task HumanWorktree_IsNeverRemoved()
    {
        var humanPath = Path.Combine(CoaiMcp.Tests.TempDir.For("human-wt-").Path, "mine");
        // testsToDelete-exempt: raw-worktree — inside `human-wt-`, this test's own temp folder under the run folder
        await Git(_repo, "worktree", "add", "--detach", humanPath);

        await _manager.PruneOursAsync(_repo);

        Directory.Exists(humanPath).Should().BeTrue("pruning must never touch a worktree it did not create");
        await Git(_repo, "worktree", "remove", "--force", humanPath);
    }

    /// <summary>
    /// The family's rules are a submodule, and git does not populate submodules in a linked
    /// worktree — so every conventions pass was judging diffs against an empty directory where
    /// 26 rule files were supposed to be.
    /// </summary>
    [Fact]
    public async Task RoundWorktree_CarriesTheSubmodulePinnedByTheReviewedCommit()
    {
        await AddSubmoduleAsync("rules", "v1");
        var sha = await _manager.ResolveShaAsync(_repo, "main");
        // The parent's own copy moves on. The worktree must show the commit under review, not this.
        await MoveSubmoduleTipAsync("rules", "v2");

        await using var lease = await _manager.AddAsync(_repo, sha, "s1", round: 1);

        var file = Path.Combine(lease.Path, "rules", "rules.md");
        File.Exists(file).Should().BeTrue("the reviewers read the rules out of the round's worktree");
        (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken))
            .Should().Be("v1", "a round is judged against the rules as of its own commit");
    }

    /// <summary>
    /// A round must not depend on the network to know the project's rules: the parent checkout
    /// already holds every object the pinned commit needs.
    /// </summary>
    [Fact]
    public async Task TheSubmoduleIsClonedFromTheParentCheckout_NotFromItsRemote()
    {
        var upstream = await AddSubmoduleAsync("rules", "v1");
        var sha = await _manager.ResolveShaAsync(_repo, "main");

        await using var lease = await _manager.AddAsync(_repo, sha, "s1", round: 1);

        var origin = await GitOut(Path.Combine(lease.Path, "rules"), "remote", "get-url", "origin");
        origin.Trim().Should().NotBe(upstream.Replace('\\', '/'), "the remote is what we are avoiding");
        origin.Trim().Should().Be(Path.GetFullPath(Path.Combine(_repo, "rules")).Replace('\\', '/'));
    }

    /// <summary>
    /// The source is a clone source with <c>protocol.file.allow</c> lifted, so "inside the checkout"
    /// has to survive a junction — text normalisation cannot see one.
    /// </summary>
    [Fact]
    public async Task ASourceReachedThroughALink_IsNotClonedFrom()
    {
        var outside = await AddSubmoduleAsync("real", "secret");
        await File.WriteAllTextAsync(
            Path.Combine(_repo, ".gitmodules"),
            "[submodule \"linked\"]\n\tpath = linked\n\turl = https://example.invalid/x.git\n");
        await Git(_repo, "add", ".gitmodules");
        await Git(_repo, "commit", "-m", "declare a mount whose path is a link");
        if (!TryLink(Path.Combine(_repo, "linked"), outside))
        {
            Assert.Skip("this machine cannot create a directory link without elevation");
        }

        var sha = await _manager.ResolveShaAsync(_repo, "main");
        await using var lease = await _manager.AddAsync(_repo, sha, "s1", round: 1);

        File.Exists(Path.Combine(lease.Path, "linked", "rules.md"))
            .Should().BeFalse("a link is not a path inside the checkout, whatever it spells");
    }

    /// <summary>
    /// A file held open inside the tree (a reviewer's child, a scanner) made removal throw from the
    /// round's <c>await using</c> — and that exception replaced the finished round's verdict with
    /// <c>{"error":"git worktree remove: …"}</c>. Giving a tree back must never throw.
    /// </summary>
    [Fact]
    public async Task ATreeHeldOpen_IsNeverAnErrorWhenItIsGivenBack()
    {
        var sha = await _manager.ResolveShaAsync(_repo, "main");
        var lease = await _manager.AddAsync(_repo, sha, "held", round: 1);
        var held = Held.Inside(lease.Path, _storage);

        var giveBack = async () => await lease.DisposeAsync();

        await giveBack.Should().NotThrowAsync("a tree that will not go is the next sweep's job, never the round's error");
        held.Dispose();
        await _manager.PruneOursAsync(_repo);
        Directory.GetDirectories(_storage).Should().BeEmpty("once let go, the next sweep removes it — moved-aside trash included");
    }

    /// <summary>
    /// Every Claude window runs its own server on one data directory, and <c>open</c>'s sweep used to
    /// remove EVERY round tree by prefix — including a running round's, in another window.
    /// </summary>
    [Fact]
    public async Task OpenInOneServer_LeavesAnotherServersLiveTree()
    {
        var sha = await _manager.ResolveShaAsync(_repo, "main");
        await using var running = await _manager.AddAsync(_repo, sha, "other-window", round: 1);
        var anotherServer = new WorktreeManager(_launcher, _storage);

        await anotherServer.PruneOursAsync(_repo);

        Directory.Exists(running.Path).Should().BeTrue("its owner is alive, so it is not anybody's to sweep");
        File.Exists(Path.Combine(running.Path, "a.txt")).Should().BeTrue();
    }

    /// <summary>
    /// A tracked path that takes the tree past Windows' 259 units checks out, reads clean and is given
    /// back by GIT — not by the .NET delete that follows it as a last resort. The symptom this guards:
    /// <c>review_code</c> failed with "Could not reset index file to revision 'HEAD'", which names the
    /// index while the real fault was the working-tree file's path.
    /// </summary>
    /// <remarks>
    /// The control makes the FIXTURE independent of the runner's own config: a machine with a
    /// system-wide <c>core.longpaths</c> would pass the rest with or without the fix, so the test first
    /// proves, with the flag set false on that one command, that this commit cannot be checked out
    /// without it. The recorded requests then prove the product asked for the flag on EVERY call.
    /// </remarks>
    [Fact]
    public async Task ARoundTreeChecksOutAPathLongerThanWindowsAllows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), DeepCommit.WindowsOnly);
        var relative = DeepCommit.Relative(_storage);
        var sha = await DeepCommit.CommitAsync(_launcher, _repo, relative);
        await TheFixtureNeedsTheFlag(sha);
        var recording = new ExitRecordingLauncher(_launcher);
        var manager = new WorktreeManager(recording, _storage);

        string treePath;
        await using (var lease = await manager.AddAsync(_repo, sha, "s1", round: 1))
        {
            treePath = lease.Path;
            var file = Path.Combine(treePath, relative.Replace('/', '\\'));
            file.Length.Should().BeGreaterThan(WindowsPathLimits.FileUnits, "the fixture is only worth something past the limit");
            File.Exists(file).Should().BeTrue("the tree must hold the file git was asked to check out");
            (await StatusOf(treePath)).Should().BeEmpty("a clean tree must not read as dirty (git status on a long path)");
        }

        Directory.Exists(treePath).Should().BeFalse("the lease gives the tree back");
        recording.Calls.Should().NotBeEmpty();
        recording.Calls.Should().OnlyContain(
            call => call.Request.Arguments.Take(2).SequenceEqual(new[] { "-c", "core.longpaths=true" }),
            "every git call that makes, inspects or removes the tree asks for long paths");
        var removal = recording.Calls.Single(call => call.Request.Arguments.Contains("remove"));
        removal.Result.ExitCode.Should().Be(0, $"git itself removes the tree: {removal.Result.StdErr}");
    }

    /// <summary>git without long paths cannot check this commit out — so a pass above is the flag's doing.</summary>
    private async Task TheFixtureNeedsTheFlag(string sha)
    {
        var control = Path.Combine(_storage, "wt-control-longpaths");
        var refused = await _launcher.RunAsync(
            new ProcessRequest(
                "git",
                // testsToDelete-exempt: raw-worktree — inside `_storage`, this test's own temp folder under the run folder
                ["-c", "core.longpaths=false", "worktree", "add", "--detach", control, sha],
                _repo),
            TestContext.Current.CancellationToken);

        refused.ExitCode.Should().NotBe(0, "the control is a commit this git cannot check out without the flag");
        refused.StdErr.Should().Contain("Filename too long", "for the reason under test, not for another");
    }

    /// <summary>The tree's own status, asked WITH long paths — the question a clean tree must answer empty.</summary>
    private async Task<string> StatusOf(string tree)
    {
        var status = await _launcher.RunAsync(
            new ProcessRequest("git", ["-c", "core.longpaths=true", "status", "--porcelain"], tree),
            TestContext.Current.CancellationToken);
        status.ExitCode.Should().Be(0, status.StdErr);

        return status.StdOut.Trim();
    }

    /// <summary>
    /// Something inside a directory that cannot be deleted, on every platform: a file held open on
    /// Windows, a read-only subdirectory elsewhere — so the paths that exist for a held tree are run
    /// on the CI machines too, not only on a developer's.
    /// </summary>
    private sealed class Held : IDisposable
    {
        private readonly FileStream? _open;
        private readonly string _root = string.Empty;

        private Held(FileStream open) => _open = open;

        private Held(string root) => _root = root;

        /// <param name="root">
        /// Where to look for it again on release: a tree that could not be deleted is MOVED aside, so
        /// the locked directory is no longer at the path it was made at.
        /// </param>
        public static Held Inside(string directory, string root)
        {
            var inner = Directory.CreateDirectory(Path.Combine(directory, "held")).FullName;
            var file = Path.Combine(inner, "held.txt");
            File.WriteAllText(file, "x");
            if (OperatingSystem.IsWindows())
            {
                return new Held(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None));
            }

            File.SetUnixFileMode(inner, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            return new Held(root);
        }

        public void Dispose()
        {
            _open?.Dispose();
            if (_root.Length == 0 || OperatingSystem.IsWindows())
            {
                return;
            }

            foreach (var locked in Directory.GetDirectories(_root, "held", SearchOption.AllDirectories))
            {
                File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }

    private static bool TryLink(string link, string target)
    {
        try
        {
            Directory.CreateSymbolicLink(link, target);

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>An upstream repository, added to <c>_repo</c> as a submodule at <paramref name="path"/>.</summary>
    private async Task<string> AddSubmoduleAsync(string path, string content)
    {
        var upstream = CoaiMcp.Tests.TempDir.For("coai-sub-").Path;
        _temps.Add(upstream);
        await Git(upstream, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(upstream, "rules.md"), content);
        await Git(upstream, "add", ".");
        await Git(upstream, "commit", "-m", "the rules");
        await Git(_repo, "-c", "protocol.file.allow=always", "submodule", "add", upstream.Replace('\\', '/'), path);
        await Git(_repo, "commit", "-m", "mount the rules");

        return upstream;
    }

    /// <summary>Moves the parent's WORKING copy of the submodule ahead of the pin it records.</summary>
    private async Task MoveSubmoduleTipAsync(string path, string content)
    {
        var inside = Path.Combine(_repo, path);
        await File.WriteAllTextAsync(Path.Combine(inside, "rules.md"), content);
        await Git(inside, "add", ".");
        await Git(inside, "commit", "-m", "the rules, later");
    }

    private async Task<string> GitOut(string cwd, params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", args, cwd));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)} must succeed: {result.StdErr}");

        return result.StdOut;
    }
}
