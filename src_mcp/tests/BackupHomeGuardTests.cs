using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4.T2 of <c>research/PLAN_data_folder_backup.md</c> — the folder rules of D3, in their order: a folder that is missing, that overlaps the data once links are
/// followed, that holds no series of ours, that is another installation's, that is another disk, that cannot be written. Every refusal writes nothing, and the root of
/// a folder that is not there stays absent.
/// </summary>
public sealed class BackupHomeGuardTests
{
    private static async Task<BackupGuarded> Check(BackupSettings settings, BackupFolderSeams? seams = null) =>
        await BackupHomeGuard.CheckAsync(settings, new BackupLayout(settings.DataDir), seams ?? BackupKit.Seams(), CancellationToken.None);

    private static string ReasonOf(BackupGuarded answer) => answer is BackupGuarded.Refused refused ? refused.Refusal.Reason : "ready";

    [Fact]
    public async Task AnEmptiedShareIsHomeVanished_AndTheHomeIsNotRemade()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        Directory.Delete(Path.Combine(share, BackupHome.SeriesFolder), recursive: true);

        ReasonOf(await Check(settings)).Should().Be(BackupHomeGuard.HomeVanished);
        Directory.Exists(settings.Home).Should().BeFalse("a scheduled run never remakes a home: only a person's press does");
    }

    [Fact]
    public async Task AMarkerWithAnotherIdIsAnotherInstallation()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var marker = new BackupHomeMarker(BackupHomeMarker.CurrentFormat, "another-installations-id", DateTimeOffset.UnixEpoch);
        File.WriteAllText(Path.Combine(settings.Home, BackupHomeMarker.FileName), System.Text.Json.JsonSerializer.Serialize(marker, ServerJsonContext.Default.BackupHomeMarker));

        ReasonOf(await Check(settings)).Should().Be(BackupHomeGuard.OtherInstallation);
    }
}
