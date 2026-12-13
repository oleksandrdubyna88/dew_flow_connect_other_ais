using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupByHandKit;

namespace CoaiMcp.Tests;

/// <summary>
/// Plan gate finding 5 (D16 of <c>research/PLAN_data_folder_backup.md</c>): a restore by hand must repair the rounds too. A backup takes the database snapshot first and the session files after it, so
/// a restored session file can hold a round the restored database does not; the command repairs that before it puts the folder in place. By hand there is one more step that does the same on any
/// folder — <c>coai-mcp --backup-restore --repair-rounds &lt;data folder&gt;</c> — which the script runs (when <c>coai-mcp</c> is on the path) or names.
/// </summary>
public sealed class BackupRepairRoundsTests
{
    private static readonly DateTime Started = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private const string Repo = "/repo/repair-rounds";

    private static SessionState State(string id, string branch) => new(id, Repo, branch, new PanelConfig()) { Stage = Stage.PlanReview };

    private static RoundRecord Round(int number) =>
        new("PlanReview", number, "approve", 0, "all clear", Started.AddMinutes(number)) { StartedUtc = Started.AddMinutes(number), Subject = "plan", Sha = "abc123" };

    private static void Session(string data, string id, string branch, int[] numbers)
    {
        var rounds = numbers.Select(Round).ToList();
        new SessionStore(data).Save(new PersistedSession(State(id, branch), rounds) { OpenedUtc = Started });
        using var db = RoundsDb.Open(data, Serilog.Core.Logger.None)!;
        foreach (var round in rounds)
        {
            db.RecordRound(State(id, branch), round, [], new RoundContext("plan", "abc123"));
        }
    }

    private static string[] LoggedRounds(string folder)
    {
        var (code, stdout, stderr) = OneShotProcess.Run(folder, "--log");
        code.Should().Be(0, stderr);

        return [.. JsonDocument.Parse(stdout).RootElement.GetProperty("rounds").EnumerateArray()
            .Select(round => $"{round.GetProperty("sessionId").GetString()}:{round.GetProperty("number").GetInt32()}").Order(StringComparer.Ordinal)];
    }

    /// <summary>A home whose restore point holds a session the snapshot did not know and a round it did not know (the files are copied after the snapshot).</summary>
    private static async Task<(TempDir Data, TempDir Share, BackupSettings Settings)> ASeriesWithRoundsOnlyTheFilesHold()
    {
        var data = TempDir.For("bk-repair-data-");
        var share = TempDir.For("bk-repair-share-");
        var settings = BackupKit.Settings(data, share);
        Session(data, "s-a", "branch-a", [1]);
        Session(data, "s-c", "branch-c", [1]);
        await BackupKit.StartSeries(settings);
        var result = await BackupKit.Work(settings, BackupKit.Id(1), new BackupWorkerSeams(
            At: step =>
            {
                if (step == "snapshot")
                {
                    Session(data, "s-b", "branch-b", [1]);
                    Session(data, "s-c", "branch-c", [1, 2]);
                }
            },
            IsCurrent: () => true,
            KnownDead: _ => true));
        result.Ok.Should().BeTrue(result.Sentence);

        return (data, share, settings);
    }

    private static readonly string[] AllRounds = ["s-a:1", "s-b:1", "s-c:1", "s-c:2"];

    [Fact]
    public async Task TheRepairModeWritesTheRoundsAFolderRestoredByHandIsMissing_OnceAndOnlyOnce()
    {
        NeedShell();
        var (data, share, settings) = await ASeriesWithRoundsOnlyTheFilesHold();
        using var output = TempDir.For("bk-repair-out-");
        var target = Path.Combine(output, "by-hand");
        Script(settings.Home, BackupKit.Id(1), target).Code.Should().Be(0);
        LoggedRounds(target).Should().Equal(["s-a:1", "s-c:1"], "the files of the restored folder hold rounds the restored database does not: the step is needed");

        var (code, stdout, stderr) = OneShotProcess.Run(output, "--backup-restore", "--repair-rounds", target);

        code.Should().Be(0, stderr);
        var answer = JsonDocument.Parse(stdout).RootElement;
        answer.GetProperty("result").GetString().Should().Be("repaired");
        answer.GetProperty("rounds").GetInt32().Should().Be(2);
        LoggedRounds(target).Should().Equal(AllRounds, "every round once");
        var again = JsonDocument.Parse(OneShotProcess.Run(output, "--backup-restore", "--repair-rounds", target).Out).RootElement;
        again.GetProperty("rounds").GetInt32().Should().Be(0, "a second pass finds nothing to write");
        data.Dispose();
        share.Dispose();
    }

    [Fact]
    public async Task TheScriptRunsTheRepairItself_WhenCoaiMcpIsOnThePath()
    {
        NeedShell();
        var (data, share, settings) = await ASeriesWithRoundsOnlyTheFilesHold();
        using var output = TempDir.For("bk-repair-out-");
        using var bin = TempDir.For("bk-repair-bin-");
        var target = Path.Combine(output, "by-hand");

        var (code, stdout, stderr) = Script(settings.Home, BackupKit.Id(1), target, PathWithCoai(bin));

        code.Should().Be(0, stderr);
        stdout.Should().Contain("restored").And.Contain("round");
        LoggedRounds(target).Should().Equal(AllRounds, "the script's restore ends with the history right");
        data.Dispose();
        share.Dispose();
    }

    [Fact]
    public async Task TheScriptNamesTheRepairStep_WhenCoaiMcpIsNotOnThePath()
    {
        NeedShell();
        var (data, share, settings) = await ASeriesWithRoundsOnlyTheFilesHold();
        using var output = TempDir.For("bk-repair-out-");
        var target = Path.Combine(output, "by-hand");

        var (code, stdout, stderr) = Script(settings.Home, BackupKit.Id(1), target);

        code.Should().Be(0, stderr);
        stdout.Should().Contain($"coai-mcp --backup-restore --repair-rounds \"{target}\"");
        data.Dispose();
        share.Dispose();
    }

    [Fact]
    public async Task TheRepairModeRefusesAnythingElseAndWhatIsNoDataFolder()
    {
        using var output = TempDir.For("bk-repair-out-");
        using var empty = TempDir.For("bk-repair-empty-");
        async Task<(int Exit, string Out, string Note)> Run(params string[] args)
        {
            using var writer = new StringWriter();
            var note = string.Empty;
            var exit = await BackupRestoreMode.RunAsync(args, _ => null, writer, text => note = text, TimeProvider.System, CancellationToken.None);

            return (exit, writer.ToString(), note);
        }

        (await Run("--repair-rounds")).Exit.Should().Be(65, "a value is needed");
        (await Run("--repair-rounds", empty.Path, "--from", output.Path)).Exit.Should().Be(65, "it is a mode of its own");
        (await Run("--repair-rounds", empty.Path, "--list")).Exit.Should().Be(65);
        var nothing = await Run("--repair-rounds", empty.Path);
        nothing.Exit.Should().Be(74, "an empty folder holds no database to repair");
        JsonDocument.Parse(nothing.Out).RootElement.GetProperty("reason").GetString().Should().Be("not-a-data-folder");
        var missing = await Run("--repair-rounds", Path.Combine(output, "not-there"));
        missing.Exit.Should().Be(74);
    }
}
