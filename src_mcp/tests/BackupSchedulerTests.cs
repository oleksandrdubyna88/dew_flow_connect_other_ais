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

    private static BackupAttempt FailureEndedAt(DateTimeOffset ended) => new("2026-12-11T08-30-00Z", BackupAttempt.Failed, "folder-missing", "gone", ended.AddMinutes(-1), ended, 1);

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
    public async Task ABackupThatIsNotDueIsNotLaunched()
    {
        Write(success: SuccessAt(Morning.AddHours(-2)));

        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.NotDue);
        Launches.Should().Be(0, "a backup that started earlier this backup day is not due again");
    }

    [Fact]
    public async Task AFailureAnHourAgoHoldsTheNextRunBack_AndOneLongerAgoDoesNot()
    {
        Write(success: SuccessAt(Morning.AddDays(-2)), attempt: FailureEndedAt(Morning.AddMinutes(-20)));
        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.NotDue);

        Write(success: SuccessAt(Morning.AddDays(-2)), attempt: FailureEndedAt(Morning.AddMinutes(-90)));
        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.Launched);
    }

    [Theory]
    [InlineData("off", true)]
    [InlineData("daily", false)]
    public async Task AScheduleThatIsOff_OrNoFolder_RunsNothing(string schedule, bool hasFolder)
    {
        var env = BackupKit.Env(_data, hasFolder ? _share : string.Empty, (BackupKeys.Schedule, schedule));
        var options = new BackupSchedulerOptions(env, new ManualClock(Morning), new BackupPace(First, Every), Serilog.Core.Logger.None, (spec, _) => { _launches.Add(spec); return Task.FromResult(_answer); });

        (await BackupScheduler.CheckOnceAsync(options, CancellationToken.None)).Should().Be(BackupCheck.NothingToRun);
        _launches.Should().BeEmpty();
    }

    [Fact]
    public async Task AnUnknownScheduleWordRunsNothing_NeverReadAsDaily()
    {
        var check = await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning), (BackupKeys.Schedule, "weekly")), CancellationToken.None);

        check.Should().Be(BackupCheck.Refused);
        _launches.Should().BeEmpty();
    }

    [Fact]
    public async Task ALiveRunHoldsTheLease_SoNothingIsLaunched()
    {
        using var lease = BackupLease.TryTake(Layout);
        lease.Should().NotBeNull();

        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.Held);
        _launches.Should().BeEmpty();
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
    public async Task AFailedLaunchIsAnAnswerAndNotAThrow()
    {
        _answer = new DetachResult(false, string.Empty, string.Empty, "systemd-run: exit 1");

        (await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning)), CancellationToken.None)).Should().Be(BackupCheck.LaunchFailed);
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

    [Fact]
    public async Task NothingIsLookedAtBeforeTheStartIsReady_ThenOnceAfterTheDelay_ThenEveryThirtyMinutes_AndServingEndingStopsIt()
    {
        var clock = new ManualClock(Morning);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stop = new CancellationTokenSource();

        var run = BackupScheduler.RunInBackground(ready.Task, Options(clock), stop.Token);

        await Task.Delay(100);
        clock.ActiveTimers.Should().Be(0, "no delay is armed until the start is ready");
        Launches.Should().Be(0);

        ready.SetResult();
        await clock.WhenTimersAsync(1);
        clock.Advance(First - TimeSpan.FromSeconds(1));
        await Task.Delay(100);
        Launches.Should().Be(0, "the first look is after the delay");

        clock.Advance(TimeSpan.FromSeconds(1));
        await BackupKit.Eventually(() => Launches == 1, "the first look after the delay");

        await clock.WhenTimersAsync(1);
        clock.Advance(Every - TimeSpan.FromSeconds(1));
        await Task.Delay(100);
        Launches.Should().Be(1);

        clock.Advance(TimeSpan.FromSeconds(1));
        await BackupKit.Eventually(() => Launches == 2, "the look half an hour later");

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        clock.ActiveTimers.Should().Be(0, "serving ending leaves no timer armed");
    }

    [Fact]
    public async Task AStartThatNeverSucceedsEndsTheSchedulerWithoutALook()
    {
        var clock = new ManualClock(Morning);
        var failed = Task.FromException(new InvalidOperationException("the start failed"));

        await BackupScheduler.RunInBackground(failed, Options(clock), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Launches.Should().Be(0);
        clock.ActiveTimers.Should().Be(0);
    }

    [Fact]
    public async Task ServingEndingBeforeTheStartIsReadyEndsTheScheduler()
    {
        using var stop = new CancellationTokenSource();
        var run = BackupScheduler.RunInBackground(new TaskCompletionSource().Task, Options(new ManualClock(Morning)), stop.Token);

        await stop.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(10));
        Launches.Should().Be(0);
    }

    [Fact]
    public void NoCodeOfTheServingProcessOpensTheBackupFolder()
    {
        // What a serving process runs for a backup: the scheduler, its pace, how it describes the launch, and the readers they call. None may name the folder or the home.
        string[] served =
        [
            "src_mcp/src/Server/Backup/BackupScheduler.cs", "src_mcp/src/Server/Backup/BackupPace.cs", "src_mcp/src/Server/Backup/BackupLaunch.cs",
            "src_mcp/src/Server/Backup/BackupDue.cs", "src_mcp/src/Server/Backup/BackupLease.cs", "src_mcp/src/Server/Backup/BackupStateStore.cs",
        ];
        string[] opensIt = [".Folder", ".Home", "BackupFolderSeams", "BackupHomeGuard", "BackupSeries", "BackupSupervisor", "BackupWorker", "BackupRetention", "BackupSet", "BackupFileCopy", "BackupPublisher"];

        foreach (var file in served)
        {
            var code = ProductionSources.CodeOf(file);
            code.Should().NotBeNullOrEmpty($"{file} is the code this test judges");
            foreach (var name in opensIt)
            {
                System.Text.RegularExpressions.Regex.IsMatch(code, System.Text.RegularExpressions.Regex.Escape(name) + "(?![A-Za-z0-9_])").Should().BeFalse($"{file} must not touch the backup folder: it names {name}");
            }
        }
    }

    [Fact]
    public async Task AFolderThatIsNotThere_IsNeverLookedAt_NorMade()
    {
        var missing = Path.Combine(_share, "not-mounted", "backups");

        var check = await BackupScheduler.CheckOnceAsync(Options(new ManualClock(Morning), (BackupKeys.Directory, missing)), CancellationToken.None);

        check.Should().Be(BackupCheck.Launched, "the child tells what the folder is; the serving process does not ask");
        Directory.Exists(Path.GetDirectoryName(missing)).Should().BeFalse("nothing is made on the share");
    }
}

