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
}
