using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>E3.S1.T2 of <c>research/PLAN_data_folder_backup.md</c> (D16, D13): the arguments of <c>--backup-restore</c>, what it prints and the exit codes (0, 65, 74 — never 64), and where the mode is classified.</summary>
public sealed class BackupRestoreModeTests
{
    private static async Task<(int Code, JsonElement Answer, string Err)> Run(Bed bed, params string[] args)
    {
        var output = new StringWriter();
        var notes = new List<string>();
        var code = await BackupRestoreMode.RunAsync(args, BackupKit.Env(bed.Data, string.Empty), output, notes.Add, TimeProvider.System, CancellationToken.None);
        var text = output.ToString().Trim();

        return (code, text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone(), string.Join('\n', notes));
    }

    [Fact]
    public async Task ARestoreRunsFromTheArguments_PrintsOneJsonObject_AndExitsZero()
    {
        using var bed = await Make();

        var (code, answer, _) = await Run(bed, "--from", bed.Settings.Home, "--to", bed.Target);

        code.Should().Be(0);
        answer.GetProperty("result").GetString().Should().Be("restored");
        answer.GetProperty("id").GetString().Should().Be(BackupKit.Id(1));
        answer.GetProperty("files").GetInt32().Should().BeGreaterThan(3);
        answer.GetProperty("target").GetString().Should().Be(bed.Target);
        File.Exists(Path.Combine(bed.Target, "sessions", "a.json")).Should().BeTrue();
    }

    [Fact]
    public async Task ListPrintsTheRestorePoints_AndVerifyOnlyPrintsVerified_BothWithoutATarget()
    {
        using var bed = await Make(2);

        var (listCode, list, _) = await Run(bed, "--list", "--from", bed.Settings.Home);
        var (verifyCode, verify, _) = await Run(bed, "--verify-only", "--from", bed.Settings.Home, "--id", BackupKit.Id(1));

        listCode.Should().Be(0);
        list.GetProperty("result").GetString().Should().Be("list");
        list.GetProperty("points").EnumerateArray().Select(point => point.GetProperty("id").GetString()).Should().Equal(BackupKit.Id(2), BackupKit.Id(1));
        verifyCode.Should().Be(0);
        verify.GetProperty("result").GetString().Should().Be("verified");
    }

    [Theory]
    [InlineData("--to", "x")]
    [InlineData("--from")]
    [InlineData("--from", "h", "--to")]
    [InlineData("--from", "h", "--to", "x", "--to", "y")]
    [InlineData("--from", "h", "--to", "x", "--list")]
    [InlineData("--from", "h", "--to", "x", "--verify-only")]
    [InlineData("--from", "h", "--list", "--verify-only")]
    [InlineData("--from", "h", "--list", "--id", "2026-12-01T10-01-00Z")]
    [InlineData("--from", "h", "--to", "x", "--id", "../x")]
    [InlineData("--from", "h", "--to", "x", "--nope")]
    [InlineData("--from", "h")]
    public async Task AWrongArgumentIsExit65_WithItsSentenceOnTheNote_AndNothingIsDone(params string[] args)
    {
        using var bed = await Make();

        var (code, answer, err) = await Run(bed, args);

        code.Should().Be(65);
        err.Should().NotBeEmpty();
        answer.ValueKind.Should().Be(JsonValueKind.Undefined, "an argument error prints no object");
        Directory.EnumerateFileSystemEntries(bed.Out).Should().BeEmpty();
    }

    [Fact]
    public async Task ARefusalAndAFailureAreExit74_NeverExit64()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        File.WriteAllText(Path.Combine(bed.Target, "mine"), "x");

        var (refusedCode, refused, refusedNote) = await Run(bed, "--from", bed.Settings.Home, "--to", bed.Target);
        var (failedCode, failed, _) = await Run(bed, "--verify-only", "--from", bed.Settings.Home, "--id", BackupKit.Id(40));

        refusedCode.Should().Be(74);
        refused.GetProperty("result").GetString().Should().Be("refused");
        refused.GetProperty("reason").GetString().Should().Be("target-not-empty");
        refusedNote.Should().Contain(bed.Target);
        failedCode.Should().Be(74);
        failed.GetProperty("reason").GetString().Should().Be("no-restore-point");
    }

    [Fact]
    public void TheModeIsClassified_AsOneThatNeverReachesTheDataFolder_AndKnownToTheEntryPoint()
    {
        Program.Classify(["--backup-restore", "--list"]).Should().Be(Program.Startup.BackupRestore);
        Program.WriterModes.Should().NotContain(Program.Startup.BackupRestore, "it writes only the folder it is told to, never the data folder, and must work on a machine that has none yet");
    }
}
