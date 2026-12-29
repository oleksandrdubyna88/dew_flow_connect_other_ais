using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The sanitised snapshot's copy contracts (D6 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>, S1): what is left
/// out, what refuses, what is listed unavailable, the ceilings, and the live tree's two modes — against REAL git
/// in temp repositories, because every rule here is about what git lists and what the disk holds.
/// </summary>
public sealed class ReviewSnapshotTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _repo = null!;
    private TempDir _scratch = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-snap-repo-");
        _scratch = TempDir.For("coai-answers-snap-");
    }

    public async ValueTask DisposeAsync()
    {
        _scratch.Dispose();
        await _repo.DisposeAsync();
    }

    private SnapshotSource.Pinned Pinned => new(_repo.Path);

    private SnapshotSource.Live Live => new(_repo.Path);

    private Task<ReviewSnapshot> MadeAsync(SnapshotSource source, SnapshotOptions? options = null) =>
        SnapshotTestKit.MadeAsync(SnapshotTestKit.Snapshots(_launcher, options), source, _scratch);

    private Task<string> RefusedAsync(SnapshotSource source, SnapshotOptions? options = null) =>
        SnapshotTestKit.RefusedAsync(SnapshotTestKit.Snapshots(_launcher, options), source, _scratch);

    private async Task WriteAsync(string relative, string text)
    {
        var full = Path.Combine(_repo.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, text);
    }

    /// <summary>A blob in the object store, for an index entry written by hand.</summary>
    private async Task<string> BlobAsync(string text)
    {
        var made = await _launcher.RunAsync(new ProcessRequest("git", ["hash-object", "-w", "--stdin"], _repo.Path) { StdIn = text });
        made.ExitCode.Should().Be(0, made.StdErr);

        return made.StdOut.Trim();
    }

    /// <summary>Commits the index AS IT IS — <c>TempGitRepo.CommitAsync</c> adds <c>-A</c> first, which drops a hand-written entry with no file behind it.</summary>
    private Task CommitTheIndexAsync(string message) =>
        _repo.GitAsync("-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-m", message);

    // ---------------------------------------------------------------------------------------
    // Exclusions
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task TheExcludedNames_AreAbsentAtEveryDepth_AndNamedInTheManifest()
    {
        await WriteAsync(".vibe/hooks.toml", "hook");
        await WriteAsync("nested/deep/.vibe/config.toml", "hook");
        await WriteAsync(".agents/skills/one.md", "skill");
        await WriteAsync("x/.agents/skills/two.md", "skill");
        await WriteAsync(".agents/PROJECT.md", "kept: not a skill");
        await WriteAsync(".kimi-code/config.toml", "kimi");
        await WriteAsync("AGENTS.md", "orders");
        await WriteAsync("sub/dir/agents.md", "orders");
        await WriteAsync("keep.txt", "kept");
        await _repo.CommitAsync("the tree under review");

        using var snapshot = await MadeAsync(Pinned);

        foreach (var gone in new[] { ".vibe/hooks.toml", "nested/deep/.vibe/config.toml", ".agents/skills/one.md", "x/.agents/skills/two.md", ".kimi-code/config.toml", "AGENTS.md", "sub/dir/agents.md", ".git" })
        {
            SnapshotTestKit.Has(snapshot, gone).Should().BeFalse($"{gone} is excluded at every depth");
        }

        SnapshotTestKit.TextAt(snapshot, "keep.txt").Should().Be("kept");
        SnapshotTestKit.TextAt(snapshot, ".agents/PROJECT.md").Should().Be("kept: not a skill", "only .agents/skills is excluded, not .agents");
        snapshot.Manifest.Excluded.Should().BeEquivalentTo(
            [".vibe/hooks.toml", "nested/deep/.vibe/config.toml", ".agents/skills/one.md", "x/.agents/skills/two.md", ".kimi-code/config.toml", "AGENTS.md", "sub/dir/agents.md"],
            "an excluded path is named, never silently lost");
        snapshot.Manifest.Files.Should().BeEquivalentTo(["keep.txt", ".agents/PROJECT.md"]);
    }

    [Fact]
    public async Task TheExcludedNames_AreMatchedByTheDestinationsCaseRule()
    {
        await WriteAsync("nested/Agents.MD", "orders in another case");
        await WriteAsync(".Vibe/x.toml", "hook in another case");
        await WriteAsync("keep.txt", "kept");
        await _repo.CommitAsync("case");

        using var snapshot = await MadeAsync(Pinned);

        var folded = snapshot.Manifest.CaseInsensitive;
        SnapshotTestKit.Has(snapshot, "nested/Agents.MD").Should().Be(!folded, "the exclusion matches as the destination filesystem compares names");
        SnapshotTestKit.Has(snapshot, ".Vibe/x.toml").Should().Be(!folded);
        folded.Should().Be(OperatingSystem.IsWindows() || DestinationCase.Probe(_scratch) == StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------------------------------
    // Links, collisions, escapes
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task ACommittedSymlink_RefusesNamingThePath()
    {
        await WriteAsync("keep.txt", "kept");
        var blob = await BlobAsync("keep.txt");
        // A 120000 entry written by hand, so the rule is tested on a machine whose git cannot make a link.
        await _repo.GitAsync("update-index", "--add", "--cacheinfo", $"120000,{blob},linked");
        await CommitTheIndexAsync("a link");

        var reason = await RefusedAsync(Pinned);

        reason.Should().Contain("linked").And.ContainEquivalentOf("link");
        SnapshotTestKit.NothingPublishedUnder(_scratch);
    }

    /// <summary>A junction on Windows, a directory symlink elsewhere — the link nobody needs privilege for.</summary>
    [Fact]
    public async Task ADirectoryLinkInTheSource_RefusesNamingThePath_AndNeverFollowsIt()
    {
        await WriteAsync("keep.txt", "kept");
        await _repo.CommitAsync("base");
        using var outside = TempDir.For("coai-snap-outside-");
        await File.WriteAllTextAsync(outside.At("marker.txt"), "OUTSIDE");
        await DirectoryLink.MakeAsync(_launcher, Path.Combine(_repo.Path, "jdir"), outside);

        var reason = await RefusedAsync(Live);

        reason.Should().Contain("jdir");
        SnapshotTestKit.NothingPublishedUnder(_scratch);
        DirectoryLink.Remove(Path.Combine(_repo.Path, "jdir"));
        File.Exists(outside.At("marker.txt")).Should().BeTrue("nothing walked through the link");
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("a/../../escape.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/windows/escape.txt")]
    [InlineData("a//b.txt")]
    public void APathThatWouldLeaveTheRoot_RefusesBeforeAnythingIsCopied(string path)
    {
        var planned = SnapshotPlanner.Plan(
            _repo.Path, _scratch.At("dest"), [new SnapshotEntry(path, EntryKind.File)], [], SnapshotOptions.Default, live: false, StringComparison.Ordinal);

        planned.Should().BeOfType<Planning.Refused>().Which.Reason.Should().Contain(path);
        Directory.Exists(_scratch.At("dest")).Should().BeFalse();
    }

    // ---------------------------------------------------------------------------------------
    // The live tree
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task TheLiveTree_CopiesUntrackedNotIgnored_CurrentBytes_AndOmitsDeleted()
    {
        await WriteAsync(".gitignore", "ignored.txt\nbuild/\n");
        await WriteAsync("a.txt", "committed");
        await WriteAsync("b.txt", "to be deleted");
        await _repo.CommitAsync("base");
        await WriteAsync("a.txt", "modified, not staged");
        File.Delete(Path.Combine(_repo.Path, "b.txt"));
        await WriteAsync("untracked.txt", "new");
        await WriteAsync("dir/untracked2.txt", "new in a dir");
        await WriteAsync("ignored.txt", "ignored");
        await WriteAsync("build/out.bin", "ignored dir");

        using var snapshot = await MadeAsync(Live);

        SnapshotTestKit.TextAt(snapshot, "a.txt").Should().Be("modified, not staged", "the live bytes, not HEAD's");
        SnapshotTestKit.Has(snapshot, "b.txt").Should().BeFalse("a deleted path is absent");
        SnapshotTestKit.TextAt(snapshot, "untracked.txt").Should().Be("new");
        SnapshotTestKit.TextAt(snapshot, "dir/untracked2.txt").Should().Be("new in a dir");
        SnapshotTestKit.Has(snapshot, "ignored.txt").Should().BeFalse();
        SnapshotTestKit.Has(snapshot, "build/out.bin").Should().BeFalse();
        snapshot.Manifest.Files.Should().BeEquivalentTo([".gitignore", "a.txt", "untracked.txt", "dir/untracked2.txt"]);
    }

    /// <summary>
    /// A file another process holds open for WRITING (a log, a database, an editor) is copied, not refused: Windows
    /// enforces share modes, and the copy opened its source with <c>FileShare.Read</c> — a sharing violation that refused
    /// the whole live snapshot for as long as the handle stayed open (CodeRabbit on #785). The stamps before and after
    /// the copy, and the inventory check, are what notice a file that changes.
    /// </summary>
    [Fact]
    public async Task AFileHeldOpenForWritingByAnother_IsCopied_NotRefused()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "share modes are enforced on Windows only");
        await WriteAsync("app.log", "a line");
        await _repo.CommitAsync("one");
        await using var writer = new FileStream(Path.Combine(_repo.Path, "app.log"), FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);

        var snapshot = await MadeAsync(Live);

        (await File.ReadAllTextAsync(Path.Combine(snapshot.Root, "app.log"), TestContext.Current.CancellationToken)).Should().Be("a line");
    }
}
