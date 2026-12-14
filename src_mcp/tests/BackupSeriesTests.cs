using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4.T3 of <c>research/PLAN_data_folder_backup.md</c> — what a person's press makes (D3): a home with a marker and the local identity, never on the same disk
/// without a word to that effect, never over another series; and adopting a series that is already in a home. None of them copies a byte of data.
/// </summary>
public sealed class BackupSeriesTests
{
    private static Task<BackupSeriesAnswer> Start(BackupSettings settings, bool allowSame, BackupFolderSeams? seams = null) =>
        BackupSeries.StartNewAsync(settings, new BackupLayout(settings.DataDir), allowSame, seams ?? BackupKit.Seams(), TimeProvider.System, CancellationToken.None);

    private static Task<BackupSeriesAnswer> Adopt(BackupSettings settings, BackupFolderSeams? seams = null) =>
        BackupSeries.AdoptAsync(settings, new BackupLayout(settings.DataDir), seams ?? BackupKit.Seams(), TimeProvider.System, CancellationToken.None);

    [Fact]
    public async Task StartingASeriesMakesTheHomeTheMarkerAndTheIdentity_AndCopiesNoData()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);

        var answer = await Start(settings, allowSame: true);

        var started = answer.Should().BeOfType<BackupSeriesAnswer.Started>().Subject;
        Directory.GetFileSystemEntries(settings.Home).Select(Path.GetFileName).Should().BeEquivalentTo(BackupHomeMarker.FileName);
        BackupHomeGuard.ReadMarker(settings.Home)!.Id.Should().Be(started.Id);
        var identity = BackupStateStore.ReadIdentity(new BackupLayout(data))!;
        identity.Id.Should().Be(started.Id);
        identity.Home.Should().Be(settings.Home);
        identity.Volume.Should().Be(BackupKit.SharedVolume);
    }

    [Fact]
    public async Task TheSameDiskIsRefusedWithAWord_AndNothingIsMade()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);

        var answer = await Start(settings, allowSame: false);

        answer.Should().BeOfType<BackupSeriesAnswer.SameVolume>().Which.Sentence.Should().Contain("same disk");
        Directory.Exists(Path.Combine(share, BackupHome.SeriesFolder)).Should().BeFalse();
        File.Exists(new BackupLayout(data).Identity).Should().BeFalse();
    }

    [Fact]
    public async Task AnotherDiskNeedsNoWord()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        var seams = BackupKit.Seams(path => path.StartsWith(data.Path, StringComparison.Ordinal) ? BackupKit.SharedVolume : BackupKit.OtherVolume);

        var answer = await Start(settings, allowSame: false, seams);

        answer.Should().BeOfType<BackupSeriesAnswer.Started>();
        BackupStateStore.ReadIdentity(new BackupLayout(data))!.Volume.Should().Be(BackupKit.OtherVolume);
    }

    [Fact]
    public async Task ASeriesIsNeverStartedOverAnother_ItIsOtherInstallation_AndNothingChanges()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        var first = await BackupKit.StartSeries(settings);
        var markerBefore = File.ReadAllText(Path.Combine(settings.Home, BackupHomeMarker.FileName));
        var identityBefore = File.ReadAllText(new BackupLayout(data).Identity);
        var entriesBefore = Directory.GetFileSystemEntries(settings.Home).Order(StringComparer.Ordinal).ToList();

        var again = await Start(settings, allowSame: true);

        again.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupHomeGuard.OtherInstallation);
        BackupHomeGuard.ReadMarker(settings.Home)!.Id.Should().Be(first);
        File.ReadAllText(Path.Combine(settings.Home, BackupHomeMarker.FileName)).Should().Be(markerBefore);
        File.ReadAllText(new BackupLayout(data).Identity).Should().Be(identityBefore, "the local identity is the same bytes");
        Directory.GetFileSystemEntries(settings.Home).Order(StringComparer.Ordinal).Should().Equal(entriesBefore);
    }

    [Fact]
    public async Task AHomeAnotherInstallationMadeIsNeverStartedOver_ByThisOne()
    {
        using var data = TempDir.For("bk-series-");
        using var other = TempDir.For("bk-series-other-");
        using var share = TempDir.For("bk-share-");
        await BackupKit.StartSeries(BackupKit.Settings(other, share));
        var settings = BackupKit.Settings(data, share);
        var marker = File.ReadAllText(Path.Combine(settings.Home, BackupHomeMarker.FileName));

        var again = await Start(settings, allowSame: true);

        again.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupHomeGuard.OtherInstallation);
        File.Exists(new BackupLayout(data).Identity).Should().BeFalse("nothing was recorded here");
        File.ReadAllText(Path.Combine(settings.Home, BackupHomeMarker.FileName)).Should().Be(marker);
    }

    [Fact]
    public async Task AFolderThatIsNotThereMakesNothing()
    {
        using var data = TempDir.For("bk-series-");
        using var parent = TempDir.For("bk-share-");
        var folder = Path.Combine(parent, "unplugged");

        var answer = await Start(BackupKit.Settings(data, folder), allowSame: true);

        answer.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupHomeGuard.FolderMissing);
        Directory.Exists(folder).Should().BeFalse();
    }

    [Fact]
    public async Task WithNoFolderChosenThereIsNothingToStart()
    {
        using var data = TempDir.For("bk-series-");

        var answer = await Start(BackupKit.Settings(data, string.Empty), allowSame: true);

        answer.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupHomeGuard.NoFolder);
    }

    [Fact]
    public async Task AdoptingAHomeWithNoMarkerIsHomeVanished()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");

        var answer = await Adopt(BackupKit.Settings(data, share));

        answer.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupHomeGuard.HomeVanished);
        File.Exists(new BackupLayout(data).Identity).Should().BeFalse();
    }

    [Fact]
    public async Task AdoptingAHomeWithNoRestorePointIsRefused_AndRecordsNothing()
    {
        using var data = TempDir.For("bk-series-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        File.Delete(new BackupLayout(data).Identity);

        var answer = await Adopt(settings);

        answer.Should().BeOfType<BackupSeriesAnswer.Refused>().Which.Refusal.Reason.Should().Be(BackupSeries.NoRestorePoint);
        File.Exists(new BackupLayout(data).Identity).Should().BeFalse();
    }
}
