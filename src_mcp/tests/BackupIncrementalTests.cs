using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5.T2 of <c>research/PLAN_data_folder_backup.md</c> — what a worker does with the last restore point (D11): the local copies of the manifests, the <c>holds</c>
/// files, the check that the bytes a carried entry names are still in the home, and the fall back to the home when a local copy is lost or does not match.
/// </summary>
public sealed class BackupIncrementalTests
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

    private static async Task<Bed> Make()
    {
        var data = TempDir.For("bk-inc-");
        var share = TempDir.For("bk-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);

        return new Bed(data, share, settings);
    }

    private static BackupManifest ManifestOf(Bed bed, int minute) => BackupKit.PointOf(bed.Settings, BackupKit.Id(minute)).Manifest;

    private static HashSet<string> NewIn(Bed bed, int minute) => [.. ManifestOf(bed, minute).Files.Where(file => file.In == BackupKit.Id(minute)).Select(file => file.Path)];

    [Fact]
    public async Task OnlyTheFilesThatChangedOrAreNewAreCopied_AndAFileThatWentIsOutOfTheNewManifest()
    {
        using var bed = await Make();
        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        BackupKit.Put(bed.Data, "sessions/a.json", "{\"a\":\"changed\"}");
        BackupKit.Put(bed.Data, "sessions/new.json", "{}");
        File.Delete(Path.Combine(bed.Data, "sessions", "b.json"));

        await BackupKit.Work(bed.Settings, BackupKit.Id(2));

        NewIn(bed, 2).Should().BeEquivalentTo("sessions/a.json", "sessions/new.json");
        var paths = ManifestOf(bed, 2).Files.Select(file => file.Path).ToList();
        paths.Should().NotContain("sessions/b.json").And.Contain("sessions/a.json");
        ManifestOf(bed, 2).Files.Single(file => file.Path == "prompts/p.md").In.Should().Be(BackupKit.Id(1));
        BackupKit.FilesOf(bed.Settings, BackupKit.Id(2)).Should().BeEquivalentTo("sessions/a.json", "sessions/new.json");
    }

    [Fact]
    public async Task ALedgerThatGrewIsCopiedWhole_AndTheDatabaseOnlyWhenItsContentChanged()
    {
        using var bed = await Make();
        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        File.AppendAllText(Path.Combine(bed.Data, "usage.jsonl"), "{\"u\":2}\n");

        await BackupKit.Work(bed.Settings, BackupKit.Id(2));

        NewIn(bed, 2).Should().BeEquivalentTo("usage.jsonl");
        ManifestOf(bed, 2).Files.Single(file => file.Path == "coai.db").In.Should().Be(BackupKit.Id(1), "the plain hash of the snapshot is the same");

        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(bed.Data, "coai.db")};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "INSERT INTO rows (pad) VALUES (zeroblob(100))";
            command.ExecuteNonQuery();
        }

        await BackupKit.Work(bed.Settings, BackupKit.Id(3));

        NewIn(bed, 3).Should().Contain("coai.db");
    }

    [Fact]
    public async Task AFileSomeoneDeletedFromTheShareIsCopiedAgain_NotCarriedAsIfItWasThere()
    {
        using var bed = await Make();
        await BackupKit.Work(bed.Settings, BackupKit.Id(1));
        File.Delete(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "sessions", "a.json"));
        File.WriteAllText(Path.Combine(bed.Settings.Home, BackupKit.Id(1), "data", "sessions", "b.json"), "x");

        await BackupKit.Work(bed.Settings, BackupKit.Id(2));

        NewIn(bed, 2).Should().BeEquivalentTo("sessions/a.json", "sessions/b.json");
    }
}
