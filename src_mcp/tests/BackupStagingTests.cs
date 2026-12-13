using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fix 4 of E1 (<c>research/PLAN_data_folder_backup.md</c>): the database snapshot of a run is staged in a folder of that run's own, so a late, abandoned worker can only
/// ever empty its own; a stale folder of another run goes only when that run's worker is known gone; and a run's own folder goes when the run ends.
/// </summary>
public sealed class BackupStagingTests
{
    private static string Marker(string folder) => Path.Combine(folder, "coai.db");

    private static readonly string Earlier = BackupIds.Next(DateTimeOffset.UtcNow.AddHours(-1), string.Empty);

    private static readonly string Now = BackupIds.Next(DateTimeOffset.UtcNow, string.Empty);

    [Fact]
    public void EachRunHasAStagingFolderOfItsOwn_BelowTheStagingRoot()
    {
        var layout = new BackupLayout("/data");

        layout.StagingOf(BackupKit.Id(1)).Should().NotBe(layout.StagingOf(BackupKit.Id(2)));
        layout.StagingOf(BackupKit.Id(1)).Should().StartWith(layout.Staging + Path.DirectorySeparatorChar);
    }

    [Fact]
    public void ALateWorkerThatPacksAgainEmptiesOnlyItsOwnStaging()
    {
        using var data = TempDir.For("bk-stg-");
        BackupKit.MakeDatabase(Path.Combine(data, "coai.db"), compressible: false);
        var layout = new BackupLayout(data);
        BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), layout.StagingOf(BackupKit.Id(1)));
        BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), layout.StagingOf(BackupKit.Id(2)));
        var newRunsFile = Path.Combine(layout.StagingOf(BackupKit.Id(2)), "in-use-by-the-new-run");
        File.WriteAllText(newRunsFile, "x");

        BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), layout.StagingOf(BackupKit.Id(1)));

        File.Exists(newRunsFile).Should().BeTrue("the new run's staging is untouched after the late worker emptied and rebuilt its own folder");
    }

    [Fact]
    public async Task ARunLeavesTheStagingOfAnEarlierRunWhoseWorkerIsNotKnownDead()
    {
        using var data = TempDir.For("bk-stg-");
        using var share = TempDir.For("bk-stg-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var layout = new BackupLayout(data);
        Directory.CreateDirectory(layout.StagingOf(Earlier));
        File.WriteAllText(Marker(layout.StagingOf(Earlier)), "still being written by a late worker");

        var result = await BackupKit.Work(settings, Now, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));

        result.Ok.Should().BeTrue(result.Sentence);
        File.ReadAllText(Marker(layout.StagingOf(Earlier))).Should().Be("still being written by a late worker");
    }

    [Fact]
    public async Task ARunRemovesTheStagingOfAnEarlierRunWhoseWorkerIsKnownDead()
    {
        using var data = TempDir.For("bk-stg-");
        using var share = TempDir.For("bk-stg-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var layout = new BackupLayout(data);
        Directory.CreateDirectory(layout.StagingOf(Earlier));
        File.WriteAllText(Marker(layout.StagingOf(Earlier)), "left by a dead worker");

        var result = await BackupKit.Work(settings, Now, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true));

        result.Ok.Should().BeTrue(result.Sentence);
        Directory.Exists(layout.StagingOf(Earlier)).Should().BeFalse();
    }

    [Fact]
    public async Task AStagingFolderOfARunWithNoRecordGoesOnlyAfterAWeek()
    {
        using var data = TempDir.For("bk-stg-");
        using var share = TempDir.For("bk-stg-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var layout = new BackupLayout(data);
        var old = BackupIds.Next(DateTimeOffset.UtcNow.AddDays(-8), string.Empty);
        Directory.CreateDirectory(layout.StagingOf(old));
        Directory.CreateDirectory(layout.StagingOf(Earlier));

        var result = await BackupKit.Work(settings, Now, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => false));

        result.Ok.Should().BeTrue(result.Sentence);
        Directory.Exists(layout.StagingOf(old)).Should().BeFalse("nobody has claimed it for a week");
        Directory.Exists(layout.StagingOf(Earlier)).Should().BeTrue("a recent run that nothing says is dead may still be writing");
    }

    [Fact]
    public async Task ARunsOwnStagingGoesWhenTheRunEnds()
    {
        using var data = TempDir.For("bk-stg-");
        using var share = TempDir.For("bk-stg-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        var result = await BackupKit.Work(settings, Earlier);

        result.Ok.Should().BeTrue(result.Sentence);
        Directory.Exists(new BackupLayout(data).StagingOf(Earlier)).Should().BeFalse();
    }
}
