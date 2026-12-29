using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S1.T4 of <c>research/PLAN_data_folder_backup.md</c> (D19): a manifest on the share is not trusted. Each hostile one is refused, and nothing is written or deleted outside the two roots
/// (the home, which a restore only reads and pins, and the target's staging folder). A file, a folder or a restore point that is a link leaving the home is refused when the bytes are
/// opened, not found by a check that a swap could pass.
/// </summary>
public sealed class BackupRestoreHostileTests
{
    private static void SkipWindows() => Assert.SkipWhen(OperatingSystem.IsWindows(), "symbolic links need a privilege on Windows; its check is the handle's final path, held by HandleReadTests");

    private static BackupManifest WithEntry(BackupManifest manifest, Func<BackupManifestEntry, BackupManifestEntry> change) =>
        manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "sessions/a.json" ? change(entry) : entry)] };

    public static TheoryData<string, string> HostileEntries => new()
    {
        { "../outside.txt", "a path with .." },
        { "sessions/../../outside.txt", "a path that climbs out" },
        { "/srv/outside.txt", "an absolute path" },
        { "C:/outside.txt", "a drive" },
        { "C:outside.txt", "a drive-relative path" },
        { "sessions\\a.json", "a backslash" },
        { "sessions//a.json", "an empty part" },
        { "sessions/./a.json", "a dot part" },
        { "keys/claude/k1", "the keys folder" },
        { "servers/s", "the servers folder" },
        { "sessions/a\0.json", "a NUL" },
    };

    [Theory]
    [MemberData(nameof(HostileEntries))]
    public async Task AHostilePathIsBadManifest_AndNothingIsWrittenOutsideTheRoots(string path, string what)
    {
        using var bed = await Make();
        Plant(bed, BackupKit.Id(1), manifest => WithEntry(manifest, entry => entry with { Path = path }));
        var before = Hashes(bed.Out).Count + Hashes(bed.Settings.Home).Count;

        var result = await Restore(bed, bed.Request(BackupKit.Id(1)));

        result.Ok.Should().BeFalse(what);
        result.Reason.Should().Be("bad-manifest", what);
        result.Sentence.Should().Contain("manifest");
        (Hashes(bed.Out).Count + Hashes(bed.Settings.Home).Count).Should().Be(before, "nothing was written beside it");
        File.Exists(Path.Combine(Path.GetDirectoryName(bed.Out)!, "outside.txt")).Should().BeFalse();
        Directory.Exists(bed.Target).Should().BeFalse();
    }

    [Fact]
    public async Task AFileThatIsALinkOutOfTheHomeIsRefused_AndItsBytesNeverReachTheTarget()
    {
        SkipWindows();
        using var bed = await Make();
        var secret = Path.Combine(bed.Out, "secret.txt");
        File.WriteAllText(secret, "{\"b\":\"SECRET\"}");
        var stored = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "sessions", "b.json");
        File.Delete(stored);
        File.CreateSymbolicLink(stored, secret);

        var result = await Restore(bed, bed.Request());

        result.Result.Should().Be(BackupRestoreResult.Failed);
        result.Reason.Should().Be("source-redirected");
        result.Sentence.Should().Contain("sessions/b.json");
        Directory.Exists(bed.Target).Should().BeFalse();
        StagingOf(bed).Should().BeEmpty();
    }

    private static string[] StagingOf(Bed bed) => [.. Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*")];
}
