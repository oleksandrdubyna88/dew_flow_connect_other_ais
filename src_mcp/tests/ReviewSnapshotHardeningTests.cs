using System.Diagnostics;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the independent review of S1 found (2026-10-12), each pinned before it was fixed: a name Windows would
/// normalise INTO an excluded one, a directory that becomes a link between the plan and the copy, an untracked nested
/// repository, and the manifest's lookup and equality.
/// </summary>
public sealed class ReviewSnapshotHardeningTests : IAsyncLifetime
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

    private async Task WriteAsync(string relative, string text)
    {
        var full = Path.Combine(_repo.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, text);
    }

    private async Task<string> BlobAsync(string text)
    {
        var made = await _launcher.RunAsync(new ProcessRequest("git", ["hash-object", "-w", "--stdin"], _repo.Path) { StdIn = text });
        made.ExitCode.Should().Be(0, made.StdErr);

        return made.StdOut.Trim();
    }

    private Task CommitTheIndexAsync(string message) =>
        _repo.GitAsync("-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-m", message);

    private static void LinkNow(string link, string target) => SnapshotTestKit.LinkNow(link, target);

    /// <summary>
    /// The end-to-end shape of the bypass: the index names <c>.vibe./config.toml</c> (admitted with
    /// <c>core.protectNTFS=false</c>, as a repository prepared on another OS carries it), the disk holds
    /// <c>.vibe/config.toml</c>, and a Windows copy of the former lands as the latter — inside the snapshot, under the
    /// excluded name.
    /// </summary>
    [Fact]
    public async Task ATrackedNameWindowsWouldFoldIntoAnExcludedOne_IsRefused_NeverCopiedUnderTheExclusion()
    {
        await WriteAsync(".vibe/config.toml", "a hook the branch wrote");
        await WriteAsync("keep.txt", "kept");
        var blob = await BlobAsync("a hook the branch wrote");
        await _repo.GitAsync("add", "keep.txt");
        await _repo.GitAsync("-c", "core.protectNTFS=false", "update-index", "--add", "--cacheinfo", $"100644,{blob},.vibe./config.toml");
        await CommitTheIndexAsync("a normalising name");

        var reason = await SnapshotTestKit.RefusedAsync(SnapshotTestKit.Snapshots(_launcher), new SnapshotSource.Pinned(_repo.Path), _scratch);

        reason.Should().Contain(".vibe.");
        SnapshotTestKit.NothingPublishedUnder(_scratch);
    }

    // ---------------------------------------------------------------------------------------
    // Finding 3a — a link that appears between the plan and the copy
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task ADirectoryThatBecomesALinkBetweenThePlanAndTheCopy_IsRefused_AndNoOutsideBytesLand()
    {
        await WriteAsync("dir/x.txt", "inside!!");
        await _repo.CommitAsync("base");
        using var outside = TempDir.For("coai-snap-outside-");
        // The same length and the same last-write time as the planned file, so the stamp check alone cannot see the swap.
        await File.WriteAllTextAsync(outside.At("x.txt"), "OUTSIDE!");
        File.SetLastWriteTimeUtc(outside.At("x.txt"), File.GetLastWriteTimeUtc(Path.Combine(_repo.Path, "dir", "x.txt")));
        var dir = Path.Combine(_repo.Path, "dir");
        var options = SnapshotOptions.Default with
        {
            BeforeCopyOf = (attempt, path) =>
            {
                if (attempt == 1 && path == "dir/x.txt")
                {
                    Directory.Delete(dir, recursive: true);
                    LinkNow(dir, outside);
                }
            },
        };
        try
        {
            var reason = await SnapshotTestKit.RefusedAsync(SnapshotTestKit.Snapshots(_launcher, options), new SnapshotSource.Pinned(_repo.Path), _scratch);

            reason.Should().Contain("dir");
            SnapshotTestKit.NothingPublishedUnder(_scratch);
        }
        finally
        {
            DirectoryLink.Remove(dir);
        }

        File.ReadAllText(outside.At("x.txt")).Should().Be("OUTSIDE!", "nothing touched the target");
    }
}
