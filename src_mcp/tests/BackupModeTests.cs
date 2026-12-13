using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6.T1 of <c>research/PLAN_data_folder_backup.md</c> — <c>--backup</c> in this process (D13): the one JSON object on stdout, the exit codes (never 64), the refusals of the
/// settings, <c>--if-due</c>, the lease, the two presses, and the worker the supervisor starts. The real binary has its own scenario (<c>ABackupCliScenarioTests</c>).
/// </summary>
public sealed class BackupModeTests
{
    private sealed record Bed(TempDir Data, TempDir Share) : IDisposable
    {
        public BackupSettings Settings => BackupKit.Settings(Data, Share);

        public BackupLayout Layout => new(Data);

        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private sealed record Ran(int Exit, JsonElement Out, string Stdout, List<string> Notes);

    private static Bed Make(bool seed = true)
    {
        var data = TempDir.For("bk-mode-");
        var share = TempDir.For("bk-share-");
        if (seed)
        {
            BackupKit.Seed(data);
        }

        return new Bed(data, share);
    }

    private static async Task<Ran> Run(Bed bed, string[] args, BackupModeSeams? seams = null, string? folder = null, params (string, string)[] more)
    {
        using var output = new StringWriter();
        List<string> notes = [];
        var exit = await BackupMode.RunAsync(args, BackupKit.Env(bed.Data, folder ?? bed.Share, more), output, notes.Add, TimeProvider.System, CancellationToken.None, seams);
        var text = output.ToString().Trim();

        return new Ran(exit, JsonDocument.Parse(text).RootElement.Clone(), text, notes);
    }

    private static BackupModeSeams InProcess(Bed bed, BackupWorkerSeams? worker = null) =>
        new(Host: new BackupKit.InProcessHost(bed.Settings, worker), Folder: BackupKit.Seams());

    private static async Task Series(Bed bed) => await BackupKit.StartSeries(bed.Settings);

    private static string Str(JsonElement answer, string name) => answer.TryGetProperty(name, out var value) ? value.GetString()! : string.Empty;

    // ---------- a run ----------

    [Fact]
    public async Task ARunPrintsOneObjectWithItsCounts_AndExitsZero()
    {
        using var bed = Make();
        await Series(bed);

        var ran = await Run(bed, [], InProcess(bed));

        ran.Exit.Should().Be(0, string.Join(' ', ran.Notes));
        Str(ran.Out, "result").Should().Be("done");
        Str(ran.Out, "runId").Should().NotBeEmpty();
        ran.Out.GetProperty("files").GetInt32().Should().BeGreaterThan(3);
        ran.Out.GetProperty("copiedFiles").GetInt32().Should().Be(ran.Out.GetProperty("files").GetInt32());
        Str(ran.Out, "databaseEncoding").Should().Be("gzip");
        BackupKit.Points(bed.Settings).Should().Equal(Str(ran.Out, "runId"));
    }

    [Fact]
    public async Task IfDueRunsTheFirstTime_AndSaysNothingIsDueRightAfter_WithNoSecondRun()
    {
        using var bed = Make();
        await Series(bed);
        var host = new BackupKit.InProcessHost(bed.Settings);
        var seams = new BackupModeSeams(Host: host, Folder: BackupKit.Seams());

        var first = await Run(bed, ["--if-due"], seams);
        var second = await Run(bed, ["--if-due"], seams);

        Str(first.Out, "result").Should().Be("done");
        second.Exit.Should().Be(0);
        Str(second.Out, "result").Should().Be("nothingDue");
        host.Starts.Should().Be(1);
    }

    [Fact]
    public async Task AScheduleThatIsOffOrNoFolderIsAQuietAnswerForAScheduledRun_NotAFailure()
    {
        using var bed = Make();
        await Series(bed);

        var off = await Run(bed, ["--if-due"], InProcess(bed), more: (BackupKeys.Schedule, "off"));
        var none = await Run(bed, ["--if-due"], InProcess(bed), folder: string.Empty);

        off.Exit.Should().Be(0);
        Str(off.Out, "reason").Should().Be("off");
        none.Exit.Should().Be(0);
        Str(none.Out, "reason").Should().Be(BackupHomeGuard.NoFolder);
    }

    [Fact]
    public async Task ARunThatIsAskedForByAPersonRunsEvenWhenTheScheduleIsOff()
    {
        using var bed = Make();
        await Series(bed);

        var ran = await Run(bed, [], InProcess(bed), more: (BackupKeys.Schedule, "off"));

        ran.Exit.Should().Be(0, string.Join(' ', ran.Notes));
        Str(ran.Out, "result").Should().Be("done");
    }

