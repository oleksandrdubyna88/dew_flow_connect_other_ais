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

    // ---------- the census ----------

    [Fact]
    public void EveryEntryOfTheInventorySaysWhatABackupDoesWithIt()
    {
        var rows = Inventory();

        rows.Should().NotBeEmpty();
        foreach (var row in rows)
        {
            var fate = () => FateOf(row);
            fate.Should().NotThrow($"every entry needs `backup` (D7): {row.Path}");
        }
    }

    [Fact]
    public void TheCensusFailsOnAnEntryWithoutTheField_AndOnAWordThatIsNotOne()
    {
        var missing = new Row("new-folder/", true, default, false, false, []);
        var odd = new Row("odd/", true, JsonDocument.Parse("\"yes\"").RootElement, false, false, []);

        var withoutField = () => FateOf(missing);
        var withOddWord = () => FateOf(odd);

        withoutField.Should().Throw<InvalidOperationException>().WithMessage("*new-folder/*missing*");
        withOddWord.Should().Throw<InvalidOperationException>().WithMessage("*odd/*");
    }

    [Fact]
    public void WhatMovesIsBackedUp_ExceptTheDatabaseAndItsTwoSidecars()
    {
        var sidecars = new[] { "coai.db", "coai.db-wal", "coai.db-shm" };

        foreach (var row in Inventory().Where(row => row.Move && !sidecars.Contains(row.Path)))
        {
            FateOf(row).Should().Be(BackupFate.Copy, $"D7: everything with move: true is backup: true — {row.Path}");
        }
    }

    [Fact]
    public void TheDatabaseIsASnapshot_AndItsSidecarsAreNotCopied()
    {
        var rows = Inventory().ToDictionary(row => row.Path);

        FateOf(rows["coai.db"]).Should().Be(BackupFate.Snapshot);
        FateOf(rows["coai.db-wal"]).Should().Be(BackupFate.Never, "the snapshot holds the rows of the write-ahead log");
        FateOf(rows["coai.db-shm"]).Should().Be(BackupFate.Never);
    }

    [Fact]
    public void TheNewBackupFolderIsAnEntryOfItsOwn_NeverMovedNeverBackedUp()
    {
        var row = Inventory().Single(row => row.Path == "backup/");

        row.Move.Should().BeFalse();
        FateOf(row).Should().Be(BackupFate.Never, "the lease, the state, the staging and the manifests are local to this machine");
    }

    [Fact]
    public void WhatCannotMove_IsNeverBackedUp_AndTheKeysAndTheSignInsAreNamed()
    {
        var rows = Inventory().ToDictionary(row => row.Path);

        foreach (var row in rows.Values.Where(row => !row.Move))
        {
            FateOf(row).Should().Be(BackupFate.Never, row.Path);
        }

        FateOf(rows["keys/"]).Should().Be(BackupFate.Never, "a backup of it is a copy of every key");
        FateOf(rows["servers/"]).Should().Be(BackupFate.Never, "a sign-in belongs to the side that made it");
    }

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

    [Fact]
    public void ThePathsOfTheSetAreSpelledLikeTheInventorySpellsThem_AFolderWithItsSlash()
    {
        foreach (var entry in BackupSet.Entries)
        {
            entry.Path.EndsWith('/').Should().Be(entry.IsDirectory, entry.Path);
        }

        BackupSet.Entries.Select(entry => entry.Path).Should().OnlyHaveUniqueItems();
    }

    // ---------- keys and servers can never be in a manifest ----------

    [Theory]
    [InlineData("keys")]
    [InlineData("keys/")]
    [InlineData("keys/claude/token")]
    [InlineData("keys/claude/a.key")]
    [InlineData("servers/")]
    [InlineData("servers/team.json")]
    [InlineData("Keys/claude/a.key")]
    [InlineData("SERVERS/x")]
    public void KeysAndServersAreNeverInAManifest(string path)
    {
        BackupSet.Includes(path).Should().BeFalse(path);
        BackupSet.IsAppendOnly(path).Should().BeFalse(path);
    }

    [Fact]
    public void NoEntryOfTheSetNamesKeysOrServers_AsABackedUpFolder_AndTheGuardIsNotTheOnlyLock()
    {
        BackupSet.Entries.Where(entry => entry.Fate != BackupFate.Never).Select(entry => entry.Path)
            .Should().NotContain(path => path.StartsWith("keys", StringComparison.OrdinalIgnoreCase) || path.StartsWith("servers", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- the question "may this path be in a backup" ----------

    [Theory]
    [InlineData("sessions/session-1.json", true)]
    [InlineData("usage.jsonl", true)]
    [InlineData("coai.db", true)]
    [InlineData("coai.db-wal", false)]
    [InlineData("coai.db-shm", false)]
    [InlineData("migrations/v2.done", false)]
    [InlineData("migrations/v2.journal", false)]
    [InlineData("migrations/v1-archive/cadence/x.json", true)]
    [InlineData("roles/cap.lock", false)]
    [InlineData("roles/jobs/r1/job.json", true)]
    [InlineData("worktrees/x/y", false)]
    [InlineData("settings.json", false)]
    [InlineData("backup/state.json", false)]
    [InlineData("backup/staging/coai.db", false)]
    [InlineData("logs/2026-12-11/coai-mcp-11-00-00-1.log", true)]
    [InlineData("claude-models.json", false)]
    [InlineData("a-name-nobody-wrote-down/x", false)]
    public void IncludesJudgesAPathByItsLongestEntry_AndANameNobodyWroteDownIsOut(string path, bool included)
    {
        BackupSet.Includes(path).Should().Be(included, path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/sessions/a.json")]
    [InlineData("sessions\\a.json")]
    [InlineData("sessions/../keys/a")]
    [InlineData("sessions/./a.json")]
    [InlineData("sessions//a.json")]
    [InlineData("C:/sessions/a.json")]
    [InlineData("sessions/a\0.json")]
    public void APathThatIsNotPlainlyRelativeIsNeverIncluded(string path)
    {
        BackupSet.Includes(path).Should().BeFalse();
        BackupSet.EntryOf(path).Should().BeNull();
    }

    [Fact]
    public void OnlyLedgersAndLogsAreAppendOnly()
    {
        BackupSet.Entries.Where(entry => entry.AppendOnly).Select(entry => entry.Path).Should().BeEquivalentTo(
            "usage.jsonl", "chat-usage.jsonl", "chat-doors.jsonl", "probe-usage.jsonl", "notifications.jsonl", "notifications-seen.jsonl", "server-notices.jsonl", "logs/");
        BackupSet.IsAppendOnly("usage.jsonl").Should().BeTrue();
        BackupSet.IsAppendOnly("logs/2026-12-11/a.log").Should().BeTrue();
        BackupSet.IsAppendOnly("sessions/session-1.json").Should().BeFalse();
        BackupSet.IsAppendOnly("consultations/callers/x.txt").Should().BeFalse("the call counter is rewritten in place, which a copy must not store torn");
    }

    [Fact]
    public void TheRoleJobsRuleIsInTheSet_FinishedOnly_WithItsLeaveList()
    {
        var entry = BackupSet.EntryOf("roles/jobs/r1/job.json")!;

        entry.OnlyFinished.Should().BeTrue();
        entry.Left.Should().Equal("lease", "heartbeat", "job.lock", "env.json");
    }
}
