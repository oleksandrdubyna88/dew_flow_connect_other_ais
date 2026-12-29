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
}
