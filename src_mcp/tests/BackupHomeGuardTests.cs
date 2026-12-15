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
    public async Task WithNoFolderChosenNothingIsBackedUp()
    {
        using var data = TempDir.For("bk-guard-");

        ReasonOf(await Check(BackupKit.Settings(data, string.Empty))).Should().Be(BackupHomeGuard.NoFolder);
    }

    [Fact]
    public async Task AFolderThatIsNotThereIsFolderMissing_AndNothingIsMadeOnDisk()
    {
        using var data = TempDir.For("bk-guard-");
        using var parent = TempDir.For("bk-share-");
        var folder = Path.Combine(parent, "not-mounted");

        var answer = await Check(BackupKit.Settings(data, folder));

        ReasonOf(answer).Should().Be(BackupHomeGuard.FolderMissing);
        Directory.Exists(folder).Should().BeFalse("coai never makes the backup folder: a folder made in a bare mount point hides the missing drive");
        Directory.Exists(Path.Combine(data, "backup")).Should().BeFalse("a refusal writes nothing, not even the local state folder");
    }

    [Fact]
    public async Task AFolderThatDoesNotAnswerInTimeIsFolderMissing_AndTheCallerIsNotHeld()
    {
        using var release = new ManualResetEventSlim();
        var seams = BackupKit.Seams(bound: TimeSpan.FromMilliseconds(200));

        var (answered, value) = await seams.Bounded(() => { release.Wait(); return 1; }, CancellationToken.None);
        release.Set();

        answered.Should().BeFalse();
        value.Should().Be(0);
    }

    [Fact]
    public async Task AFolderThatAnswersIsAnswered()
    {
        var (answered, value) = await BackupKit.Seams().Bounded(() => 7, CancellationToken.None);

        answered.Should().BeTrue();
        value.Should().Be(7);
    }

    [Fact]
    public async Task AFolderThatIsALinkToTheDataFolderOverlapsItOnceLinksAreFollowed()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "symbolic links are made with the Linux call here");
        using var data = TempDir.For("bk-guard-");
        using var parent = TempDir.For("bk-share-");
        var link = Path.Combine(parent, "looks-elsewhere");
        Directory.CreateSymbolicLink(link, data);

        var answer = await Check(BackupKit.Settings(data, link));

        ReasonOf(answer).Should().Be(BackupHomeGuard.FolderOverlapsData);
        Directory.Exists(Path.Combine(data, "backup")).Should().BeFalse();
    }

    [Fact]
    public async Task AFolderWithNoSeriesStartedIsNoSeries()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");

        ReasonOf(await Check(BackupKit.Settings(data, share))).Should().Be(BackupHomeGuard.NoSeries);
    }

    [Fact]
    public async Task ASeriesWhoseHomeHasLostItsMarkerIsHomeVanished()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        File.Delete(Path.Combine(settings.Home, BackupHomeMarker.FileName));

        ReasonOf(await Check(settings)).Should().Be(BackupHomeGuard.HomeVanished);
    }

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

    [Fact]
    public async Task AFolderOnAnotherVolumeThanTheSeriesWasMadeOnIsHomeVanished()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        var answer = await Check(settings, BackupKit.Seams(_ => BackupKit.OtherVolume));

        ReasonOf(answer).Should().Be(BackupHomeGuard.HomeVanished);
        answer.Should().BeOfType<BackupGuarded.Refused>().Which.Refusal.Sentence.Should().Contain("another volume");
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task AHomeThatCannotBeWrittenIsFolderNotWritable()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux() && Environment.UserName != "root", "a read-only folder stops a writer that is not root");
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var mode = File.GetUnixFileMode(settings.Home);
        File.SetUnixFileMode(settings.Home, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            ReasonOf(await Check(settings)).Should().Be(BackupHomeGuard.FolderNotWritable);
        }
        finally
        {
            File.SetUnixFileMode(settings.Home, mode);
        }
    }

    [Fact]
    public async Task ASoundSeriesIsReady_AndTheWriteProbeLeavesNothingBehind()
    {
        using var data = TempDir.For("bk-guard-");
        using var share = TempDir.For("bk-share-");
        var settings = BackupKit.Settings(data, share);
        var id = await BackupKit.StartSeries(settings);

        var answer = await Check(settings);

        answer.Should().BeOfType<BackupGuarded.Ready>().Which.Identity.Id.Should().Be(id);
        Directory.GetFileSystemEntries(settings.Home).Select(Path.GetFileName).Should().BeEquivalentTo(BackupHomeMarker.FileName);
    }
}
