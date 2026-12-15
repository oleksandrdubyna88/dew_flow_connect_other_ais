using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of <c>research/PLAN_data_folder_backup.md</c> — D19: a manifest is read from a share other software can write, so every path, id and hash is untrusted until
/// the one validator says yes, and one bad entry refuses the whole manifest before anything is written or deleted.
/// </summary>
public sealed class BackupManifestValidatorTests
{
    private static readonly string Id = BackupKit.Id(1);

    private static readonly string Hash = new('a', 64);

    private static BackupManifestEntry Entry(string path = "sessions/a.json", string? inFolder = null, long size = 3, string? sha = null, string? encoding = null, string? plain = null, long? plainSize = null) =>
        new(path, size, sha ?? Hash, inFolder ?? Id, encoding, plain, plainSize);

    private static BackupManifest Manifest(params BackupManifestEntry[] files) => new(BackupManifest.CurrentFormat, Id, DateTimeOffset.UnixEpoch, files, [], []);

    [Fact]
    public void ASoundManifestPasses()
    {
        BackupManifestValidator.Check(Manifest(Entry(), Entry("usage.jsonl"), Entry("coai.db", encoding: "gzip", plain: Hash, plainSize: 9)), Id).Should().BeNull();
    }

    [Theory]
    [InlineData("../outside.json")]
    [InlineData("sessions/../../outside.json")]
    [InlineData("/etc/passwd")]
    [InlineData("sessions\\a.json")]
    [InlineData("C:/Windows/x")]
    [InlineData("sessions//a.json")]
    [InlineData("sessions/")]
    [InlineData("keys/claude/k1")]
    [InlineData("servers/s")]
    [InlineData("")]
    // A name the CURRENT set does not include is no longer a refusal: a stored manifest is judged by its own format (BackupManifestFormatTests).
    public void APathThatIsNeverSafeRefusesTheWholeManifest(string path)
    {
        var refusal = BackupManifestValidator.Check(Manifest(Entry(), Entry(path)), Id);

        refusal.Should().NotBeNull();
        refusal!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Theory]
    [InlineData("../2026-12-01T10-00-00Z")]
    [InlineData("2026-12-01T10-00-00Z/../x")]
    [InlineData("")]
    [InlineData("not-a-date")]
    public void AFolderThatIsNotTheShapeOfADatedFolderIsRefused(string folder)
    {
        BackupManifestValidator.Check(Manifest(Entry(inFolder: folder)), Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void AnIdThatIsNotTheFoldersOwnIsRefused()
    {
        BackupManifestValidator.Check(Manifest(Entry()), BackupKit.Id(2))!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Theory]
    [InlineData(-1, "aaaa")]
    [InlineData(3, "AAAA")]
    [InlineData(3, "")]
    public void ASizeOrAHashThatCannotBeOneIsRefused(long size, string sha)
    {
        BackupManifestValidator.Check(Manifest(Entry(size: size, sha: sha.Length == 4 ? new string(sha[0], 64) : sha)), Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void APathListedTwiceIsRefused()
    {
        BackupManifestValidator.Check(Manifest(Entry(), Entry()), Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void GzipIsForTheDatabaseOnly_AndNeedsItsPlainHash()
    {
        BackupManifestValidator.Check(Manifest(Entry(encoding: "gzip", plain: Hash, plainSize: 1)), Id).Should().NotBeNull();
        BackupManifestValidator.Check(Manifest(Entry("coai.db", encoding: "gzip")), Id).Should().NotBeNull();
        BackupManifestValidator.Check(Manifest(Entry("coai.db", encoding: "zip", plain: Hash, plainSize: 1)), Id).Should().NotBeNull();
        BackupManifestValidator.Check(Manifest(Entry(plain: Hash)), Id).Should().NotBeNull();
    }

    [Fact]
    public void AnUnknownFormatIsRefused()
    {
        BackupManifestValidator.Check(Manifest(Entry()) with { Format = 99 }, Id)!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void ALinkOnTheWayToAnEntrysBytesIsRefusedAtResolve()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "symbolic links are made with the Linux call here");
        using var home = TempDir.For("bk-val-");
        using var outside = TempDir.For("bk-outside-");
        File.WriteAllText(outside.At("a.json"), "{}");
        Directory.CreateDirectory(Path.Combine(home, Id, "data"));
        Directory.CreateSymbolicLink(Path.Combine(home, Id, "data", "sessions"), outside.Path);

        var resolved = BackupManifestValidator.Resolve(home, Entry());

        resolved.Ok.Should().BeFalse();
        resolved.Refusal!.Reason.Should().Be(BackupManifestValidator.BadManifest);
    }

    [Fact]
    public void AnEntrysBytesResolveBelowTheDataFolderOfTheFolderItNames()
    {
        using var home = TempDir.For("bk-val-");
        Directory.CreateDirectory(Path.Combine(home, Id, "data", "sessions"));
        File.WriteAllText(Path.Combine(home, Id, "data", "sessions", "a.json"), "{}");

        var resolved = BackupManifestValidator.Resolve(home, Entry());

        resolved.Ok.Should().BeTrue();
        resolved.Path.Should().EndWith(Path.Combine("data", "sessions", "a.json"));
    }
}
