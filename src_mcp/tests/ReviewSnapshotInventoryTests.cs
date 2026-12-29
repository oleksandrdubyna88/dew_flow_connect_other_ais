using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Snapshots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The whole inventory is checked, not only each file (D6 as amended by the plan gate, codex, 2026-10-12): per-file
/// stamps let a LIVE copy publish a mix of times — a file copied early stays unchanged while a later one changes before
/// its own copy, or a file is added or removed while the copy runs. After the last file the live listing and every
/// copied file's stamp are taken again; a path added, removed or changed anywhere since the copy began retries the whole
/// copy once, then refuses — a make publishes nothing, a refresh keeps the old snapshot whole.
/// </summary>
/// <remarks>
/// The seam fires on <c>z.txt</c>, the last TRACKED file git lists (<c>a.txt</c>, <c>b.txt</c> come before it), so
/// whatever the seam does to the early files happens AFTER their own copy passed its per-file check — which is exactly
/// the gap. The mutation repeats on the retry, so the second attempt refuses rather than settles.
/// </remarks>
public sealed class ReviewSnapshotInventoryTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly SnapshotBudget _budget = SnapshotTestKit.RoomyBudget();
    private readonly List<int> _attempts = [];
    private TempGitRepo _repo = null!;
    private TempDir _scratch = null!;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-snap-repo-");
        _scratch = TempDir.For("coai-answers-snap-");
        await Write("a.txt", "a, copied first");
        await Write("b.txt", "b, copied second");
        await Write("z.txt", "z, copied last");
        await _repo.CommitAsync("three files");
    }

    public async ValueTask DisposeAsync()
    {
        _scratch.Dispose();
        await _repo.DisposeAsync();
    }

    private SnapshotSource.Live Live => new(_repo.Path);

    private string At(string relative) => Path.Combine(_repo.Path, relative);

    private async Task Write(string relative, string text) => await File.WriteAllTextAsync(At(relative), text);

    /// <summary>The seam: on <paramref name="trigger"/>'s copy (the last tracked file by default), <paramref name="mutate"/> the tree — every attempt, unless gated by the switch file.</summary>
    private SnapshotOptions Mutating(Action<int> mutate, bool onlyWhenSwitched = false, string trigger = "z.txt") =>
        SnapshotOptions.Default with
        {
            BeforeCopyOf = (attempt, path) =>
            {
                if (path != trigger || (onlyWhenSwitched && !File.Exists(At("switch"))))
                {
                    return;
                }

                _attempts.Add(attempt);
                mutate(attempt);
            },
        };

    private Task<string> RefusedMakeAsync(SnapshotOptions options) =>
        SnapshotTestKit.RefusedAsync(SnapshotTestKit.Snapshots(_launcher, options, _budget), Live, _scratch);

    // ---------------------------------------------------------------------------------------
    // MakeAsync, live tree
    // ---------------------------------------------------------------------------------------

    [Fact]
    public async Task AFileChangedAfterItsOwnCopy_ButBeforeTheCopyEnds_RetriesOnce_ThenRefusesTheMake()
    {
        var reason = await RefusedMakeAsync(Mutating(attempt => File.AppendAllText(At("a.txt"), $" +{attempt}")));

        reason.Should().Contain("a.txt", "the early file is what moved");
        _attempts.Should().Equal([1, 2], "one retry, then the refusal");
        SnapshotTestKit.NothingPublishedUnder(_scratch);
    }
}
