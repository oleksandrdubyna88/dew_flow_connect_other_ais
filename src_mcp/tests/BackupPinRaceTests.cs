using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// Plan gate finding 4 (D12 of <c>research/PLAN_data_folder_backup.md</c>): the pin of a restore and the decisions of a prune are atomic with respect to each other — one lock file in the home
/// that a pin takes to be written and a prune takes for each folder it decides on, with a lease so that a holder that died blocks nobody — and a restore that runs longer than 24 hours
/// keeps its pin alive for its whole life.
/// </summary>
public sealed class BackupPinRaceTests
{
    private static void Change(TempDir data, int minute) => BackupKit.Put(data, "sessions/a.json", $"{{\"a\":{minute}}}");

    [Fact]
    public async Task APinIsNotWrittenInTheMiddleOfAPruneDecision_ItWaitsForIt_AndTheNextDecisionSeesIt()
    {
        using var bed = await Make(7, between: Change);
        Change(bed.Data, 8);
        using var inside = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var worker = Task.Run(() => BackupKit.Work(bed.Settings, BackupKit.Id(8), new BackupWorkerSeams(
            At: step =>
            {
                if (step == $"expired:{BackupKit.Id(1)}")
                {
                    inside.Set();
                    release.Wait(TimeSpan.FromSeconds(60));
                }
            },
            IsCurrent: () => true,
            KnownDead: _ => true)));
        inside.Wait(TimeSpan.FromSeconds(60)).Should().BeTrue("the prune is in the middle of the decision on the oldest point");

        var pinning = Task.Run(() => BackupPin.Take(bed.Settings.Home));
        var early = await Task.WhenAny(pinning, Task.Delay(TimeSpan.FromSeconds(1.5)));
        release.Set();
        using var pin = await pinning;
        var result = await worker;

        early.Should().NotBe(pinning, "a pin written in the middle of a decision could be missed by the delete that follows it");
        pin.Held.Should().BeTrue(pin.Why);
        result.Ok.Should().BeTrue(result.Sentence);
        File.Exists(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "sessions", "a.json")).Should().BeTrue("the decision after the pin saw the pin and deleted nothing more");
    }

    [Fact]
    public async Task AnAbandonedLock_PastItsLease_BlocksNobody()
    {
        using var bed = await Make();
        var pins = Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(pins);
        var lockFile = Path.Combine(pins, BackupHomeLock.FileName);
        File.WriteAllText(lockFile, "a holder that died");
        File.SetLastWriteTimeUtc(lockFile, DateTime.UtcNow.AddMinutes(-30));

        var pinning = Task.Run(() => BackupPin.Take(bed.Settings.Home));
        var done = await Task.WhenAny(pinning, Task.Delay(TimeSpan.FromSeconds(20)));

        done.Should().Be(pinning, "a lock whose lease ran out is broken");
        using var pin = await pinning;
        pin.Held.Should().BeTrue(pin.Why);
        File.Exists(lockFile).Should().BeFalse("the pin released the lock it took");
    }

    [Fact]
    public async Task ALivePinIsRefreshedForTheWholeLifeOfARestore_SoOneLongerThan24HoursStillHoldsTheSeries()
    {
        using var bed = await Make();
        var held = false;

        var result = await Restore(bed, bed.Request(), new BackupRestoreSeams(
            At: step =>
            {
                if (step.StartsWith("place:", StringComparison.Ordinal) && !held)
                {
                    foreach (var pin in Directory.EnumerateFiles(Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder), "*.json"))
                    {
                        File.SetLastWriteTimeUtc(pin, DateTime.UtcNow.AddHours(-30));
                    }

                    BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System).Should().BeFalse("the restore has run for 30 hours, by the pin's age");
                    held = SpinWait.SpinUntil(() => BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System), TimeSpan.FromSeconds(10));
                }
            },
            PinRefresh: TimeSpan.FromMilliseconds(50)));

        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        held.Should().BeTrue("a pin of a restore that is still running is touched again, so it never reads as a restore that died");
        BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System).Should().BeFalse("the restore removed its pin");
    }

    [Fact]
    public async Task APinOfARestoreThatDied_StaysOldAndIsIgnored()
    {
        using var bed = await Make();
        var pins = Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(pins);
        var dead = Path.Combine(pins, "a-restore-that-died.json");
        File.WriteAllText(dead, "{}");
        File.SetLastWriteTimeUtc(dead, DateTime.UtcNow.AddHours(-30));

        using var pin = BackupPin.Take(bed.Settings.Home, TimeProvider.System, TimeSpan.FromMilliseconds(50));
        await Task.Delay(400);

        File.GetLastWriteTimeUtc(dead).Should().BeBefore(DateTime.UtcNow.AddHours(-29), "only this restore's own pin is refreshed");
    }
}
