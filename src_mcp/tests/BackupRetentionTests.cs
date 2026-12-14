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

    private static IEnumerable<string> Dated(Bed bed) => BackupRestorePoints.Ids(bed.Settings.Home);

    [Fact]
    public async Task TheWorkerKeepsTheNewestSevenAfterEachRun()
    {
        using var bed = await Make(9);

        BackupKit.Points(bed.Settings).Should().Equal(Enumerable.Range(3, 7).Reverse().Select(BackupKit.Id));
    }

    [Fact]
    public async Task AnExpiredRestorePointHasNoCompleteJson_AndKeepsItsManifest()
    {
        using var bed = await Make(9);

        var folder = Path.Combine(bed.Settings.Home, BackupKit.Id(1));

        File.Exists(Path.Combine(folder, "complete.json")).Should().BeFalse();
        File.Exists(Path.Combine(folder, "manifest.json")).Should().BeTrue("the entries whose in is this id are the list of the bytes it holds");
        BackupRestorePoints.Read(bed.Settings.Home, BackupKit.Id(1)).Point.Should().BeNull();
    }

    [Fact]
    public async Task ExpiryComesFirstForEveryFolder_ThenTheTidyOfTheBytes()
    {
        using var bed = await Make(7);
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"run\":8}");
        var events = new List<string>();
        var worker = new BackupWorkerSeams(At: name => { if (name == "renamed") { throw new StopRun(); } }, IsCurrent: () => true, KnownDead: _ => true);
        var stopped = async () => await BackupKit.Work(bed.Settings, BackupKit.Id(8), worker);
        await stopped.Should().ThrowAsync<StopRun>();
        BackupKit.Points(bed.Settings).Should().HaveCount(8, "the run stopped before it pruned");

        var result = Prune(bed, events.Add);

        result.Expired.Should().Be(1);
        events.First().Should().Be($"expired:{BackupKit.Id(1)}");
        BackupKit.Points(bed.Settings).Should().Equal(Enumerable.Range(2, 7).Reverse().Select(BackupKit.Id));
    }

    private sealed class StopRun : Exception;

    [Fact]
    public async Task ABytesStillNamedByAKeptManifestStaysInAnExpiredFolder_AndNothingElseDoes()
    {
        using var bed = await Make(9);

        var expired = Path.Combine(bed.Settings.Home, BackupKit.Id(1));

        Directory.Exists(expired).Should().BeTrue("the database it holds is still named by the kept manifests");
        File.Exists(Path.Combine(expired, "manifest.json")).Should().BeTrue();
        File.Exists(Path.Combine(expired, "complete.json")).Should().BeFalse();
        Directory.EnumerateFiles(Path.Combine(expired, "data"), "*", SearchOption.AllDirectories).Select(file => Path.GetFileName(file)).Should().NotContain("a.json", "its own a.json is named by no kept manifest");
        File.Exists(Path.Combine(expired, "data", "coai.db.gz")).Should().BeTrue();
    }

    [Fact]
    public async Task AFolderNoKeptManifestNamesIsRemovedWhole()
    {
        using var bed = await Make(9);

        Dated(bed).Should().NotContain(BackupKit.Id(2), "run 2 held only an a.json that the next run replaced");
        BackupHolds.Read(bed.Layout, BackupKit.Id(2)).Should().BeNull();
        File.Exists(bed.Layout.ManifestOf(BackupKit.Id(2))).Should().BeFalse();
    }

    [Fact]
    public async Task TheNewestRestorePointIsNeverTouched()
    {
        using var bed = await Make(1);

        var result = Prune(bed);

        result.Kept.Should().Equal(BackupKit.Id(1));
        result.Expired.Should().Be(0);
        result.FoldersRemoved.Should().Be(0);
        BackupKit.FilesOf(bed.Settings, BackupKit.Id(1)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task AYoungPinStopsThePrune_AndAnOldOneIsIgnored()
    {
        using var bed = await Make(7);
        var pins = Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(pins);
        var pin = Path.Combine(pins, "abc.json");
        File.WriteAllText(pin, "{}");
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"run\":8}");

        await BackupKit.Work(bed.Settings, BackupKit.Id(8));

        BackupKit.Points(bed.Settings).Should().HaveCount(8, "the backup is complete and the prune stopped for the pin");
        File.Exists(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "complete.json")).Should().BeTrue();

        File.SetLastWriteTimeUtc(pin, DateTime.UtcNow.AddHours(-25));
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"run\":9}");
        await BackupKit.Work(bed.Settings, BackupKit.Id(9));

        BackupKit.Points(bed.Settings).Should().HaveCount(7, "a later run prunes everything the pin held back");
    }

    [Fact]
    public async Task AFileWhereThePinsFolderShouldBeIsNoPin()
    {
        using var bed = await Make(1);
        File.WriteAllText(Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder), "not a folder");

        BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System).Should().BeFalse("a file is not a pins folder: nothing can be held by it");
    }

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

    [Fact]
    public async Task AnUnfinishedOrQuarantinedFolderIsNotThePrunesBusiness()
    {
        using var bed = await Make(8);
        var partial = Path.Combine(bed.Settings.Home, BackupIds.Partial(BackupKit.Id(30)));
        var quarantine = Path.Combine(bed.Settings.Home, BackupIds.Quarantine(BackupKit.Id(31)));
        Directory.CreateDirectory(partial);
        Directory.CreateDirectory(quarantine);

        Prune(bed);

        Directory.Exists(partial).Should().BeTrue();
        Directory.Exists(quarantine).Should().BeTrue();
    }
}
