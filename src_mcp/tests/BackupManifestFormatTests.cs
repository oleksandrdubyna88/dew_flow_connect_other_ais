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

    [Theory]
    [InlineData("keys/claude/k1")]
    [InlineData("servers/s")]
    [InlineData("KEYS/claude/k1")]
    [InlineData("../outside")]
    [InlineData("sessions/../../outside")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/x")]
    [InlineData("sessions\\a.json")]
    [InlineData("sessions//a.json")]
    [InlineData("sessions/")]
    [InlineData("")]
    public void APathThatIsNeverSafeIsRefusedWhateverTheSetSays(string path)
    {
        BackupManifestValidator.Check(Manifest(BackupKit.Id(1), path), BackupKit.Id(1))!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void AHashAndASizeThatCannotBeOnesAreStillRefused()
    {
        var bad = Manifest(BackupKit.Id(1)) with { Files = [new BackupManifestEntry("sessions/a.json", -1, Hash, BackupKit.Id(1))] };
        var short_ = Manifest(BackupKit.Id(1)) with { Files = [new BackupManifestEntry("sessions/a.json", 1, "abc", BackupKit.Id(1))] };

        BackupManifestValidator.Check(bad, BackupKit.Id(1)).Should().NotBeNull();
        BackupManifestValidator.Check(short_, BackupKit.Id(1)).Should().NotBeNull();
    }

    [Fact]
    public async Task ARestorePointWithAnEntryTheSetNoLongerHasIsAdoptedAndKeptAsAPoint()
    {
        using var data = TempDir.For("bk-fmt-data-");
        using var share = TempDir.For("bk-fmt-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        (await BackupKit.Work(settings, BackupKit.Id(1))).Ok.Should().BeTrue();
        var folder = Path.Combine(settings.Home, BackupKit.Id(1));
        var manifest = BackupStateStore.ParseManifest(File.ReadAllText(Path.Combine(folder, "manifest.json")))!;
        var older = manifest with { Files = [.. manifest.Files, new BackupManifestEntry("retired-feature/state.json", 3, Hash, manifest.Id)] };
        var hash = BackupPublisher.WriteManifest(folder, older);
        BackupPublisher.WriteComplete(folder, older, hash, DateTimeOffset.UtcNow);
        File.Delete(new BackupLayout(data).Identity);

        var adopted = await BackupSeries.AdoptAsync(settings, new BackupLayout(data), BackupKit.Seams(), TimeProvider.System, CancellationToken.None);

        adopted.Should().BeOfType<BackupSeriesAnswer.Started>();
        BackupKit.Points(settings).Should().Equal(BackupKit.Id(1));
        BackupRestorePoints.Read(settings.Home, BackupKit.Id(1)).Point!.Manifest.Files.Should().Contain(entry => entry.Path == "retired-feature/state.json");
    }
}
