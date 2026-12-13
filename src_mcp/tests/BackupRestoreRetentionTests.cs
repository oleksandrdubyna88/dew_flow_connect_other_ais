using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>E3.S1.T6 of <c>research/PLAN_data_folder_backup.md</c> (D12): a restore that overlaps a backup's prune — the prune stops while the pin lives, the restore is exact, a later run prunes, and a pin older than 24 hours blocks nothing.</summary>
public sealed class BackupRestoreRetentionTests
{
    private static void Change(TempDir data, int minute) => BackupKit.Put(data, "sessions/a.json", $"{{\"a\":{minute}}}");

    [Fact]
    public async Task ABackupThatWouldExpireTheRestoredPointDuringTheRestore_DoesNotPrune_TheRestoreIsExact_AndALaterRunPrunes()
    {
        using var bed = await Make(7, between: Change);
        var expected = BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Single(entry => entry.Path == "sessions/a.json").Sha256;
        var ranDuring = false;

        var result = await Restore(bed, bed.Request(BackupKit.Id(1)), new BackupRestoreSeams(At: step =>
        {
            if (step.StartsWith("place:", StringComparison.Ordinal) && !ranDuring)
            {
                ranDuring = true;
                Change(bed.Data, 8);
                BackupKit.Work(bed.Settings, BackupKit.Id(8)).GetAwaiter().GetResult().Ok.Should().BeTrue("the backup itself completes while a restore reads");
            }
        }));

        ranDuring.Should().BeTrue();
        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        BackupKit.Sha(Path.Combine(bed.Target, "sessions", "a.json")).Should().Be(expected, "the restore is exact: the first point's file, not a later one");
        BackupKit.Points(bed.Settings).Should().HaveCount(8, "the prune stopped while the pin lived; the eighth point is complete and the first is still a point");
        BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System).Should().BeFalse("the restore removed its pin");

        (await BackupKit.Work(bed.Settings, BackupKit.Id(9))).Ok.Should().BeTrue();
        BackupKit.Points(bed.Settings).Should().HaveCount(7, "a later run prunes what the pin held back");
    }

    [Fact]
    public async Task APinOlderThan24HoursBlocksNothing_ARestoreStillWorksOnWhatIsLeft()
    {
        using var bed = await Make(7, between: Change);
        var pins = Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(pins);
        var old = Path.Combine(pins, "a-restore-that-died.json");
        File.WriteAllText(old, "{}");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-25));
        Change(bed.Data, 8);

        (await BackupKit.Work(bed.Settings, BackupKit.Id(8))).Ok.Should().BeTrue();

        BackupKit.Points(bed.Settings).Should().HaveCount(7, "the old pin is a restore that died and is ignored");
        var result = await Restore(bed, bed.Request());
        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        File.ReadAllText(Path.Combine(bed.Target, "sessions", "a.json")).Should().Be("{\"a\":8}");
    }
}
