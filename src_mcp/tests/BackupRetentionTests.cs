using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5.T3 of <c>research/PLAN_data_folder_backup.md</c> — the prune of D12 over every folder that is not kept: the order (a restore point stops being one before its bytes go),
/// the newest never touched, a pin that stops it, a path that is checked before it is deleted, and a link it never follows.
/// </summary>
public sealed class BackupRetentionTests
{
    private sealed record Bed(TempDir Data, TempDir Share, BackupSettings Settings) : IDisposable
    {
        public BackupLayout Layout => new(Data);

        public void Dispose()
        {
            Data.Dispose();
            Share.Dispose();
        }
    }

    private static async Task<Bed> Make(int runs)
    {
        var data = TempDir.For("bk-ret-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var bed = new Bed(data, share, settings);
        for (var run = 1; run <= runs; run++)
        {
            BackupKit.Put(data, "sessions/a.json", $"{{\"run\":{run}}}");
            await BackupKit.Work(settings, BackupKit.Id(run));
        }

        return bed;
    }

    private static BackupPruneResult Prune(Bed bed, Action<string>? at = null, TimeProvider? clock = null) =>
        BackupRetention.Prune(bed.Layout, bed.Settings.Home, clock ?? TimeProvider.System, at);

    [Fact]
    public async Task APathInAHoldsFileThatLeavesTheFolderIsNeverDeleted()
    {
        using var bed = await Make(9);
        var canary = Path.Combine(bed.Share, "canary.txt");
        File.WriteAllText(canary, "keep");
        var holds = BackupHolds.Read(bed.Layout, BackupKit.Id(1))!;
        BackupHolds.Write(bed.Layout, BackupKit.Id(1), [.. holds, "../../../../canary.txt", "keys/claude/k1", "sessions/../../../../../canary.txt", "../../../../canary.txt.gz"]);
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"run\":10}");

        await BackupKit.Work(bed.Settings, BackupKit.Id(10));

        File.Exists(canary).Should().BeTrue();
        File.ReadAllText(canary).Should().Be("keep");
    }

    [Fact]
    public async Task ADatedFolderThatIsALinkIsLeftAlone_AndWhatItPointsAtIsNeverRead()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "symbolic links are made with the Linux call here");
        using var bed = await Make(7);
        using var outside = TempDir.For("bk-outside-");
        File.WriteAllText(outside.At("precious.txt"), "keep");
        Directory.CreateSymbolicLink(Path.Combine(bed.Settings.Home, BackupKit.Id(0)), outside.Path);
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"run\":8}");

        await BackupKit.Work(bed.Settings, BackupKit.Id(8));

        File.Exists(outside.At("precious.txt")).Should().BeTrue();
    }
}
