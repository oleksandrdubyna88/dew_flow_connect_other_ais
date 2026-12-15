using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6.T5 of <c>research/PLAN_data_folder_backup.md</c> — <c>--backup</c> and <c>--backup-status</c> through the REAL binary, the way a person's scheduler runs them: a series, a first
/// backup with a live writer, a second run that copies only what changed, a slow folder that makes a second run exit 75, and a killed run that reads <c>interrupted</c>.
/// Every folder is a temp folder named to the child; only processes this test started are ever killed, by their own handle.
/// </summary>
public sealed class ABackupCliScenarioTests : IDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(2);

    private readonly TempDir _data = TempDir.For("bk-cli-data-");

    private readonly TempDir _share = TempDir.For("bk-cli-share-");

    private readonly TempDir _home = TempDir.For("bk-cli-home-");

    public ABackupCliScenarioTests() => BackupKit.Seed(_data);

    public void Dispose()
    {
        _data.Dispose();
        _share.Dispose();
        _home.Dispose();
    }

    private BackupSettings Settings => BackupKit.Settings(_data, _share);

    private ProcessStartInfo Info(string[] args, int kbps = 0)
    {
        var info = OneShotProcess.StartInfo(_data, args);
        foreach (var name in info.Environment.Keys.Where(key => key.StartsWith("COAI_BACKUP", StringComparison.Ordinal)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment[BackupKeys.Directory] = _share;
        if (kbps > 0)
        {
            info.Environment[BackupKeys.MaxKbps] = kbps.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        info.Environment["HOME"] = _home;

        return info;
    }

    private (int Code, JsonElement Out, string Err) Run(params string[] args)
    {
        var (code, stdout, stderr) = OneShotProcess.Run(Info(args), Deadline);

        return (code, JsonDocument.Parse(stdout).RootElement.Clone(), stderr);
    }

    private static string Str(JsonElement answer, string name) => answer.TryGetProperty(name, out var value) ? value.GetString()! : string.Empty;

    private void StartSeries()
    {
        var (code, answer, err) = Run("--backup", "--start-new-series", "--allow-same-volume");

        code.Should().Be(0, err);
        Str(answer, "result").Should().Be("series");
    }

    [Fact]
    public async Task AFirstBackupWithALiveWriter_ThenASecondThatCopiesOnlyWhatChanged()
    {
        StartSeries();
        using var stop = new CancellationTokenSource();
        var writer = Task.Run(() => KeepWriting(stop.Token));

        var first = Run("--backup");
        await stop.CancelAsync();
        await writer;

        first.Code.Should().Be(0, first.Err);
        Str(first.Out, "result").Should().Be("done");
        first.Out.GetProperty("copiedFiles").GetInt32().Should().Be(first.Out.GetProperty("files").GetInt32());
        BackupKit.Points(Settings).Should().Equal(Str(first.Out, "runId"));
        Directory.GetDirectories(Settings.Home).Select(Path.GetFileName).Should().OnlyContain(name => !name!.EndsWith(".partial", StringComparison.Ordinal));

        BackupKit.Put(_data, "sessions/c.json", "{\"c\":3}");
        await Task.Delay(1100);
        var second = Run("--backup");

        second.Code.Should().Be(0, second.Err);
        var copied = second.Out.GetProperty("copiedFiles").GetInt32();
        copied.Should().BeGreaterThanOrEqualTo(1).And.BeLessThan(second.Out.GetProperty("files").GetInt32());
        second.Out.GetProperty("copiedBytes").GetInt64().Should().BeLessThan(second.Out.GetProperty("bytes").GetInt64());
        BackupKit.Points(Settings).Should().HaveCount(2);
        BackupKit.FilesOf(Settings, Str(second.Out, "runId")).Should().Contain("sessions/c.json", "the new file is stored in the new point; the unchanged ones are carried from the first");
        BackupKit.FilesOf(Settings, Str(second.Out, "runId")).Should().NotContain(file => file.StartsWith("keys/", StringComparison.Ordinal) || file.StartsWith("servers/", StringComparison.Ordinal));
    }

    [Fact]
    public void TheStatusAnswersFromLocalFiles_BeforeAndAfter()
    {
        var before = Run("--backup-status");
        StartSeries();
        var run = Run("--backup");
        var after = Run("--backup-status");

        before.Code.Should().Be(0);
        Str(before.Out, "run").Should().Be("none");
        before.Out.GetProperty("hasSeries").GetBoolean().Should().BeFalse();
        run.Code.Should().Be(0, run.Err);
        after.Code.Should().Be(0);
        after.Out.GetProperty("hasSeries").GetBoolean().Should().BeTrue();
        after.Out.GetProperty("lastSuccess").GetProperty("id").GetString().Should().Be(Str(run.Out, "runId"));
        after.Out.GetProperty("due").GetBoolean().Should().BeFalse();
        Str(after.Out, "run").Should().Be("none");
    }

    [Fact]
    public async Task ASlowFolderMakesASecondRunExit75_AndAKilledRunReadsInterrupted_ThenTheNextRunRecovers()
    {
        StartSeries();
        File.WriteAllBytes(Path.Combine(_data, "sessions", "big.bin"), System.Security.Cryptography.RandomNumberGenerator.GetBytes(400_000));
        using var slow = Process.Start(Info(["--backup"], kbps: 20))!;
        var drained = Task.WhenAll(slow.StandardOutput.ReadToEndAsync(), slow.StandardError.ReadToEndAsync());
        try
        {
            WaitFor(() => Str(Run("--backup-status").Out, "run") == "live", "the slow run to take its lease");

            var second = Run("--backup");

            second.Code.Should().Be(75, second.Err);
            Str(second.Out, "result").Should().Be("held");
        }
        finally
        {
            slow.Kill(entireProcessTree: true);
            slow.WaitForExit(10_000).Should().BeTrue("the run this test started was killed by its own handle");
            await Task.WhenAny(drained, Task.Delay(10_000));
        }

        WaitFor(() => Str(Run("--backup-status").Out, "run") == "interrupted", "the killed run to read interrupted");
        var recovered = Run("--backup");

        recovered.Code.Should().Be(0, recovered.Err);
        Str(Run("--backup-status").Out, "run").Should().Be("none");
        BackupKit.Points(Settings).Should().Equal(Str(recovered.Out, "runId"));
    }

    [Fact]
    public void ABadArgumentAndAnUnknownScheduleNeverAnswerLikeAnOldBinary()
    {
        var bad = OneShotProcess.Run(Info(["--backup", "--nope"]), Deadline);
        var info = Info(["--backup"]);
        info.Environment[BackupKeys.Schedule] = "hourly";
        var schedule = OneShotProcess.Run(info, Deadline);

        bad.Code.Should().Be(65).And.NotBe(64);
        schedule.Code.Should().Be(78);
        schedule.Out.Should().Contain("unknown-schedule");
        Directory.Exists(Path.Combine(_data, "backup")).Should().BeFalse("a refusal makes nothing");
    }

    [Fact]
    public void TheFeaturesListNamesTheBackup()
    {
        var (code, stdout, _) = OneShotProcess.Run(_data, "--features");

        code.Should().Be(0);
        stdout.Should().Contain("dataBackup");
    }

    private static void WaitFor(Func<bool> condition, string what)
    {
        var until = DateTime.UtcNow.AddSeconds(60);
        while (!condition())
        {
            DateTime.UtcNow.Should().BeBefore(until, $"gave up waiting for {what}");
            Thread.Sleep(300);
        }
    }

    /// <summary>A live writer: rows into the database and lines onto the ledger for as long as the backup runs.</summary>
    private void KeepWriting(CancellationToken stop)
    {
        var db = Path.Combine(_data, "coai.db");
        while (!stop.IsCancellationRequested)
        {
            using var connection = new SqliteConnection($"Data Source={db};Pooling=False;Default Timeout=30");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO rows (pad) VALUES (randomblob(2000))";
            command.ExecuteNonQuery();
            File.AppendAllText(Path.Combine(_data, "usage.jsonl"), "{\"u\":2}\n");
            Thread.Sleep(50);
        }
    }
}
