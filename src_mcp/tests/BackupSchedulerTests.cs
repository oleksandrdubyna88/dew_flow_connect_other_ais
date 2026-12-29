using CoaiMcp.Runners.Detach;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E2.S1.T1 and T2 of <c>research/PLAN_data_folder_backup.md</c> — the scheduler of a serving process (D4, D6): it waits for the start to be ready, waits the delay, looks at local files
/// only, probes the lease, and launches <c>--backup --if-due</c> detached, then looks again every 30 minutes. It never passes a series flag and never opens the backup folder.
/// </summary>
public sealed class BackupSchedulerTests : IDisposable
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan First = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan Every = TimeSpan.FromMinutes(30);

    private readonly TempDir _data = TempDir.For("bk-sched-data-");

    private readonly TempDir _share = TempDir.For("bk-sched-share-");

    private readonly List<DetachSpec> _launches = [];

    private DetachResult _answer = new(true, "test", string.Empty, string.Empty);

    public void Dispose()
    {
        _data.Dispose();
        _share.Dispose();
    }

    private BackupLayout Layout => new(_data);

    private BackupSchedulerOptions Options(ManualClock clock, params (string Name, string Value)[] more) =>
        new(BackupKit.Env(_data, _share, more), clock, new BackupPace(First, Every), Serilog.Core.Logger.None, (spec, _) =>
        {
            lock (_launches)
            {
                _launches.Add(spec);
            }

            return Task.FromResult(_answer);
        });

    private int Launches
    {
        get
        {
            lock (_launches)
            {
                return _launches.Count;
            }
        }
    }

    private static BackupSuccess SuccessAt(DateTimeOffset started) => new("2026-12-11T06-00-00Z", started, started.AddMinutes(3), 10, 1000, 10, 1000, "raw");

    private void Write(BackupSuccess? success = null, BackupAttempt? attempt = null, BackupRunning? running = null) =>
        BackupStateStore.WriteState(Layout, new BackupState(BackupState.CurrentFormat, success, attempt, running));

    [Fact]
    public async Task ADueBackupIsLaunchedOnce_AsBackupIfDue_WithNoSeriesFlagAndTheSettingsItMustFind()
    {
        var check = await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning), (BackupKeys.MaxKbps, "500")), CancellationToken.None);

        check.Should().Be(BackupCheck.Launched);
        var spec = _launches.Should().ContainSingle().Subject;
        spec.Arguments.Should().Contain(["--backup", "--if-due"]);
        spec.Arguments.Should().NotContain(argument => argument == "--start-new-series" || argument == "--adopt-series" || argument == "--allow-same-volume" || argument == "--detach");
        spec.WorkingDirectory.Should().Be(_data.Path);
        spec.Environment.Should().Contain(new KeyValuePair<string, string>(BackupKeys.Directory, _share.Path))
            .And.Contain(new KeyValuePair<string, string>("COAI_DATA_DIR", _data.Path))
            .And.Contain(new KeyValuePair<string, string>(BackupKeys.MaxKbps, "500"));
    }

    [Fact]
    public async Task ARunningRecordLeftByADeadProcessDoesNotStopTheNextDueRun()
    {
        var left = new BackupRunning("2026-12-10T05-00-00Z", 999_999, Morning.AddDays(-1), 999_998, Morning.AddDays(-1), "copying", 3, 300, Morning.AddDays(-1), Morning.AddDays(-1));
        Write(success: SuccessAt(Morning.AddDays(-2)), running: left);
        BackupLease.IsHeld(Layout).Should().BeFalse("the dead run's process is gone and the kernel freed its lease");

        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.Launched);
    }

    [Fact]
    public async Task ALaunchThatThrowsEndsNothing_TheNextLookIsOnTime()
    {
        var clock = new ManualClock(Morning);
        var attempts = 0;
        var options = new BackupSchedulerOptions(BackupKit.Env(_data, _share), clock, new BackupPace(First, Every), Serilog.Core.Logger.None, (_, _) =>
        {
            attempts++;
            throw new InvalidOperationException("the launcher broke");
        });
        var ready = Task.CompletedTask;
        using var stop = new CancellationTokenSource();

        var run = BackupScheduler.RunInBackground(ready, options, stop.Token);
        await clock.WhenTimersAsync(1);
        clock.Advance(First);
        await BackupKit.Eventually(() => attempts == 1, "the first look");
        await clock.WhenTimersAsync(1);
        clock.Advance(Every);
        await BackupKit.Eventually(() => attempts == 2, "the look after a launcher that threw");

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
