using System.Diagnostics;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4.T1, T5 and T6 of <c>research/PLAN_data_folder_backup.md</c> — the supervisor (D5): the lease and its three tries, <c>state.json</c> as the supervisor's own file, the
/// three limits ended from outside, a worker that never returns, and the interrupted run recorded once and then as a failure. The workers here are the real worker
/// run in this process, or fakes that hang, beat without moving, or never finish.
/// </summary>
public sealed class BackupSupervisorTests
{
    private static readonly BackupLimits Quick = new(TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(120), TimeSpan.FromMilliseconds(30), TimeSpan.FromMilliseconds(150));

    private sealed record Bed(TempDir Data, TempDir Share, BackupSettings Settings, List<ServerNotice> Notices) : IDisposable
    {
        public BackupLayout Layout => new(Data);

        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private static async Task<Bed> Make()
    {
        var data = TempDir.For("bk-sup-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        return new Bed(data, share, settings, []);
    }

    private sealed class InProcessHost(BackupSettings settings, BackupWorkerSeams? seams = null) : IBackupWorkerHost
    {
        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            var result = await BackupWorker.RunAsync(
                BackupKit.Options(settings, launch.RunId, seams ?? new BackupWorkerSeams(KnownDead: _ => true)),
                ct);

            return result.Ok ? 0 : 74;
        }
    }

    /// <summary>A worker blocked in a call on the share: it sees its token cancelled and still never returns.</summary>
    private sealed class NeverReturningHost : IBackupWorkerHost
    {
        public bool SawCancel { get; private set; }

        public Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            ct.Register(() => SawCancel = true);

            return new TaskCompletionSource<int>().Task;
        }
    }

    private sealed class WatchingHost(BackupLayout layout) : IBackupWorkerHost
    {
        public BackupState? StateSeen { get; private set; }

        public bool LeaseHeldWhileRunning { get; private set; }

        public Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            StateSeen = BackupStateStore.ReadState(layout);
            LeaseHeldWhileRunning = BackupLease.IsHeld(layout);

