using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S1.T5 of <c>research/PLAN_data_folder_backup.md</c> (D8): a restored folder STARTS with a right history. Sessions are created, changed and deleted between the snapshot of the database and the copy
/// of the files (the snapshot is taken first, the files after), the point is restored, and the REAL binary is started on the restored folder: <c>--log</c> gives every round once, and the
/// <c>status</c> tool loads every session — none is refused. A round whose file the snapshot did not yet know is written into the restored database by the restore's own pass
/// (<see cref="BackupRestoreRounds"/>), with the server's own projection.
/// </summary>
public sealed class ABackupRestoreStartScenarioTests
{
    private static readonly DateTime Started = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private const string Repo = "/repo/restore-start";

    private static SessionState State(string id, string branch) => new(id, Repo, branch, new PanelConfig()) { Stage = Stage.PlanReview };

    private static RoundRecord Round(int number) =>
        new("PlanReview", number, "approve", 0, "all clear", Started.AddMinutes(number)) { StartedUtc = Started.AddMinutes(number), Subject = "plan", Sha = "abc123" };

    /// <summary>The session file with the rounds of <paramref name="numbers"/>; and, unless <paramref name="fileOnly"/>, a database row for each, as the engine writes them.</summary>
    private static void Session(string data, string id, string branch, int[] numbers, bool fileOnly = false)
    {
        var rounds = numbers.Select(Round).ToList();
        new SessionStore(data).Save(new PersistedSession(State(id, branch), rounds) { OpenedUtc = Started });
        using var db = RoundsDb.Open(data, Serilog.Core.Logger.None)!;
        foreach (var round in fileOnly ? [] : rounds)
        {
            db.RecordRound(State(id, branch), round, [], new RoundContext("plan", "abc123"));
        }
    }

    private static void AddRoundToDatabaseOf(string data, string id, string branch, int number)
    {
        using var db = RoundsDb.Open(data, Serilog.Core.Logger.None)!;
        db.RecordRound(State(id, branch), Round(number), [], new RoundContext("plan", "abc123"));
    }

    private static string[] LoggedRounds(string folder)
    {
        var (code, stdout, stderr) = OneShotProcess.Run(folder, "--log");
        code.Should().Be(0, stderr);

        return [.. JsonDocument.Parse(stdout).RootElement.GetProperty("rounds").EnumerateArray()
            .Select(round => $"{round.GetProperty("sessionId").GetString()}:{round.GetProperty("number").GetInt32()}").Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task ARestoredFolderStartsWithEveryRoundOnce_AndNoSessionIsRefused()
    {
        var data = TempDir.For("bk-start-data-");
        var share = TempDir.For("bk-start-share-");
        using var output = TempDir.For("bk-start-out-");
        var settings = BackupKit.Settings(data, share);
        Session(data, "s-a", "branch-a", [1]);
        Session(data, "s-c", "branch-c", [1]);
        Session(data, "s-d", "branch-d", [1]);
        await BackupKit.StartSeries(settings);

        // Between the snapshot and the copy of the files: a session is created, one gains a round, one is deleted.
        var result = await BackupKit.Work(settings, BackupKit.Id(1), new BackupWorkerSeams(
            At: step =>
            {
                if (step != "snapshot")
                {
                    return;
                }

                Session(data, "s-b", "branch-b", [1]);
                Session(data, "s-c", "branch-c", [1, 2], fileOnly: false);
                File.Delete(new SessionStore(data).FileFor(Repo, "branch-d"));
            },
            IsCurrent: () => true,
            KnownDead: _ => true));
        result.Ok.Should().BeTrue(result.Sentence);
        var target = Path.Combine(output, "restored");

        var restored = await BackupRestore.RunAsync(new BackupRestoreRequest(settings.Home, string.Empty, target, string.Empty, false), TimeProvider.System, null, CancellationToken.None);

        restored.Result.Should().Be(BackupRestoreResult.Restored, restored.Sentence);
        LoggedRounds(target).Should().Equal(
            ["s-a:1", "s-b:1", "s-c:1", "s-c:2", "s-d:1"],
            "every round the sessions know and the snapshot knew, once: the session made after the snapshot and the round it gained are written from their files, the deleted session's round stays");

        var server = StdioServer.Start(target, "info", 1800, ("HOME", output.Path));
        try
        {
            await StdioServer.InitializeAsync(server, "bk-restore-start");
            foreach (var branch in new[] { "branch-a", "branch-b", "branch-c" })
            {
                var status = await StdioServer.Call(server, 2, "status", $"{{\"repoPath\":\"{Repo}\",\"branch\":\"{branch}\"}}");
                status.TryGetProperty("error", out _).Should().BeFalse($"the session of {branch} loads: {status}");
            }
        }
        finally
        {
            await StdioServer.StopAsync(server);
            server.Dispose();
        }

        data.Dispose();
        share.Dispose();
    }
}
