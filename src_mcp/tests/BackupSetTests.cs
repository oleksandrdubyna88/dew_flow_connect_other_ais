using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3.T1 and T2 of <c>research/PLAN_data_folder_backup.md</c> — the <c>backup</c> field on every entry of <c>shared/data-inventory.json</c> (a census: an entry without
/// it is red), the server's set as code held level with that file in both directions, and the two folders that can never be in a manifest. The extension's half of the
/// census is <c>theInventoryIsComplete.test.ts</c>.
/// </summary>
public sealed class BackupSetTests
{
    private sealed record Row(string Path, bool IsDirectory, JsonElement Backup, bool Move, bool Only, string[] Leave);

    private static List<Row> Inventory()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(RepoPaths.Root(), "shared", "data-inventory.json")));

        return [.. document.RootElement.GetProperty("entries").EnumerateArray().Select(entry => new Row(
            entry.GetProperty("path").GetString()!,
            entry.GetProperty("kind").GetString() == "directory",
            entry.TryGetProperty("backup", out var backup) ? backup.Clone() : default,
            entry.GetProperty("move").GetBoolean(),
            entry.TryGetProperty("only", out _),
            entry.TryGetProperty("leave", out var leave) ? [.. leave.EnumerateArray().Select(name => name.GetString()!)] : []))];
    }

    private static BackupFate FateOf(Row row) => row.Backup.ValueKind switch
    {
        JsonValueKind.True => BackupFate.Copy,
        JsonValueKind.False => BackupFate.Never,
        JsonValueKind.String when row.Backup.GetString() == "snapshot" => BackupFate.Snapshot,
        _ => throw new InvalidOperationException($"{row.Path}: `backup` must be true, false or \"snapshot\"; it is {(row.Backup.ValueKind == JsonValueKind.Undefined ? "missing" : row.Backup.GetRawText())}"),
    };

    // ---------- the set as code is level with the file ----------

    [Fact]
    public void TheSetAsCodeIsTheInventory_EntryForEntry_InBothDirections()
    {
        var inventory = Inventory();

        BackupSet.Entries.Select(entry => entry.Path).Should().BeEquivalentTo(inventory.Select(row => row.Path), "a path in only one of the two is an entry nobody decided");
        foreach (var row in inventory)
        {
            var entry = BackupSet.Entries.Single(candidate => candidate.Path == row.Path);
            entry.Fate.Should().Be(FateOf(row), row.Path);
            entry.IsDirectory.Should().Be(row.IsDirectory, row.Path);
            entry.OnlyFinished.Should().Be(row.Only, row.Path);
            entry.Left.Should().Equal(row.Leave, row.Path);
        }
    }
}
