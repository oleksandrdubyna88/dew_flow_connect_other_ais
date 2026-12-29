using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate fix 2 of E1 (<c>research/PLAN_data_folder_backup.md</c>): a stored manifest is judged by the rules of ITS OWN format, not by today's inventory. A restore point made when
/// the backup set held an entry that a later build dropped still validates and adopts; the paths that are never safe (<c>keys/</c>, <c>servers/</c>, <c>..</c>, a drive) are
/// refused whatever the set says.
/// </summary>
public sealed class BackupManifestFormatTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static BackupManifest Manifest(string id, params string[] paths) =>
        new(BackupManifest.CurrentFormat, id, DateTimeOffset.UtcNow, [.. paths.Select(path => new BackupManifestEntry(path, 3, Hash, id))], [], []);

    [Fact]
    public void AnEntryTheCurrentSetNoLongerIncludesStillValidates()
    {
        BackupSet.Includes("retired-feature/state.json").Should().BeFalse("the current set has never heard of it");

        var refused = BackupManifestValidator.Check(Manifest(BackupKit.Id(1), "sessions/a.json", "retired-feature/state.json", "old-ledger.jsonl"), BackupKit.Id(1));

        refused.Should().BeNull();
    }
}