/// <summary>E2.S1.T1 — how often a serving process looks: 2 to 3 minutes after the start is ready, then every 30 minutes; two environment keys move them for a test.</summary>
public sealed class BackupPaceTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] pairs) => name => pairs.Where(pair => pair.Name == name).Select(pair => pair.Value).FirstOrDefault();

    [Theory]
    [InlineData(0, 120)]
    [InlineData(37, 157)]
    [InlineData(60, 180)]
    public void TheFirstLookIsTwoToThreeMinutesAfterReady_ByTheJitterAddedToTwoMinutes(int jitter, int expectedSeconds)
    {
        var pace = BackupPace.From(Env(), () => jitter);

        pace.FirstCheck.Should().Be(TimeSpan.FromSeconds(expectedSeconds));
        pace.Every.Should().Be(TimeSpan.FromMinutes(30));
    }

    [Fact]
    public void TheJitterIsDrawnOnceAndOnlyWhenNothingFixesTheDelay()
    {
        var drawn = 0;

        BackupPace.From(Env((BackupPace.FirstKey, "5")), () => { drawn++; return 0; }).FirstCheck.Should().Be(TimeSpan.FromSeconds(5));
        drawn.Should().Be(0);
    }

    [Theory]
    [InlineData("0", 120)]
    [InlineData("-4", 120)]
    [InlineData("soon", 120)]
    [InlineData("99999", 3600)]
    public void TheFirstLookKeyIsClamped_AndJunkIsTheDefault(string value, int expectedSeconds)
    {
        BackupPace.From(Env((BackupPace.FirstKey, value)), () => 0).FirstCheck.Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Theory]
    [InlineData("1", 10)]
    [InlineData("45", 45)]
    [InlineData("junk", 1800)]
    [InlineData("1000000", 86_400)]
    public void TheCadenceKeyIsClamped_AndJunkIsThirtyMinutes(string value, int expectedSeconds)
    {
        BackupPace.From(Env((BackupPace.EveryKey, value)), () => 0).Every.Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }
}
