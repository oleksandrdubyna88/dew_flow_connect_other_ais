using CoaiMcp.Core.Findings;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6 of <c>research/PLAN_data_folder_backup.md</c>, the coordinator's decision on the two top-level files outside the inventory: a top-level name in a data folder the tests
/// build that no backup entry covers is red. Read from folders the PRODUCT's own writers made (never the owner's live folder), so a new file a writer starts to make is caught
/// here before a backup silently leaves it out.
/// </summary>
public sealed class BackupCensusTests
{
    private static IEnumerable<string> TopLevelNames(string data) => Directory.GetFileSystemEntries(data).Select(path => Path.GetFileName(path)!);

    private static string Spelled(string data, string name) => Directory.Exists(Path.Combine(data, name)) ? name + "/" : name;

    [Fact]
    public void EveryTopLevelNameTheSchemaWritersMakeIsInAnEntry()
    {
        using var data = TempDir.For("bk-census-");
        SchemaFile.Ensure(data, SchemaShape.Finding);
        SchemaFile.Ensure(data, SchemaShape.Feature);

        var outside = TopLevelNames(data).Where(name => BackupSet.EntryOf(Spelled(data, name)) is null).ToList();

        outside.Should().BeEmpty("a file a writer makes at the top of the data folder needs an entry in shared/data-inventory.json and in BackupSet, `backup` true or false");
    }

    [Fact]
    public async Task EveryTopLevelNameOfAFolderAfterASeriesAndARunIsInAnEntry()
    {
        using var data = TempDir.For("bk-census-");
        using var share = TempDir.For("bk-census-share-");
        BackupKit.Seed(data);
        SchemaFile.Ensure(data, SchemaShape.Finding);
        SchemaFile.Ensure(data, SchemaShape.Feature);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        await BackupSupervisor.RunAsync(
            new BackupSupervisorOptions(settings, BackupLimits.Default, TimeProvider.System, new BackupKit.InProcessHost(settings), _ => true, []), CancellationToken.None);

        var outside = TopLevelNames(data).Where(name => BackupSet.EntryOf(Spelled(data, name)) is null).ToList();

        outside.Should().BeEmpty();
    }

    [Fact]
    public void TheCensusSeesAFileNoEntryCovers()
    {
        using var data = TempDir.For("bk-census-");
        BackupKit.Put(data, "invented-by-a-new-writer.json", "{}");

        TopLevelNames(data).Where(name => BackupSet.EntryOf(Spelled(data, name)) is null).Should().Equal("invented-by-a-new-writer.json");
    }
}
