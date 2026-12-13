using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6.T3 of <c>research/PLAN_data_folder_backup.md</c> — <c>--backup-status</c> (D13): local files only, nothing made on disk, a <c>running</c> record with a free lease reads
/// <c>interrupted</c> and with a held lease <c>live</c>, and an unknown schedule word is shown rather than hidden.
/// </summary>
public sealed class BackupStatusModeTests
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

    private static Bed Make()
    {
        var data = TempDir.For("bk-stat-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);

        return new Bed(data, share);
    }

    private static (int Exit, JsonElement Out, List<string> Notes) Status(Bed bed, string[]? args = null, string folder = "", params (string, string)[] more)
    {
        using var output = new StringWriter();
        List<string> notes = [];
        var exit = BackupStatusMode.Run(args ?? [], BackupKit.Env(bed.Data, folder, more), output, notes.Add, TimeProvider.System);
        var text = output.ToString();

        return (exit, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone(), notes);
    }

    private static string Str(JsonElement answer, string name) => answer.TryGetProperty(name, out var value) ? value.GetString()! : string.Empty;

    private static BackupRunning Running(string id) => new(id, 1, DateTimeOffset.UnixEpoch, 2, DateTimeOffset.UnixEpoch, "copying", 3, 30, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    [Fact]
    public void ABareInstallationSaysNoFolderNothingDueAndNothingRunning_AndMakesNothingOnDisk()
    {
        using var bed = Make();
        var before = Directory.GetFileSystemEntries(bed.Data).Order(StringComparer.Ordinal).ToList();

        var (exit, answer, _) = Status(bed);

        exit.Should().Be(0);
        Str(answer, "schedule").Should().Be("daily");
        Str(answer, "run").Should().Be("none");
        answer.GetProperty("due").GetBoolean().Should().BeFalse();
        Str(answer, "dueReason").Should().Be(BackupHomeGuard.NoFolder);
        answer.GetProperty("hasSeries").GetBoolean().Should().BeFalse();
        Directory.GetFileSystemEntries(bed.Data).Order(StringComparer.Ordinal).Should().Equal(before, "a status makes no folder, not even backup/");
    }

    [Fact]
    public void ADataFolderThatIsNotThereIsNotMade()
    {
        using var parent = TempDir.For("bk-stat-");
        var data = Path.Combine(parent, "not-mounted");
        using var output = new StringWriter();

        var exit = BackupStatusMode.Run([], BackupKit.Env(data, string.Empty), output, _ => { }, TimeProvider.System);

        exit.Should().Be(0);
        Directory.Exists(data).Should().BeFalse();
        JsonDocument.Parse(output.ToString()).RootElement.GetProperty("run").GetString().Should().Be("none");
    }

    [Fact]
    public async Task AfterASeriesAndARunItShowsTheSeriesTheLastSuccessAndThatNothingIsDueYet()
    {
        using var bed = Make();
        await BackupKit.StartSeries(bed.Settings);
        await BackupSupervisor.RunAsync(
            new BackupSupervisorOptions(bed.Settings, BackupLimits.Default, TimeProvider.System, new BackupKit.InProcessHost(bed.Settings), _ => true, []), CancellationToken.None);

        var (_, answer, _) = Status(bed, folder: bed.Share);

        answer.GetProperty("hasSeries").GetBoolean().Should().BeTrue();
        Str(answer, "seriesId").Should().Be(BackupStateStore.ReadIdentity(bed.Layout)!.Id);
        Str(answer, "home").Should().Be(bed.Settings.Home);
        answer.GetProperty("lastSuccess").GetProperty("files").GetInt32().Should().BeGreaterThan(3);
        Str(answer.GetProperty("lastAttempt"), "result").Should().Be("done");
        answer.GetProperty("due").GetBoolean().Should().BeFalse();
        Str(answer, "run").Should().Be("none");
    }

    [Fact]
    public async Task ARunningRecordWithAFreeLeaseReadsInterrupted_AndWithAHeldLeaseLive()
    {
        using var bed = Make();
        await BackupKit.StartSeries(bed.Settings);
        BackupStateStore.WriteState(bed.Layout, new BackupState(BackupState.CurrentFormat, null, null, Running(BackupKit.Id(5))));

        var interrupted = Status(bed, folder: bed.Share).Out;
        using var holder = BackupLease.TryTake(bed.Layout);
        var live = Status(bed, folder: bed.Share).Out;

        Str(interrupted, "run").Should().Be("interrupted");
        Str(live, "run").Should().Be("live");
        live.GetProperty("running").GetProperty("phase").GetString().Should().Be("copying");
    }

    [Fact]
    public void AnUnknownScheduleWordIsShownWithItsProblem_AndTheExitIsStillZero()
    {
        using var bed = Make();

        var (exit, answer, _) = Status(bed, folder: bed.Share, more: (BackupKeys.Schedule, "hourly"));

        exit.Should().Be(0);
        Str(answer, "schedule").Should().Be("hourly");
        Str(answer, "problem").Should().Contain("hourly").And.Contain("every12h");
        answer.GetProperty("due").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void EverySettingThatStopsABackupIsAnswered_ExitZero_WithTheSentenceInTheJson()
    {
        using var bed = Make();

        var word = Status(bed, folder: bed.Share, more: (BackupKeys.Schedule, "hourly"));
        var overlap = Status(bed, folder: bed.Data);
        var speed = Status(bed, folder: bed.Share, more: (BackupKeys.MaxKbps, "fast"));

        word.Exit.Should().Be(0, "D13: a status request is never a failure, whatever the settings say");
        overlap.Exit.Should().Be(0);
        speed.Exit.Should().Be(0);
        Str(word.Out, "problem").Should().Contain("hourly");
        Str(overlap.Out, "problem").Should().NotBeEmpty();
        Str(speed.Out, "problem").Should().Contain("fast");
    }

    [Fact]
    public void ADueBackupIsSaidDue_WithTheReasonOfTheRule()
    {
        using var bed = Make();

        var (_, answer, _) = Status(bed, folder: bed.Share);

        answer.GetProperty("due").GetBoolean().Should().BeTrue();
        Str(answer, "dueReason").Should().NotBeEmpty();
    }

    [Fact]
    public void ABadArgumentIsExit65_NeverTheCodeOfAnOldBinary()
    {
        using var bed = Make();

        var (exit, _, notes) = Status(bed, ["--if-due"]);
        var (unknown, _, _) = Status(bed, ["--nope"]);

        exit.Should().Be(65);
        unknown.Should().Be(65);
        notes.Should().ContainSingle();
    }

    [Fact]
    public async Task TheStatusNeverOpensTheBackupFolder()
    {
        using var bed = Make();
        await BackupKit.StartSeries(bed.Settings);
        var unplugged = Path.Combine(bed.Share, "gone");

        var (exit, answer, _) = Status(bed, folder: unplugged);

        exit.Should().Be(0);
        Str(answer, "run").Should().Be("none");
        Directory.Exists(unplugged).Should().BeFalse("the folder is not made by looking at it");
    }
}
