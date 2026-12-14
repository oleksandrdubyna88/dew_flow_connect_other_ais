using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S1.T2 and T3 of <c>research/PLAN_data_folder_backup.md</c> (D16): a restore point comes back as a data folder through a staging folder beside the target, with every hash checked; a
/// damaged or missing file is named and leaves the target as it was, so a second try works; a target that is not empty or that overlaps the live data folder is refused; the series is
/// pinned while it reads; <c>--list</c> and <c>--verify-only</c>.
/// </summary>
public sealed class BackupRestoreTests
{
    private static string[] StagingBeside(string target) =>
        [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(target)!, ".coai-restore-*")];

    [Fact]
    public async Task ARestoreHasExactlyTheFilesOfTheManifest_EachWithItsHash_AndNothingFromKeysOrServers()
    {
        using var bed = await Make();

        var result = await Restore(bed, bed.Request());

        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        var restored = Hashes(bed.Target);
        var point = BackupKit.PointOf(bed.Settings, BackupKit.Id(1));
        restored.Keys.Where(path => path != "backup/identity.json").Should().BeEquivalentTo(point.Manifest.Files.Select(entry => entry.Path));
        foreach (var path in restored.Keys.Where(path => path is not ("coai.db" or "backup/identity.json")))
        {
            restored[path].Should().Be(BackupKit.Sha(Path.Combine(bed.Data, path)), $"{path} is the file that was backed up");
        }

        restored.Keys.Should().NotContain(path => path.StartsWith("keys/", StringComparison.Ordinal) || path.StartsWith("servers/", StringComparison.Ordinal));
        StagingBeside(bed.Target).Should().BeEmpty("the staging folder was renamed into place");
    }

    [Fact]
    public async Task TheRestoredDatabaseOpensIsWholeAndIsTheOneThatWasBackedUp()
    {
        using var bed = await Make();

        var result = await Restore(bed, bed.Request());

        result.Ok.Should().BeTrue(result.Sentence);
        using var db = DatabaseSnapshot.OpenReadOnly(Path.Combine(bed.Target, "coai.db"));
        DatabaseSnapshot.UserVersionOf(db).Should().Be(7);
        DatabaseSnapshot.Number(db, "SELECT COUNT(*) FROM rows").Should().Be(40);
        DatabaseSnapshot.Inspect(Path.Combine(bed.Target, "coai.db"), 7).Sound.Should().BeTrue();
        File.Exists(Path.Combine(bed.Target, "coai.db.gz")).Should().BeFalse("the database is unpacked, not left packed");
    }

    [Fact]
    public async Task ARawDatabaseIsRestoredToo()
    {
        using var bed = await Make(compressible: false);
        BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Single(entry => entry.Path == "coai.db").Encoding.Should().BeNull("random pages do not compress 2 to 1");

        var result = await Restore(bed, bed.Request());

        result.Ok.Should().BeTrue(result.Sentence);
        DatabaseSnapshot.Inspect(Path.Combine(bed.Target, "coai.db"), 7).Sound.Should().BeTrue();
    }

    [Fact]
    public async Task TheSeriesIdIsWrittenIntoTheRestoredFolder()
    {
        using var bed = await Make();

        var result = await Restore(bed, bed.Request());

        var marker = BackupHomeGuard.ReadMarker(bed.Settings.Home)!;
        result.SeriesId.Should().Be(marker.Id);
        var identity = JsonSerializer.Deserialize(File.ReadAllText(Path.Combine(bed.Target, "backup", "identity.json")), ServerJsonContext.Default.BackupIdentity)!;
        identity.Id.Should().Be(marker.Id);
        identity.Home.Should().Be(bed.Settings.Home);
    }

    [Fact]
    public async Task AnOlderRestorePointIsRestoredAsItWas_AndTheNewestIsTheDefault()
    {
        using var bed = await Make(2, between: (data, minute) => BackupKit.Put(data, "sessions/a.json", $"{{\"a\":{minute}}}"));

        var older = await Restore(bed, bed.Request(BackupKit.Id(1), Path.Combine(bed.Out, "older")));
        var newest = await Restore(bed, bed.Request(string.Empty, Path.Combine(bed.Out, "newest")));

        older.Id.Should().Be(BackupKit.Id(1));
        File.ReadAllText(Path.Combine(bed.Out, "older", "sessions", "a.json")).Should().Be("{\"a\":1}");
        newest.Id.Should().Be(BackupKit.Id(2));
        File.ReadAllText(Path.Combine(bed.Out, "newest", "sessions", "a.json")).Should().Be("{\"a\":2}");
    }

    [Fact]
    public async Task AnEmptyExistingFolderIsFilled_AndAFolderWithAnythingInItIsRefusedAndKeptAsItWas()
    {
        using var bed = await Make();
        Directory.CreateDirectory(bed.Target);
        (await Restore(bed, bed.Request())).Ok.Should().BeTrue("an empty folder is a place a restore may fill");

        var full = Path.Combine(bed.Out, "full");
        Directory.CreateDirectory(full);
        File.WriteAllText(Path.Combine(full, "mine.txt"), "mine");
        var refused = await Restore(bed, bed.Request(string.Empty, full));

        refused.Result.Should().Be(BackupRestoreResult.Refused);
        refused.Reason.Should().Be("target-not-empty");
        refused.Sentence.Should().Contain(full);
        Directory.EnumerateFileSystemEntries(full).Should().Equal(Path.Combine(full, "mine.txt"));
        StagingBeside(full).Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("sessions")]
    [InlineData("..")]
    public async Task ATargetThatIsTheLiveDataFolderOrInsideOrAroundItIsRefused_AndNothingIsWritten(string relative)
    {
        using var bed = await Make();
        var target = Path.GetFullPath(Path.Combine(bed.Data, relative));
        var before = Directory.EnumerateFileSystemEntries(bed.Data, "*", SearchOption.AllDirectories).Count();

        var refused = await Restore(bed, bed.Request(string.Empty, target));

        refused.Reason.Should().Be("target-overlaps-data");
        refused.Sentence.Should().Contain("new folder");
        Directory.EnumerateFileSystemEntries(bed.Data, "*", SearchOption.AllDirectories).Count().Should().Be(before, "the live data folder was not touched");
    }

    [Fact]
    public async Task ADamagedFileIsNamed_TheTargetIsLeftEmpty_AndASecondTryWorks()
    {
        using var bed = await Make();
        var stored = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "sessions", "b.json");
        var original = File.ReadAllText(stored);
        File.WriteAllText(stored, new string('x', original.Length));

        var failed = await Restore(bed, bed.Request());

        failed.Result.Should().Be(BackupRestoreResult.Failed);
        failed.Reason.Should().Be("hash-mismatch");
        failed.Sentence.Should().Contain("sessions/b.json");
        Directory.Exists(bed.Target).Should().BeFalse("nothing was put in the target's place");
        StagingBeside(bed.Target).Should().BeEmpty("the staging folder was removed");

        File.WriteAllText(stored, original);
        var retry = await Restore(bed, bed.Request());
        retry.Result.Should().Be(BackupRestoreResult.Restored, retry.Sentence);
    }

    [Fact]
    public async Task AMissingFileIsNamed_AndSoIsADamagedDatabase()
    {
        using var bed = await Make();
        var data = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data");
        File.Delete(Path.Combine(data, "usage.jsonl"));

        var missing = await Restore(bed, bed.Request());

        missing.Reason.Should().Be("file-missing");
        missing.Sentence.Should().Contain("usage.jsonl");

        File.WriteAllText(Path.Combine(data, "usage.jsonl"), "{\"u\":1}\n");
        var gz = Path.Combine(data, "coai.db.gz");
        var bytes = File.ReadAllBytes(gz);
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(gz, bytes);

        var damaged = await Restore(bed, bed.Request());

        damaged.Result.Should().Be(BackupRestoreResult.Failed);
        damaged.Sentence.Should().Contain("coai.db");
        Directory.Exists(bed.Target).Should().BeFalse();
    }

    [Fact]
    public async Task VerifyOnlyChecksEveryHash_PlacesNothing_AndNamesADamagedFile()
    {
        using var bed = await Make();

        var good = await Restore(bed, bed.Request(verifyOnly: true));

        good.Result.Should().Be(BackupRestoreResult.Verified, good.Sentence);
        good.Files.Should().Be(BackupKit.PointOf(bed.Settings, BackupKit.Id(1)).Manifest.Files.Count);
        Directory.EnumerateFileSystemEntries(bed.Out).Should().BeEmpty("a verification places nothing, not even a staging folder");

        var stored = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "prompts", "p.md");
        File.WriteAllText(stored, "PROMPT");
        var bad = await Restore(bed, bed.Request(verifyOnly: true));

        bad.Reason.Should().Be("hash-mismatch");
        bad.Sentence.Should().Contain("prompts/p.md");
    }

    [Fact]
    public async Task TheSeriesIsPinnedWhileTheRestoreReads_AndTheSecondPinIsGoneAtTheEnd()
    {
        using var bed = await Make();
        var pins = Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder);
        var seen = new List<int>();

        var result = await Restore(bed, bed.Request(), new BackupRestoreSeams(At: step =>
        {
            if (step.StartsWith("place:", StringComparison.Ordinal))
            {
                seen.Add(Directory.EnumerateFiles(pins, "*.json").Count());
            }
        }));

        result.Pinned.Should().BeTrue();
        seen.Should().NotBeEmpty().And.OnlyContain(count => count == 1, "one pin lives while the files are placed");
        Directory.EnumerateFiles(pins).Should().BeEmpty("the pin is removed at the end");
        BackupRetention.IsPinned(bed.Settings.Home, TimeProvider.System).Should().BeFalse();
    }

    [Fact]
    public async Task AHomeThatCannotTakeAPinGivesNoPin_AndSaysSo_YetTheRestoreStillChecksEveryHash()
    {
        using var bed = await Make();
        File.WriteAllText(Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder), "a file where the pins folder should be");

        var result = await Restore(bed, bed.Request());

        result.Result.Should().Be(BackupRestoreResult.Restored, result.Sentence);
        result.Pinned.Should().BeFalse();
        result.Sentence.Should().Contain("not pinned");
    }

    [Fact]
    public async Task ARestorePointThatExpiredBetweenTheChoiceAndThePinIsRestorePointExpired()
    {
        using var bed = await Make();
        var complete = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), BackupRestorePoints.CompleteFile);

        var result = await Restore(bed, bed.Request(), new BackupRestoreSeams(At: step =>
        {
            if (step == "pinned")
            {
                File.Delete(complete);
            }
        }));

        result.Reason.Should().Be("restore-point-expired");
        Directory.Exists(bed.Target).Should().BeFalse();
        Directory.EnumerateFiles(Path.Combine(bed.Settings.Home, BackupRetention.PinsFolder)).Should().BeEmpty("the pin is removed on a failure too");
    }

    [Fact]
    public async Task AFolderThatIsNotAHomeAndAnUnknownIdAreRefused()
    {
        using var bed = await Make();
        var notAHome = Path.Combine(bed.Out, "nothing");
        Directory.CreateDirectory(notAHome);

        var refusedHome = await Restore(bed, bed.Request() with { Home = notAHome });
        var refusedId = await Restore(bed, bed.Request(BackupKit.Id(40)));

        refusedHome.Reason.Should().Be("not-a-home");
        refusedId.Reason.Should().Be("no-restore-point");
        refusedId.Sentence.Should().Contain(BackupKit.Id(40));
        Directory.Exists(bed.Target).Should().BeFalse();
    }

    [Fact]
    public async Task TheListShowsTheRestorePointsNewestFirst_AndNamesTheFoldersThatAreNone()
    {
        using var bed = await Make(2);
        Directory.CreateDirectory(Path.Combine(bed.Settings.Home, BackupKit.Id(30)));
        File.WriteAllText(Path.Combine(bed.Settings.Home, BackupKit.Id(30), BackupRestorePoints.CompleteFile), "not json");
        Directory.CreateDirectory(Path.Combine(bed.Settings.Home, BackupIds.Partial(BackupKit.Id(31))));

        var listing = BackupRestore.List(bed.Settings.Home);

        listing.Points.Select(point => point.Id).Should().Equal(BackupKit.Id(2), BackupKit.Id(1));
        listing.Points[0].Files.Should().Be(BackupKit.PointOf(bed.Settings, BackupKit.Id(2)).Manifest.Files.Count);
        listing.Skipped.Select(skip => skip.Id).Should().Equal(BackupKit.Id(30));
    }
}
