using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fix 6 of E1 (<c>research/PLAN_data_folder_backup.md</c>): bytes count as progress while a file is being copied and read back (not when it is done), and also while the
/// run hashes and compresses its own local files, so the stall limit ends a blocked call and never a healthy long one.
/// </summary>
public sealed class BackupProgressTests
{
    private static readonly BackupLimits Tight = new(TimeSpan.FromMilliseconds(1500), TimeSpan.FromSeconds(120), TimeSpan.FromMilliseconds(30), TimeSpan.FromMilliseconds(150));

    private sealed class WorkerHost(BackupSettings settings, BackupWorkerSeams seams) : IBackupWorkerHost
    {
        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            var result = await BackupWorker.RunAsync(BackupKit.Options(settings, launch.RunId, seams), ct);

            return result.Ok ? 0 : 74;
        }
    }

    private static async Task<(TempDir Data, TempDir Share, BackupSettings Settings)> Make(int kbps)
    {
        var data = TempDir.For("bk-prog-");
        var share = TempDir.For("bk-prog-share-");
        BackupKit.Seed(data);
        File.WriteAllBytes(data.At("sessions", "big.bin"), System.Security.Cryptography.RandomNumberGenerator.GetBytes(480 * 1024));
        var settings = BackupKit.Settings(data, share, kbps);
        await BackupKit.StartSeries(settings);

        return (data, share, settings);
    }

    private static Task<BackupRunOutcome> Supervise(BackupSettings settings, BackupWorkerSeams seams, BackupLimits limits) =>
        BackupSupervisor.RunAsync(new BackupSupervisorOptions(settings, limits, TimeProvider.System, new WorkerHost(settings, seams), _ => true, []), CancellationToken.None);

    [Fact]
    public async Task ASlowLargeCopyThatTakesLongerThanTheStallLimitIsNotCancelled_WhileItKeepsMoving()
    {
        var (data, share, settings) = await Make(kbps: 400);
        using (data)
        using (share)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();

            var outcome = await Supervise(settings, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true), Tight);

            outcome.Result.Should().Be("done", outcome.Sentence);
            watch.Elapsed.Should().BeGreaterThan(Tight.Stalled, "the run is longer than the stall limit, and healthy");
        }
    }

    [Fact]
    public async Task ACopyThatBlocksMidFileIsStillEndedAsStalled()
    {
        var (data, share, settings) = await Make(kbps: 0);
        using (data)
        using (share)
        {
            var seams = new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true, Copy: new BackupCopySeams(AfterRead: _ => Thread.Sleep(4000)));

            var outcome = await Supervise(settings, seams, Tight with { Stalled = TimeSpan.FromMilliseconds(600) });

            outcome.Reason.Should().Be(BackupSupervisor.Stalled);
        }
    }

    [Fact]
    public void ThePlannerReportsTheBytesItHashesAsItGoes()
    {
        using var data = TempDir.For("bk-prog-");
        BackupKit.Seed(data);
        File.WriteAllBytes(data.At("sessions", "big.bin"), new byte[300_000]);
        var listing = BackupFileLister.List(data);
        long hashed = 0;

        BackupPlanner.Make(data, CoaiMcp.Runners.Files.HandleRead.Trust(data), listing, null, null, _ => new HashSet<string>(), count => hashed += count);

        hashed.Should().Be(listing.Files.Sum(file => file.Size));
    }

    [Fact]
    public void TheDatabasePackReportsTheBytesItHashesAndCompresses()
    {
        using var data = TempDir.For("bk-prog-");
        using var staging = TempDir.For("bk-prog-stage-");
        BackupKit.MakeDatabase(Path.Combine(data, "coai.db"), compressible: true);
        long seen = 0;

        var (packed, _) = BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"), count => seen += count);

        seen.Should().BeGreaterThanOrEqualTo(2 * packed!.PlainSize, "the snapshot is hashed once and compressed once");
    }
}