    [Fact]
    public async Task AHeldLeaseIsExit75_WithItsSentenceOnStderr()
    {
        using var bed = Make();
        await Series(bed);
        using var holder = BackupLease.TryTake(bed.Layout);

        var ran = await Run(bed, [], InProcess(bed));

        ran.Exit.Should().Be(75);
        Str(ran.Out, "result").Should().Be("held");
        ran.Notes.Should().ContainSingle().Which.Should().Contain("running");
    }

    [Fact]
    public async Task AFailedRunIsExit74_WithTheReasonWordAndItsSentence()
    {
        using var bed = Make();
        await Series(bed);
        Directory.Delete(bed.Settings.Home, recursive: true);

        var ran = await Run(bed, [], InProcess(bed));

        ran.Exit.Should().Be(74);
        Str(ran.Out, "result").Should().Be("failed");
        Str(ran.Out, "reason").Should().Be(BackupHomeGuard.HomeVanished);
        ran.Notes.Should().ContainSingle();
    }

    // ---------- the settings ----------

    [Fact]
    public async Task NoFolderNoSeriesAndNoDataFolderAreExit78()
    {
        using var bed = Make();

        var noFolder = await Run(bed, [], InProcess(bed), folder: string.Empty);
        var noSeries = await Run(bed, [], InProcess(bed));

        noFolder.Exit.Should().Be(78);
        Str(noFolder.Out, "reason").Should().Be(BackupHomeGuard.NoFolder);
        noSeries.Exit.Should().Be(78);
        Str(noSeries.Out, "reason").Should().Be(BackupHomeGuard.NoSeries);
    }

    [Fact]
    public async Task AnUnknownScheduleWordIsExit78_AndTheSentenceListsTheLegalWords()
    {
        using var bed = Make();

        var ran = await Run(bed, [], InProcess(bed), more: (BackupKeys.Schedule, "hourly"));

        ran.Exit.Should().Be(78);
        Str(ran.Out, "reason").Should().Be("unknown-schedule");
        Str(ran.Out, "sentence").Should().Contain("hourly").And.Contain("off").And.Contain("daily").And.Contain("every12h");
    }

    [Fact]
    public async Task AnUnknownScheduleWordIsExit78ForEveryBackupMode()
    {
        using var bed = Make();
        string[][] modes = [["--detach"], ["--start-new-series"], ["--adopt-series"], ["--if-due"]];

        foreach (var mode in modes)
        {
            var ran = await Run(bed, mode, InProcess(bed), more: (BackupKeys.Schedule, "hourly"));

            ran.Exit.Should().Be(78, string.Join(' ', mode));
            Str(ran.Out, "reason").Should().Be("unknown-schedule", string.Join(' ', mode));
        }
    }

    [Fact]
    public async Task ABadSpeedCapAndAFolderThatHoldsTheDataAreExit78()
    {
        using var bed = Make();

        var speed = await Run(bed, [], InProcess(bed), more: (BackupKeys.MaxKbps, "fast"));
        var overlap = await Run(bed, [], InProcess(bed), folder: bed.Data);

        speed.Exit.Should().Be(78);
        Str(speed.Out, "reason").Should().Be("bad-speed-cap");
        overlap.Exit.Should().Be(78);
        Str(overlap.Out, "reason").Should().Be("folder-overlaps-data");
    }

    [Fact]
    public async Task TheFlagsDataDirAndToStandOverTheEnvironment()
    {
        using var bed = Make();
        using var other = TempDir.For("bk-share2-");
        await Series(bed);
        var series2 = BackupKit.Settings(bed.Data, other);
        await BackupKit.StartSeries(series2);

        using var output = new StringWriter();
        var exit = await BackupMode.RunAsync(
            ["--to", other.Path, "--data-dir", bed.Data.Path], BackupKit.Env("/not/there", "/not/here"), output, _ => { }, TimeProvider.System, CancellationToken.None,
            new BackupModeSeams(Host: new BackupKit.InProcessHost(series2), Folder: BackupKit.Seams()));

        exit.Should().Be(0, output.ToString());
        BackupKit.Points(series2).Should().HaveCount(1);
    }

    // ---------- arguments and the codes that are never 64 ----------

    [Theory]
    [InlineData("--nope")]
    [InlineData("--if-due", "--if-due")]
    [InlineData("--allow-same-volume")]
    [InlineData("--worker")]
    [InlineData("--start-new-series", "--adopt-series")]
    public async Task ABadArgumentIsExit65_WithASentence_AndNeverTheCodeOfAnOldBinary(params string[] args)
    {
        using var bed = Make();
        using var output = new StringWriter();
        List<string> notes = [];

        var exit = await BackupMode.RunAsync(args, BackupKit.Env(bed.Data, bed.Share), output, notes.Add, TimeProvider.System, CancellationToken.None);

        exit.Should().Be(65).And.NotBe(64);
        notes.Should().ContainSingle();
    }

