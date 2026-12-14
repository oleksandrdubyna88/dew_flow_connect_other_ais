using System.IO.Compression;
using System.Security.Cryptography;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of <c>research/PLAN_data_folder_backup.md</c> — the owner's compression rule for the database snapshot (decided 2026-12-11): gzip, fastest, when THIS snapshot
/// compresses 2 to 1 or better, else the plain file; the manifest says which; both hashes are kept.
/// </summary>
public sealed class BackupDatabasePackTests
{
    [Theory]
    [InlineData(1000, 500, true)]
    [InlineData(1000, 501, false)]
    [InlineData(1000, 499, true)]
    [InlineData(1000, 1000, false)]
    [InlineData(1000, 0, false)]
    [InlineData(0, 0, false)]
    [InlineData(63_639_552, 22_482_000, true)]
    public void ADatabaseIsCompressedAtTwoToOneOrBetter(long plain, long gzip, bool compressed)
    {
        BackupDatabasePack.Compresses(plain, gzip).Should().Be(compressed);
    }

    [Fact]
    public void ACompressibleSnapshotIsStoredAsGzip_WithTheHashOfTheSnapshotItself()
    {
        using var data = TempDir.For("bk-pack-");
        using var staging = TempDir.For("bk-stage-");
        BackupKit.MakeDatabase(Path.Combine(data, "coai.db"), compressible: true);

        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"));

        refusal.Should().BeNull();
        packed!.Encoding.Should().Be(BackupManifestEntry.Gzip);
        Path.GetFileName(packed.File).Should().Be("coai.db.gz");
        File.Exists(Path.Combine(staging, "s", "coai.db")).Should().BeFalse("the plain snapshot is not kept beside the packed one");
        using var unpacked = new MemoryStream();
        using (var input = File.OpenRead(packed.File))
        using (var gzip = new GZipStream(input, CompressionMode.Decompress))
        {
            gzip.CopyTo(unpacked);
        }

        unpacked.Length.Should().Be(packed.PlainSize);
        Convert.ToHexStringLower(SHA256.HashData(unpacked.ToArray())).Should().Be(packed.PlainSha256);
        new FileInfo(packed.File).Length.Should().BeLessThanOrEqualTo(packed.PlainSize / 2);
    }

    [Fact]
    public void AnIncompressibleSnapshotIsStoredPlain()
    {
        using var data = TempDir.For("bk-pack-");
        using var staging = TempDir.For("bk-stage-");
        BackupKit.MakeDatabase(Path.Combine(data, "coai.db"), compressible: false);

        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"));

        refusal.Should().BeNull();
        packed!.Encoding.Should().BeNull();
        Path.GetFileName(packed.File).Should().Be("coai.db");
        File.Exists(Path.Combine(staging, "s", "coai.db.gz")).Should().BeFalse();
        BackupKit.Sha(packed.File).Should().Be(packed.PlainSha256);
        new FileInfo(packed.File).Length.Should().Be(packed.PlainSize);
    }

    [Fact]
    public void ADatabaseThatIsNotThereIsNoRefusal_AndNothingIsPacked()
    {
        using var data = TempDir.For("bk-pack-");
        using var staging = TempDir.For("bk-stage-");

        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"));

        packed.Should().BeNull();
        refusal.Should().BeNull();
    }

    [Fact]
    public void ADamagedDatabaseIsRefusedWithTheSnapshotFailedWord()
    {
        using var data = TempDir.For("bk-pack-");
        using var staging = TempDir.For("bk-stage-");
        File.WriteAllText(Path.Combine(data, "coai.db"), "this is not a database, only text of some length so that it is not empty");

        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"));

        packed.Should().BeNull();
        refusal!.Reason.Should().Be("snapshot-failed");
    }

    [Fact]
    public void AnEarlierStagingCopyIsEmptiedFirst()
    {
        using var data = TempDir.For("bk-pack-");
        using var staging = TempDir.For("bk-stage-");
        Directory.CreateDirectory(Path.Combine(staging, "s"));
        File.WriteAllText(Path.Combine(staging, "s", "leftover.bin"), "old");

        BackupDatabasePack.Pack(Path.Combine(data, "coai.db"), Path.Combine(staging, "s"));

        File.Exists(Path.Combine(staging, "s", "leftover.bin")).Should().BeFalse();
    }
}
