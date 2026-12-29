using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6.T2 of <c>research/PLAN_data_folder_backup.md</c> — <c>--backup --detach</c> (D13): with <c>--if-due</c> and nothing due, exit 0 with no spawn and no wait; the five-second wait on
/// local files; and the cases of a run that started, a lease that is held, a child that fails at once, a child that never takes its lease, and a launcher that starts nothing.
/// </summary>
public sealed class BackupDetachTests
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

    private static async Task<Bed> Make()
    {
        var data = TempDir.For("bk-det-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var bed = new Bed(data, share);
        await BackupKit.StartSeries(bed.Settings);

        return bed;
    }

    private static async Task<(int Exit, JsonElement Out, List<DetachSpec> Spawned)> Run(Bed bed, Func<DetachSpec, Task<DetachResult>> detach, TimeSpan? wait = null, params string[] flags)
    {
        List<DetachSpec> spawned = [];
        using var output = new StringWriter();
        var seams = new BackupModeSeams(Detach: async (spec, _) => { spawned.Add(spec); return await detach(spec); }, DetachWait: wait ?? TimeSpan.FromSeconds(10), Folder: BackupKit.Seams());

        var exit = await BackupMode.RunAsync(["--detach", .. flags], BackupKit.Env(bed.Data, bed.Share), output, _ => { }, TimeProvider.System, CancellationToken.None, seams);

        return (exit, JsonDocument.Parse(output.ToString()).RootElement.Clone(), spawned);
    }

    private static DetachResult Started => new(true, "test", "unit", string.Empty);

    /// <summary>A child that really is a supervisor, run in this process: what the detached <c>coai-mcp --backup</c> would be.</summary>
    private static async Task<DetachResult> InProcessChild(Bed bed, IBackupWorkerHost host, bool untilItEnds = false)
    {
        var child = Task.Run(() => BackupSupervisor.RunAsync(
            new BackupSupervisorOptions(bed.Settings, BackupLimits.Default, TimeProvider.System, host, _ => true, []), CancellationToken.None));
        if (untilItEnds)
        {
            await child;
        }

        return Started;
    }

    private sealed class HeldHost : IBackupWorkerHost
    {
        public TaskCompletionSource Release { get; } = new();

        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            await Release.Task;

            return 74;
        }
    }

    [Fact]
    public async Task TheSpawnedRunIsTheSameModeWithoutDetach_AndKeepsIfDueAndTheFlags()
    {
        using var bed = await Make();
        var host = new HeldHost();

        var ran = await Run(bed, _ => InProcessChild(bed, host), null, "--if-due", "--to", bed.Share.Path);

        ran.Spawned.Should().ContainSingle();
        ran.Spawned[0].Arguments.Should().ContainInOrder("--backup", "--if-due", "--to", bed.Share.Path).And.NotContain("--detach");
        ran.Spawned[0].WorkingDirectory.Should().Be(bed.Settings.DataDir);
        host.Release.SetResult();
        await BackupKit.Eventually(() => !BackupLease.IsHeld(bed.Layout), "the child to end");
    }
}
