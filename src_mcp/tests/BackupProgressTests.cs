using System.Diagnostics;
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
    /// <summary>
    /// The stall limit is judged on the progress file the worker beats every 200 ms, over EVERY phase of the run — the checks, the snapshot, the listing and the publication count no byte — so a pause of
    /// the machine in any of them counts against it, and a loaded Windows runner paused longer than the 1.5 s this had (CI, 2026-12-14: two of three runs). Three seconds leaves the test's own copy a stretch
    /// of at most a chunk's pace plus a beat (about 0.3 s) against a limit ten times that.
    /// </summary>
    private static readonly BackupLimits Tight = new(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(120), TimeSpan.FromMilliseconds(30), TimeSpan.FromMilliseconds(150));

    private sealed class WorkerHost(BackupSettings settings, BackupWorkerSeams seams) : IBackupWorkerHost
    {
        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            var result = await BackupWorker.RunAsync(BackupKit.Options(settings, launch.RunId, seams), ct);

            return result.Ok ? 0 : 74;
        }
    }

    private static async Task<(TempDir Data, TempDir Share, BackupSettings Settings)> Make(int kbps, int kilobytes = 480)
    {
        var data = TempDir.For("bk-prog-");
        var share = TempDir.For("bk-prog-share-");
        BackupKit.Seed(data);
        File.WriteAllBytes(data.At("sessions", "big.bin"), System.Security.Cryptography.RandomNumberGenerator.GetBytes(kilobytes * 1024));
        var settings = BackupKit.Settings(data, share, kbps);
        await BackupKit.StartSeries(settings);

        return (data, share, settings);
    }

    private static Task<BackupRunOutcome> Supervise(BackupSettings settings, BackupWorkerSeams seams, BackupLimits limits) =>
        BackupSupervisor.RunAsync(new BackupSupervisorOptions(settings, limits, TimeProvider.System, new WorkerHost(settings, seams), _ => true, []), CancellationToken.None);

    [Fact]
    public async Task ASlowLargeCopyThatTakesLongerThanTheStallLimitIsNotCancelled_WhileItKeepsMoving()
    {
        // The throttle is a floor under the run: the file is written and read back at 1000 KB/s, so the run takes at least 2 x 1792 KB / 1000 KB/s = 3.6 s, longer than the 3 s limit, however fast the
        // machine is; and a chunk of 80 KB goes through every 0.08 s, so a copy that keeps moving shows a new byte count a few times a beat.
        var (data, share, settings) = await Make(kbps: 1000, kilobytes: 1792);
        using (data)
        using (share)
        using (var trace = ProgressTrace.Follow(data))
        {
            var watch = Stopwatch.StartNew();

            var outcome = await Supervise(settings, new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true), Tight);

            outcome.Result.Should().Be("done", $"{outcome.Sentence} {trace.Describe()}");
            watch.Elapsed.Should().BeGreaterThan(Tight.Stalled, "the run is longer than the stall limit, and healthy");
        }
    }

    /// <summary>
    /// What the worker's progress file said while a run went on, sampled from outside (a tenth of a second apart, so as not to crowd the supervisor's own reads of it): when each phase began and the longest
    /// stretch in which no new byte was counted, with the phase it began in. A stall that cannot be shown to be a stall of the copy names the phase that was frozen.
    /// </summary>
    private sealed class ProgressTrace : IDisposable
    {
        private readonly CancellationTokenSource _end = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly List<(TimeSpan At, string Phase, long Bytes)> _seen = [];
        private readonly Task _sampler;

        private ProgressTrace(BackupLayout layout) => _sampler = Task.Run(() => SampleAsync(layout));

        public static ProgressTrace Follow(string data) => new(new BackupLayout(data));

        private async Task SampleAsync(BackupLayout layout)
        {
            while (!_end.IsCancellationRequested)
            {
                var file = Directory.Exists(layout.Progress) ? Directory.EnumerateFiles(layout.Progress, "*.json").FirstOrDefault() : null;
                if (file is not null && BackupStateStore.ReadProgress(layout, Path.GetFileNameWithoutExtension(file)) is { } progress)
                {
                    Note(progress.Phase, progress.BytesDone);
                }

                await Task.Delay(100, CancellationToken.None);
            }
        }

        private void Note(string phase, long bytes)
        {
            lock (_seen)
            {
                if (_seen.Count == 0 || _seen[^1].Phase != phase || _seen[^1].Bytes != bytes)
                {
                    _seen.Add((_clock.Elapsed, phase, bytes));
                }
            }
        }

        public string Describe()
        {
            lock (_seen)
            {
                var longest = (Length: TimeSpan.Zero, From: TimeSpan.Zero, Phase: "-");
                for (var i = 0; i < _seen.Count; i++)
                {
                    var next = i + 1 < _seen.Count ? _seen[i + 1].At : _clock.Elapsed;
                    if (next - _seen[i].At > longest.Length)
                    {
                        longest = (next - _seen[i].At, _seen[i].At, _seen[i].Phase);
                    }
                }

                var phases = string.Join(", ", _seen.GroupBy(sample => sample.Phase).Select(group => $"{group.Key} from {group.First().At.TotalSeconds:0.0} s"));

                return $"(progress seen from outside: the longest stretch with the same byte count was {longest.Length.TotalSeconds:0.0} s from {longest.From.TotalSeconds:0.0} s in phase '{longest.Phase}'; phases: {phases})";
            }
        }

        public void Dispose()
        {
            _end.Cancel();
            _sampler.Wait(TimeSpan.FromSeconds(2));
            _end.Dispose();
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
