using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A conversation keeps ONE snapshot path (D6 as amended 2026-10-12): a resumed Vibe session stays bound to the folder
/// it was created in — a read in a new <c>--workdir</c> was <c>tool_denied</c> — while the same path re-filled in place
/// was read afresh 3 of 3 (research/RESULTS_vibe_confinement.md §22, B/D/E). So the live tree is copied INTO the
/// existing root again before each turn, and a refused refresh leaves the previous snapshot whole.
/// </summary>
public sealed class ReviewSnapshotRefreshTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly SnapshotBudget _budget = SnapshotTestKit.RoomyBudget();
    private TempGitRepo _repo = null!;
    private TempDir _scratch = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-snap-repo-");
        _scratch = TempDir.For("coai-answers-snap-");
        await Write("kept.txt", "kept");
        await Write("changing.txt", "turn 1");
        await Write("going.txt", "present at turn 1");
        await _repo.CommitAsync("turn 1");
    }

    public async ValueTask DisposeAsync()
    {
        _scratch.Dispose();
        await _repo.DisposeAsync();
    }

    private SnapshotSource.Live Live => new(_repo.Path);

    private Task<ReviewSnapshot> MadeAsync(SnapshotOptions? options = null) =>
        SnapshotTestKit.MadeAsync(SnapshotTestKit.Snapshots(_launcher, options, _budget), Live, _scratch);

    private async Task Write(string relative, string text)
    {
        var full = Path.Combine(_repo.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, text);
    }

    private static async Task<SnapshotManifest> RefreshedAsync(ReviewSnapshot snapshot, SnapshotSource.Live source)
    {
        var outcome = await snapshot.RefreshAsync(source, TestContext.Current.CancellationToken);

        return outcome switch
        {
            SnapshotRefresh.Refreshed refreshed => refreshed.Manifest,
            SnapshotRefresh.Refused refused => throw new Xunit.Sdk.XunitException($"the refresh was refused: {refused.Reason}"),
            _ => throw new Xunit.Sdk.XunitException("the union is closed"),
        };
    }

    private static async Task<string> RefusedAsync(ReviewSnapshot snapshot, SnapshotSource.Live source)
    {
        var outcome = await snapshot.RefreshAsync(source, TestContext.Current.CancellationToken);

        return outcome.Should().BeOfType<SnapshotRefresh.Refused>("a refresh over a tree that cannot be copied refuses").Which.Reason;
    }

    [Fact]
    public async Task ARefresh_WritesNewAndChangedFiles_RemovesDeleted_AndKeepsTheRootPath()
    {
        using var snapshot = await MadeAsync();
        var root = snapshot.Root;
        await Write("changing.txt", "turn 2");
        await Write("new.txt", "arrived at turn 2");
        await Write("dir/new-deep.txt", "deep");
        File.Delete(Path.Combine(_repo.Path, "going.txt"));

        var manifest = await RefreshedAsync(snapshot, Live);

        snapshot.Root.Should().Be(root, "a resumed session is bound to the folder it was created in");
        SnapshotTestKit.TextAt(snapshot, "changing.txt").Should().Be("turn 2");
        SnapshotTestKit.TextAt(snapshot, "new.txt").Should().Be("arrived at turn 2");
        SnapshotTestKit.TextAt(snapshot, "dir/new-deep.txt").Should().Be("deep");
        SnapshotTestKit.TextAt(snapshot, "kept.txt").Should().Be("kept");
        SnapshotTestKit.Has(snapshot, "going.txt").Should().BeFalse("what the live tree no longer has is removed");
        snapshot.Manifest.Should().BeSameAs(manifest, "the manifest is replaced");
        manifest.Files.Should().BeEquivalentTo(["kept.txt", "changing.txt", "new.txt", "dir/new-deep.txt"]);
        Directory.GetDirectories(_scratch).Should().ContainSingle("the new tree was swapped in, and nothing was left beside the root");
    }

    /// <summary>
    /// R2: a snapshot is never made under a parent that is a link — a conversation's <c>&lt;id&gt;</c> folder redirected to
    /// somewhere else before <c>MakeAtAsync</c> runs is refused, and nothing is written where the link points.
    /// </summary>
    [Fact]
    public async Task MakeAt_UnderAParentThatIsALink_IsRefused_AndWritesNothingThere()
    {
        var elsewhere = Directory.CreateDirectory(_scratch.At("elsewhere")).FullName;
        var parent = _scratch.At("conversation");
        await DirectoryLink.MakeAsync(_launcher, parent, elsewhere);

        var made = await SnapshotTestKit.Snapshots(_launcher, null, _budget)
            .MakeAtAsync(Live, Path.Combine(parent, "tree"), TestContext.Current.CancellationToken);

        made.Should().BeOfType<SnapshotOutcome.Refused>().Which.Reason.Should().Contain("is a link");
        Directory.EnumerateFileSystemEntries(elsewhere).Should().BeEmpty("nothing is written through the link");
        DirectoryLink.Remove(parent);
    }
}