    // ---------- the two presses ----------

    [Fact]
    public async Task StartNewSeriesOnTheSameDiskIsRefusedWithAWord_AndTheFlagAllowsIt()
    {
        using var bed = Make();

        var refused = await Run(bed, ["--start-new-series"], InProcess(bed));
        var allowed = await Run(bed, ["--start-new-series", "--allow-same-volume"], InProcess(bed));

        refused.Exit.Should().Be(78);
        Str(refused.Out, "result").Should().Be("sameVolume");
        allowed.Exit.Should().Be(0);
        Str(allowed.Out, "result").Should().Be("series");
        Str(allowed.Out, "seriesId").Should().Be(BackupStateStore.ReadIdentity(bed.Layout)!.Id);
        Str(allowed.Out, "home").Should().Be(bed.Settings.Home);
        Directory.GetFileSystemEntries(bed.Settings.Home).Select(Path.GetFileName).Should().ContainSingle().Which.Should().Be(BackupHomeMarker.FileName, "a press copies no data");
    }

    [Fact]
    public async Task StartingASeriesTwiceIsExit78OtherInstallation_AMissingFolderIs74_AndAHeldLeaseIs75()
    {
        using var bed = Make();
        await Run(bed, ["--start-new-series", "--allow-same-volume"], InProcess(bed));

        var again = await Run(bed, ["--start-new-series", "--allow-same-volume"], InProcess(bed));
        var missing = await Run(bed, ["--start-new-series", "--allow-same-volume"], InProcess(bed), folder: Path.Combine(bed.Share, "unplugged"));
        using var holder = BackupLease.TryTake(bed.Layout);
        var held = await Run(bed, ["--adopt-series"], InProcess(bed));

        again.Exit.Should().Be(78);
        Str(again.Out, "reason").Should().Be(BackupHomeGuard.OtherInstallation);
        missing.Exit.Should().Be(74);
        Str(missing.Out, "reason").Should().Be(BackupHomeGuard.FolderMissing);
        held.Exit.Should().Be(75);
    }

    [Fact]
    public async Task AdoptSeriesContinuesTheSeriesAHomeAlreadyHolds()
    {
        using var bed = Make();
        await Series(bed);
        await Run(bed, [], InProcess(bed));
        File.Delete(bed.Layout.Identity);

        var adopted = await Run(bed, ["--adopt-series"], InProcess(bed));
        var next = await Run(bed, [], InProcess(bed));

        adopted.Exit.Should().Be(0, string.Join(' ', adopted.Notes));
        Str(adopted.Out, "result").Should().Be("series");
        next.Exit.Should().Be(0);
        BackupKit.Points(bed.Settings).Should().HaveCount(2);
    }

    [Fact]
    public async Task AdoptingAHomeWithNoRestorePointIsExit78()
    {
        using var bed = Make();
        await Series(bed);
        File.Delete(bed.Layout.Identity);

        var adopted = await Run(bed, ["--adopt-series"], InProcess(bed));

        adopted.Exit.Should().Be(78);
        Str(adopted.Out, "reason").Should().Be(BackupSeries.NoRestorePoint);
    }

    // ---------- the worker the supervisor starts ----------

    [Fact]
    public async Task TheWorkerModeMakesTheRestorePointOfItsRunId_AndSaysHowItEnded()
    {
        using var bed = Make();
        await Series(bed);
        var run = BackupKit.Id(7);
        var started = DateTimeOffset.UtcNow;
        BackupStateStore.WriteState(bed.Layout, new BackupState(BackupState.CurrentFormat, null, null, new BackupRunning(run, Environment.ProcessId, started, 0, default, "starting", 0, 0, started, started)));

        var ran = await Run(bed, ["--worker", "--run-id", run], new BackupModeSeams(Folder: BackupKit.Seams()));

        ran.Exit.Should().Be(0, string.Join(' ', ran.Notes));
        Str(ran.Out, "runId").Should().Be(run);
        BackupKit.Points(bed.Settings).Should().Equal(run);
        BackupStateStore.ReadProgress(bed.Layout, run)!.Result!.Ok.Should().BeTrue();
    }

    [Fact]
    public async Task TheWorkerModeOfARunThatIsNotTheCurrentOneStopsAndFails()
    {
        using var bed = Make();
        await Series(bed);

        var ran = await Run(bed, ["--worker", "--run-id", BackupKit.Id(7)], new BackupModeSeams(Folder: BackupKit.Seams()));

        ran.Exit.Should().Be(74);
        Str(ran.Out, "reason").Should().Be(BackupWorker.Superseded);
        BackupKit.Points(bed.Settings).Should().BeEmpty();
    }
}