            return Task.FromResult(74);
        }
    }

    private static BackupSupervisorOptions Options(Bed bed, IBackupWorkerHost host, BackupLimits? limits = null) =>
        new(bed.Settings, limits ?? Quick, TimeProvider.System, host, notice => { bed.Notices.Add(notice); return true; }, []);

    private static Task<BackupRunOutcome> Run(Bed bed, IBackupWorkerHost host, BackupLimits? limits = null, CancellationToken ct = default) =>
        BackupSupervisor.RunAsync(Options(bed, host, limits), ct);

    [Fact]
    public async Task WhileTheWorkerRunsTheLeaseIsHeldAndTheStateSaysRunning()
    {
        using var bed = await Make();
        var host = new WatchingHost(bed.Layout);

        var outcome = await Run(bed, host);

        host.LeaseHeldWhileRunning.Should().BeTrue();
        host.StateSeen!.Running!.RunId.Should().NotBeEmpty();
        host.StateSeen.Running.SupervisorPid.Should().Be(Environment.ProcessId);
        outcome.Exit.Should().Be(74);
        outcome.Reason.Should().Be(BackupWorker.WriteFailed, "a worker that ended without saying how is a failed write");
        BackupLease.IsHeld(bed.Layout).Should().BeFalse();
    }

    [Fact]
    public async Task AHeldLeaseIsExit75AfterThreeTries_AndNothingIsWritten()
    {
        using var bed = await Make();
        using var holder = BackupLease.TryTake(bed.Layout);
        var host = new WatchingHost(bed.Layout);
        var clock = Stopwatch.StartNew();

        var outcome = await Run(bed, host);

        outcome.Exit.Should().Be(75);
        outcome.Result.Should().Be(BackupRunOutcome.Held);
        clock.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(180), "three tries are 100 ms apart");
        host.StateSeen.Should().BeNull("the worker was never started");
        File.Exists(bed.Layout.State).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(bed.Settings.Home).Select(Path.GetFileName).Should().BeEquivalentTo(BackupHomeMarker.FileName);
    }

    private static void PutRunning(Bed bed, string runId)
    {
        var now = DateTimeOffset.UtcNow;
        BackupStateStore.WriteState(bed.Layout, BackupState.Empty with { Running = new BackupRunning(runId, Environment.ProcessId, now, 0, default, "copying", 0, 0, now, now) });
    }

    private static Func<string, string> RefusingThenReading(int times, Func<Exception> refusal, Action<int>? seen = null)
    {
        var calls = 0;

        return file =>
        {
            calls++;
            seen?.Invoke(calls);
            if (calls <= times)
            {
                throw refusal();
            }

            return File.ReadAllText(file);
        };
    }

    [Theory]
    [InlineData("io")]
    [InlineData("denied")]
    public async Task AReadThatIsRefusedAFewTimes_AsWindowsDoesWhileTheFileIsReplaced_IsTriedAgain_AndTheStateIsRead(string refusal)
    {
        using var bed = await Make();
        var id = BackupKit.Id(5);
        PutRunning(bed, id);
        var calls = 0;
        Func<Exception> refuse = refusal == "io" ? () => new IOException("The process cannot access the file because it is being used by another process.") : () => new UnauthorizedAccessException("Access to the path is denied.");

        var state = BackupStateStore.ReadStateSettled(bed.Layout, BackupWorker.StateWait, default, RefusingThenReading(3, refuse, count => calls = count));

        state!.Running!.RunId.Should().Be(id, "a refused read is waited out, not read as another run");
        calls.Should().Be(4, "three refusals and the read that worked");
    }

    // ---------- T5 and T6: the limits, ended from outside ----------

    [Fact]
    public async Task AWorkerThatNeverReturnsEndsStalled_InsideTheLimit_WithTheLeaseFreeAndOneNotice()
    {
        using var bed = await Make();
        var host = new NeverReturningHost();
        var clock = Stopwatch.StartNew();

        var outcome = await Run(bed, host, Quick with { Stalled = TimeSpan.FromMilliseconds(300) });

        outcome.Exit.Should().Be(74);
        outcome.Reason.Should().Be(BackupSupervisor.Stalled);
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "the supervisor does not wait for a worker the kernel will not end");
        host.SawCancel.Should().BeTrue("the worker's tree was told to end");
        BackupLease.IsHeld(bed.Layout).Should().BeFalse();
        BackupStateStore.ReadState(bed.Layout).Running.Should().BeNull();
        bed.Notices.Should().ContainSingle().Which.Subject.Should().Be("stalled");
        bed.Notices[0].Code.Should().Be(ServerNoticeCodes.BackupFailed);
        var next = await Run(bed, new InProcessHost(bed.Settings));
        next.Exit.Should().Be(0, $"the next run takes the free lease and completes (reason {next.Reason}: {next.Sentence})");
    }

    [Fact]
    public async Task TwoInterruptedRunsInARowAreAWriteFailedWithANotice()
    {
        using var bed = await Make();
        var gone = new BackupRunning("2026-12-01T09-00-00Z", 1, DateTimeOffset.UnixEpoch, 2, DateTimeOffset.UnixEpoch, "copying", 3, 30, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(-1));
        var earlier = new BackupAttempt("2026-12-01T08-00-00Z", BackupAttempt.Interrupted, "interrupted", "gone", DateTimeOffset.UtcNow.AddHours(-3), DateTimeOffset.UtcNow.AddHours(-2), 1);
        BackupStateStore.WriteState(bed.Layout, new BackupState(BackupState.CurrentFormat, null, earlier, gone));
        var host = new WatchingHost(bed.Layout);

        await Run(bed, host);

        host.StateSeen!.LastAttempt!.Result.Should().Be(BackupAttempt.Failed);
        host.StateSeen.LastAttempt.Reason.Should().Be(BackupWorker.WriteFailed);
        host.StateSeen.LastAttempt.FailuresInARow.Should().BeGreaterThanOrEqualTo(2);
        bed.Notices.Should().Contain(notice => notice.Subject == BackupWorker.WriteFailed && notice.Detail!.Contains("Two backups in a row"));
    }
}
