using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The aggregate cap (D6, plan gate 2026-10-12): the process counts the bytes its live snapshots hold, and a new one is
/// refused — with both numbers — past a ceiling or when the temp volume's free space would fall under a floor; a
/// finished snapshot gives its bytes back. The volume reader is a fake, so the floor is tested on any machine.
/// </summary>
public sealed class SnapshotBudgetTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _repo = null!;
    private TempDir _scratch = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-snap-repo-");
        _scratch = TempDir.For("coai-answers-snap-");
        await _repo.WriteAsync("hundred.txt", new string('h', 100));
        await _repo.CommitAsync("a hundred bytes");
    }

    public async ValueTask DisposeAsync()
    {
        _scratch.Dispose();
        await _repo.DisposeAsync();
    }

    private SnapshotSource.Pinned Pinned => new(_repo.Path);

    [Fact]
    public async Task AFinishedSnapshot_GivesItsBytesBack()
    {
        var budget = new SnapshotBudget(ceilingBytes: 150, freeFloorBytes: 0, static _ => long.MaxValue / 2);
        var snapshots = SnapshotTestKit.Snapshots(_launcher, budget: budget);
        var first = await SnapshotTestKit.MadeAsync(snapshots, Pinned, _scratch);
        first.Dispose();
        budget.Held.Should().Be(0);
        budget.Count.Should().Be(0);

        using var second = await SnapshotTestKit.MadeAsync(snapshots, Pinned, _scratch);

        budget.Held.Should().Be(100, "the room the first one took is free again");
    }
}
