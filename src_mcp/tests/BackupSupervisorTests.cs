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

    /// <summary>A worker that writes its beat all the time and never one more byte, or one more byte at every beat, and never ends.</summary>
    private sealed class BeatingHost(BackupLayout layout, bool moving) : IBackupWorkerHost
    {
        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            var bytes = 0L;
            while (!ct.IsCancellationRequested)
            {
                bytes += moving ? 1 : 0;
                BackupStateStore.WriteProgress(layout, new BackupProgress(launch.RunId, Environment.ProcessId, DateTimeOffset.UnixEpoch, "copying", 1, bytes, DateTimeOffset.UtcNow, null));
                await Task.Delay(15, CancellationToken.None);
            }

            await new TaskCompletionSource().Task;

            return 0;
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

    // ---------- T1: the lease and a clean run ----------

    [Fact]
    public async Task ARunTakesTheLease_RunsTheWorker_RecordsTheSuccessAndFreesTheLease()
    {
        using var bed = await Make();

        var outcome = await Run(bed, new InProcessHost(bed.Settings));

        outcome.Exit.Should().Be(0, outcome.Sentence);
        outcome.Result.Should().Be(BackupRunOutcome.Done);
        var state = BackupStateStore.ReadState(bed.Layout);
        state.LastSuccess!.Id.Should().Be(outcome.RunId);
        state.LastAttempt!.Result.Should().Be(BackupAttempt.Done);
        state.Running.Should().BeNull();
        BackupLease.IsHeld(bed.Layout).Should().BeFalse();
        BackupKit.Points(bed.Settings).Should().Equal(outcome.RunId);
        bed.Notices.Should().BeEmpty("a success writes no notice");
    }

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

    [Fact]
    public async Task AProbeThatHoldsTheLeaseForAMomentDoesNotCostTheRunIts()
    {
        using var bed = await Make();
        var probe = BackupLease.TryTake(bed.Layout)!;
        // A thread of its own, not the pool: on a loaded runner a pool continuation can run late, and the supervisor's three tries (at 0, 100 and 200 ms) are the only margin this test measures.
        var release = new Thread(() =>
        {
            Thread.Sleep(40);
            probe.Dispose();
        });
        release.Start();

        var outcome = await Run(bed, new InProcessHost(bed.Settings));
        release.Join();

        outcome.Exit.Should().Be(0, outcome.Sentence);
    }

    [Fact]
    public async Task TwoRunsInTheSameSecondGetTwoIds_EachLaterThanTheLast()
    {
        using var bed = await Make();

        var first = await Run(bed, new InProcessHost(bed.Settings));
        var second = await Run(bed, new InProcessHost(bed.Settings));

        first.Exit.Should().Be(0, $"{first.Reason}: {first.Sentence}");
        second.Exit.Should().Be(0, $"{second.Reason}: {second.Sentence}");

        string.CompareOrdinal(second.RunId, first.RunId).Should().BePositive();
        BackupKit.Points(bed.Settings).Should().Equal(second.RunId, first.RunId);
    }

    private static BackupWorkerOptions StateReadingWorker(Bed bed, string runId) =>
        BackupKit.Options(bed.Settings, runId, new BackupWorkerSeams(KnownDead: _ => true));

    private static void PutRunning(Bed bed, string runId)
    {
        var now = DateTimeOffset.UtcNow;
        BackupStateStore.WriteState(bed.Layout, BackupState.Empty with { Running = new BackupRunning(runId, Environment.ProcessId, now, 0, default, "copying", 0, 0, now, now) });
    }

    /// <summary>
    /// Reads the real file. What ends the trouble runs on the third refusal, so the order is fixed: no clock can make the file readable before the first read, or too late for the window.
    /// </summary>
    private static Func<string, string> ReadingTheFile_AndEndingTheTroubleOnTheThirdRefusal(Action end)
    {
        var refused = 0;

        return file =>
        {
            try
            {
                return File.ReadAllText(file);
            }
            catch (IOException)
            {
                if (++refused == 3)
                {
                    end();
                }

                throw;
            }
        };
    }

    [Fact]
    public async Task AStateFileThatIsMissingForAMoment_IsWaitedFor_NotTakenAsAnotherRunTakingOver()
    {
        // On Windows the supervisor replacing state.json can refuse a reader for an instant. The worker must not read that as "superseded".
        using var bed = await Make();
        var id = BackupKit.Id(5);
        File.Delete(bed.Layout.State);

        var state = BackupStateStore.ReadStateSettled(bed.Layout, TimeSpan.FromMinutes(5), default, ReadingTheFile_AndEndingTheTroubleOnTheThirdRefusal(() => PutRunning(bed, id)));

        state!.Running!.RunId.Should().Be(id, "the state came back with this run in it");
    }

    [Fact]
    public async Task AStateThatWasReadIsTheAnswerAtOnce_AndOneThatNeverComesBackIsNotThisRuns()
    {
        using var bed = await Make();
        PutRunning(bed, BackupKit.Id(6));
        var clock = Stopwatch.StartNew();

        BackupWorker.IsCurrent(StateReadingWorker(bed, BackupKit.Id(5))).Should().BeFalse("another run is current");
        clock.Elapsed.Should().BeLessThan(BackupWorker.StateWait, "a state that was read is the answer; nothing is waited for");

        File.Delete(bed.Layout.State);
        clock.Restart();
        BackupWorker.IsCurrent(StateReadingWorker(bed, BackupKit.Id(6))).Should().BeFalse("a state that never comes back closes the run, as before");
        clock.Elapsed.Should().BeGreaterThanOrEqualTo(BackupWorker.StateWait - TimeSpan.FromMilliseconds(5), "the worker's own check waits its whole window first");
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

    [Fact]
    public async Task AReadThatIsRefusedForTheWholeWindow_IsNull_AndAStateThatIsNotTheShapeIsNullAtOnce()
    {
        using var bed = await Make();
        var clock = Stopwatch.StartNew();

        BackupStateStore.ReadStateSettled(bed.Layout, TimeSpan.FromMilliseconds(60), default, _ => throw new IOException("held")).Should().BeNull();
        clock.Elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(55), "the window was waited out");

        clock.Restart();
        BackupStateStore.ReadStateSettled(bed.Layout, BackupWorker.StateWait, default, _ => "{ not json").Should().BeNull();
        clock.Elapsed.Should().BeLessThan(BackupWorker.StateWait, "a damaged file does not get better by waiting");
    }

    [Fact]
    public async Task AStateFileHeldWithNoSharing_ForAMoment_IsWaitedFor_AndTheStateIsRead()
    {
        // A real lock: FileShare.None refuses a second open on Windows and (through the runtime's advisory lock) on Linux alike.
        using var bed = await Make();
        var id = BackupKit.Id(5);
        PutRunning(bed, id);
        using var held = new FileStream(bed.Layout.State, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var state = BackupStateStore.ReadStateSettled(bed.Layout, TimeSpan.FromMinutes(5), default, ReadingTheFile_AndEndingTheTroubleOnTheThirdRefusal(held.Dispose));

        state!.Running!.RunId.Should().Be(id, "the lock ended inside the window and the file names this run");
    }

    /// <summary>
    /// No clock decides this test: the token is cancelled already, and the state file is held for the whole test. A timer of 40 ms against the window of 500 ms failed once in CI, where a starved thread pool ran the timer
    /// after the window had ended.
    /// </summary>
    [Fact]
    public async Task ACancelledWorker_DoesNotSitOutTheWaitForAStateFile()
    {
        using var bed = await Make();
        PutRunning(bed, BackupKit.Id(5));
        using var held = new FileStream(bed.Layout.State, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var wait = () => BackupWorker.IsCurrent(StateReadingWorker(bed, BackupKit.Id(5)), new CancellationToken(canceled: true));

        wait.Should().Throw<OperationCanceledException>("the worker's own token reaches the wait");
    }

    [Fact]
    public async Task ATokenCancelledDuringTheWait_EndsIt_LongBeforeTheWindow()
    {
        using var bed = await Make();
        using var cancel = new CancellationTokenSource();
        var reads = 0;
        var read = () => BackupStateStore.ReadStateSettled(
            bed.Layout,
            TimeSpan.FromMinutes(5),
            cancel.Token,
            _ =>
            {
                if (++reads == 3)
                {
                    cancel.Cancel();
                }

                throw new IOException("held");
            });

        read.Should().Throw<OperationCanceledException>();
        reads.Should().Be(3, "the wait ends with the token, not at the end of its window");
    }

    [Fact]
    public async Task ACancelledToken_ComesBeforeTheAnswerOfAWindowThatRanOut()
    {
        using var bed = await Make();
        using var cancel = new CancellationTokenSource();
        var read = () => BackupStateStore.ReadStateSettled(
            bed.Layout,
            TimeSpan.Zero,
            cancel.Token,
            _ =>
            {
                cancel.Cancel();
                throw new IOException("held");
            });

        read.Should().Throw<OperationCanceledException>("the token was cancelled during the read; that is the answer, not a state that could not be read");
    }

    [Fact]
    public async Task NoFolderNoSeriesAndNoDataFolderAreExit78_WithNoWorkerAndNoNotice()
    {
        using var bed = await Make();
        var none = bed with { Settings = BackupKit.Settings(bed.Data, string.Empty) };
        File.Delete(bed.Layout.Identity);
        var missing = bed with { Settings = BackupKit.Settings(Path.Combine(bed.Data, "gone"), bed.Share) };
        var host = new WatchingHost(bed.Layout);

        var noFolder = await Run(none, host);
        var noSeries = await Run(bed, host);
        var noData = await Run(missing, host);

        noFolder.Exit.Should().Be(78);
        noFolder.Reason.Should().Be(BackupHomeGuard.NoFolder);
        noSeries.Exit.Should().Be(78);
        noSeries.Reason.Should().Be(BackupHomeGuard.NoSeries);
        noData.Exit.Should().Be(78);
        noData.Reason.Should().Be("no-data-folder");
        host.StateSeen.Should().BeNull();
        bed.Notices.Should().BeEmpty();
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
    public async Task ABeatThatGoesOnWithoutOneMoreByteIsStalled_NotAlive()
    {
        using var bed = await Make();

        var outcome = await Run(bed, new BeatingHost(bed.Layout, moving: false), Quick with { Stalled = TimeSpan.FromMilliseconds(400) });

        outcome.Reason.Should().Be(BackupSupervisor.Stalled);
    }

    [Fact]
    public async Task AWorkerThatKeepsMovingEndsTooLongAtTheWholeRunLimit()
    {
        using var bed = await Make();

        var outcome = await Run(bed, new BeatingHost(bed.Layout, moving: true), Quick with { Stalled = TimeSpan.FromSeconds(60), TooLong = TimeSpan.FromMilliseconds(500) });

        outcome.Reason.Should().Be(BackupSupervisor.TooLong);
        bed.Notices.Should().ContainSingle().Which.Subject.Should().Be("too-long");
        BackupLease.IsHeld(bed.Layout).Should().BeFalse();
    }

    [Fact]
    public async Task AStopRequestEndsTheRunAsCancelled_WithNoNoticeAndTheLeaseFree()
    {
        using var bed = await Make();
        using var stop = new CancellationTokenSource();
        var host = new NeverReturningHost();
        var running = Run(bed, host, ct: stop.Token);
        await BackupKit.Eventually(() => BackupStateStore.ReadState(bed.Layout).Running is not null, "the run to be recorded");

        await stop.CancelAsync();
        var outcome = await running;

        outcome.Reason.Should().Be(BackupSupervisor.Cancelled);
        host.SawCancel.Should().BeTrue();
        bed.Notices.Should().BeEmpty("a stop is not a failure");
        BackupLease.IsHeld(bed.Layout).Should().BeFalse();
    }

    [Fact]
    public async Task TheStateFileShowsTheWorkersPhaseAndBytesWhileItRuns()
    {
        using var bed = await Make();
        using var paused = new ManualResetEventSlim();
        using var go = new ManualResetEventSlim();
        var seams = new BackupWorkerSeams(At: step => { if (step == "copied:3") { paused.Set(); go.Wait(TimeSpan.FromSeconds(60)); } }, KnownDead: _ => true);
        var running = Run(bed, new InProcessHost(bed.Settings, seams));
        paused.Wait(TimeSpan.FromSeconds(60)).Should().BeTrue();

        await BackupKit.Eventually(() => BackupStateStore.ReadState(bed.Layout).Running is { Files: >= 3, Phase: "copying" }, "the supervisor to copy the progress");
        var live = BackupStateStore.ReadState(bed.Layout).Running!;
        go.Set();
        var outcome = await running;

        live.Bytes.Should().BeGreaterThan(0);
        live.WorkerPid.Should().Be(Environment.ProcessId);
        BackupStateStore.ReadRun(bed.Layout, live.RunId)!.Phase.Should().NotBeEmpty();
        outcome.Exit.Should().Be(0, outcome.Sentence);
    }

    // ---------- the interrupted run ----------

    [Fact]
    public async Task ARunningRecordWithAFreeLeaseIsRecordedInterrupted_Once()
    {
        using var bed = await Make();
        var gone = new BackupRunning("2026-12-01T09-00-00Z", 1, DateTimeOffset.UnixEpoch, 2, DateTimeOffset.UnixEpoch, "copying", 3, 30, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(-1));
        BackupStateStore.WriteState(bed.Layout, new BackupState(BackupState.CurrentFormat, null, null, gone));
        var host = new WatchingHost(bed.Layout);

        await Run(bed, host);

        host.StateSeen!.LastAttempt!.Result.Should().Be(BackupAttempt.Interrupted);
        host.StateSeen.LastAttempt.RunId.Should().Be(gone.RunId);
        bed.Notices.Should().NotContain(notice => notice.Detail!.Contains("Two backups in a row"), "one interrupted run is not yet a failure");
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

    // ---------- the notice, once for each reason for each backup day ----------

    [Fact]
    public async Task ARepeatedFailureOfTheSameReasonOnTheSameDayIsOneNotice_AndANewReasonIsAnother()
    {
        using var bed = await Make();
        var quick = Quick with { Stalled = TimeSpan.FromMilliseconds(250) };

        await Run(bed, new NeverReturningHost(), quick);
        await Run(bed, new NeverReturningHost(), quick);
        await Run(bed, new BeatingHost(bed.Layout, moving: true), Quick with { Stalled = TimeSpan.FromSeconds(60), TooLong = TimeSpan.FromMilliseconds(300) });

        bed.Notices.Select(notice => notice.Subject).Should().Equal("stalled", "too-long");
        bed.Notices.Should().OnlyContain(notice => notice.Class == "failure" && notice.Source == "backup" && !string.IsNullOrEmpty(notice.Cure));
    }

    [Fact]
    public async Task ThreeFailedAttemptsOnOneDayGiveOneNotice()
    {
        using var bed = await Make();
        var quick = Quick with { Stalled = TimeSpan.FromMilliseconds(250) };

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            (await Run(bed, new NeverReturningHost(), quick)).Exit.Should().Be(74, $"attempt {attempt} fails");
        }

        bed.Notices.Should().ContainSingle("the same reason on the same backup day is told once").Which.Subject.Should().Be("stalled");
        BackupStateStore.ReadState(bed.Layout).LastAttempt!.FailuresInARow.Should().Be(3, "the three failures are still counted in the state");
    }

    [Fact]
    public void TheSameReasonOnTheNextBackupDayIsToldAgain_AndAnotherReasonOnTheSameDayIsToo()
    {
        var zone = TimeZoneInfo.Utc;
        var failedAt = new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);
        var previous = new BackupAttempt("2026-12-11T08-00-00Z", BackupAttempt.Failed, "stalled", "s", failedAt.AddMinutes(-5), failedAt, 1);

        BackupNotices.IsDue("stalled", previous, failedAt.AddHours(2), zone).Should().BeFalse("the same reason, the same backup day");
        BackupNotices.IsDue("stalled", previous, failedAt.AddHours(22), zone).Should().BeTrue("after 05:00 the next day is a new backup day");
        BackupNotices.IsDue("too-long", previous, failedAt.AddHours(2), zone).Should().BeTrue("another reason is another notice");
        BackupNotices.IsDue("stalled", previous with { Result = BackupAttempt.Done }, failedAt.AddHours(2), zone).Should().BeTrue("after a success the failure is news again");
    }

    [Fact]
    public void EveryReasonOfTheNoticeIsAWordTheCodeKnows()
    {
        ServerNoticeCodes.All.Should().Contain(ServerNoticeCodes.BackupFailed);
        BackupNotices.Reasons.Should().OnlyHaveUniqueItems().And.HaveCount(12);
        foreach (var reason in BackupNotices.Reasons)
        {
            var notice = BackupNotices.Of(reason, "a sentence", DateTimeOffset.UtcNow);

            notice.Title.Should().NotBeNullOrWhiteSpace();
            notice.Cure.Should().NotBeNullOrWhiteSpace();
            notice.Subject.Should().Be(reason);
        }
    }

    [Fact]
    public void AnUnknownOrUnlistedReasonWritesNoNotice_AndTheSuccessAndTheStopNever()
    {
        BackupNotices.IsDue("cancelled", null, DateTimeOffset.UtcNow, TimeZoneInfo.Utc).Should().BeFalse();
        BackupNotices.IsDue("lease-held", null, DateTimeOffset.UtcNow, TimeZoneInfo.Utc).Should().BeFalse();
        BackupNotices.IsDue("stalled", null, DateTimeOffset.UtcNow, TimeZoneInfo.Utc).Should().BeTrue();
    }

    // ---------- who is known dead ----------

    [Fact]
    public void ARunWhoseWorkerPidIsAliveIsNotKnownDead_AndOneThatEndedIs()
    {
        using var self = Process.GetCurrentProcess();
        var alive = new BackupRunning("r", 1, default, self.Id, new DateTimeOffset(self.StartTime.ToUniversalTime()), "copying", 0, 0, default, default);
        using var child = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true, UseShellExecute = false })!;
        var started = new DateTimeOffset(child.StartTime.ToUniversalTime());
        child.WaitForExit();
        var ended = alive with { WorkerPid = child.Id, WorkerStartedUtc = started };

        BackupHousekeeping.KnownDead(alive).Should().BeFalse();
        BackupHousekeeping.KnownDead(ended).Should().BeTrue();
        BackupHousekeeping.KnownDead(null).Should().BeFalse("nothing is known about a run with no record");
        BackupHousekeeping.KnownDead(alive with { WorkerPid = 0 }).Should().BeFalse();
    }
}
