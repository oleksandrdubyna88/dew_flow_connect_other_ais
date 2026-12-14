using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E2.S2 of <c>research/PLAN_data_folder_backup.md</c> (D6, the cornerstone) — a due backup never delays the start. The REAL binary is started with a backup due: <c>initialize</c> answers inside
/// ten seconds and a tool call answers, first with the backup folder missing, then with a folder slowed by <c>COAI_BACKUP_MAX_KBPS</c> while <c>--backup-status</c> says a run is live. The
/// scheduler's first look is moved to one second after the start is ready by <c>COAI_BACKUP_FIRST_CHECK_SECONDS</c>, so a run really is launched while the client talks to the server.
/// Only the server this test started is ever ended, by its own handle; the detached run ends by itself and the test waits for it before it deletes a folder.
/// </summary>
public sealed class TheBackupNeverDelaysTheStartTests : IDisposable
{
    private static readonly TimeSpan StartBudget = TimeSpan.FromSeconds(10);

    private readonly TempDir _data = TempDir.For("bk-start-data-");

    private readonly TempDir _share = TempDir.For("bk-start-share-");

    private readonly TempDir _home = TempDir.For("bk-start-home-");

    public TheBackupNeverDelaysTheStartTests()
    {
        BackupKit.Seed(_data);
        var big = new byte[700 * 1024];
        new Random(7).NextBytes(big);
        File.WriteAllBytes(_data.At("sessions", "big.json"), big);
    }

    public void Dispose()
    {
        _data.Dispose();
        _share.Dispose();
        _home.Dispose();
    }

    private ProcessStartInfo Info(params string[] args)
    {
        var info = OneShotProcess.StartInfo(_data, args);
        info.Environment[BackupKeys.Directory] = _share;
        info.Environment["HOME"] = _home;

        return info;
    }

    private JsonElement Status()
    {
        var (_, stdout, _) = OneShotProcess.Run(Info("--backup-status"), TimeSpan.FromSeconds(30));

        return JsonDocument.Parse(stdout).RootElement.Clone();
    }

    private void StartSeries()
    {
        var (code, stdout, stderr) = OneShotProcess.Run(Info("--backup", "--start-new-series", "--allow-same-volume"), TimeSpan.FromMinutes(1));

        code.Should().Be(0, stderr);
        JsonDocument.Parse(stdout).RootElement.GetProperty("result").GetString().Should().Be("series", stdout);
    }

    private Process Serve(params (string Name, string Value)[] more) =>
        StdioServer.Start(_data, "info", 1800, [(BackupKeys.Directory, _share.Path), (BackupPace.FirstKey, "1"), ("HOME", _home.Path), .. more]);

    private static async Task<TimeSpan> InitializeTimed(Process server)
    {
        var watch = Stopwatch.StartNew();
        await StdioServer.InitializeAsync(server, "bk-start");

        return watch.Elapsed;
    }

    private static async Task AToolCallAnswers(Process server)
    {
        var answer = await StdioServer.Call(server, 2, "providers", "{}", timeoutSeconds: 30);

        answer.ValueKind.Should().NotBe(JsonValueKind.Undefined, "a tool call answers while a backup is due or running");
    }

    /// <summary>
    /// Ends the server this test started and nothing else. <see cref="StdioServer.StopAsync"/> ends the whole tree, and on Windows a process tree is the parent-pid chain, which the detached run (a child of the server
    /// that broke away from its job, not from its parent) is in: the run the test waits to see finish would be killed with the server and left as an interrupted record, never done.
    /// </summary>
    private static async Task StopTheServerOnly(Process server)
    {
        server.Kill(entireProcessTree: false);
        await server.WaitForExitAsync();
    }

    private async Task WaitUntilNoRunIsLive()
    {
        await BackupKit.Eventually(() => Status().GetProperty("run").GetString() == "none", "the detached run to end", seconds: 120);
    }

    [Fact]
    public async Task ADueBackupWithTheFolderMissing_DoesNotSlowTheStart_AndTheRunIsLaunchedAndFails()
    {
        StartSeries();
        Directory.Delete(_share, recursive: true);
        Status().GetProperty("due").GetBoolean().Should().BeTrue("no backup was ever made, so one is due");

        using var server = Serve();
        try
        {
            (await InitializeTimed(server)).Should().BeLessThan(StartBudget, "the backup runs after the start, in a process of its own");
            await AToolCallAnswers(server);

            await BackupKit.Eventually(() => Status().TryGetProperty("lastAttempt", out var last) && last.ValueKind == JsonValueKind.Object, "the scheduled run to leave an attempt", seconds: 60);
            var attempt = Status().GetProperty("lastAttempt");
            attempt.GetProperty("result").GetString().Should().Be("failed");
            attempt.GetProperty("reason").GetString().Should().BeOneOf("folder-missing", "home-vanished", "folder-not-writable");
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }

        await WaitUntilNoRunIsLive();
    }

    [Fact]
    public async Task ASlowFolder_DoesNotSlowTheStart_AndTheStatusSaysARunIsLive()
    {
        StartSeries();

        using var server = Serve((BackupKeys.MaxKbps, "50"));
        try
        {
            await BackupKit.Eventually(() => Status().GetProperty("run").GetString() == "live", "the scheduled run to be live", seconds: 60);

            (await InitializeTimed(server)).Should().BeLessThan(StartBudget, "a run that is live must not hold the start");
            await AToolCallAnswers(server);
            Status().GetProperty("run").GetString().Should().Be("live", "the run was still going while the server answered");
        }
        finally
        {
            await StopTheServerOnly(server);
        }

        await WaitUntilNoRunIsLive();
        Status().GetProperty("lastSuccess").ValueKind.Should().Be(JsonValueKind.Object, "the slow run finished by itself");
    }
}
