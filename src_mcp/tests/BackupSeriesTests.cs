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
}
