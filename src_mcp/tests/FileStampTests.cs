using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>E1.S3.T4 — the stamp a backup takes before and after it reads a file (size, modification time and, on Linux, the change time).</summary>
public sealed class FileStampTests
{
    private static FileStamp Stamp(string path) => ((FileStampRead.Stamped)FileStamps.Of(path)).Stamp;

    [Fact]
    public void ANamelessPath_IsMissing()
    {
        using var dir = TempDir.For("stamp-");

        FileStamps.Of(dir.At("nothing.json")).Should().BeOfType<FileStampRead.Missing>();
        FileStamps.Of(dir.At("no-folder", "nothing.json")).Should().BeOfType<FileStampRead.Missing>();
    }

    [Fact]
    public void AFileThatIsNotTouched_StampsEqualTwice_AndItsSizeIsItsSize()
    {
        using var dir = TempDir.For("stamp-");
        File.WriteAllBytes(dir.At("a"), new byte[1234]);

        var first = Stamp(dir.At("a"));

        first.Should().Be(Stamp(dir.At("a")));
        first.Size.Should().Be(1234);
    }

    [Fact]
    public void AnAppend_ChangesTheStamp()
    {
        using var dir = TempDir.For("stamp-");
        File.WriteAllText(dir.At("a"), "one\n");
        var before = Stamp(dir.At("a"));

        File.AppendAllText(dir.At("a"), "two\n");

        Stamp(dir.At("a")).Should().NotBe(before);
    }

    [Fact]
    public void ARewriteOfTheSameSize_WithANewModificationTime_ChangesTheStamp()
    {
        using var dir = TempDir.For("stamp-");
        File.WriteAllText(dir.At("a"), "aaaa");
        File.SetLastWriteTimeUtc(dir.At("a"), new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var before = Stamp(dir.At("a"));

        File.WriteAllText(dir.At("a"), "bbbb");
        File.SetLastWriteTimeUtc(dir.At("a"), new DateTime(2026, 1, 1, 0, 0, 5, DateTimeKind.Utc));

        var after = Stamp(dir.At("a"));
        after.Size.Should().Be(before.Size);
        after.Should().NotBe(before);
    }

    [Fact]
    public void OnLinux_ARewriteThatKeepsTheSizeAndPutsTheModificationTimeBack_IsStillSeenByTheChangeTime()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "only Linux gives a change time; the other platforms compare size and modification time");
        using var dir = TempDir.For("stamp-");
        var moment = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.WriteAllText(dir.At("a"), "aaaa");
        File.SetLastWriteTimeUtc(dir.At("a"), moment);
        var before = Stamp(dir.At("a"));
        Thread.Sleep(50);

        File.WriteAllText(dir.At("a"), "bbbb");
        File.SetLastWriteTimeUtc(dir.At("a"), moment);

        var after = Stamp(dir.At("a"));
        after.HasChangeTime.Should().BeTrue();
        (after.Size, after.ModifiedTicks).Should().Be((before.Size, before.ModifiedTicks), "this is the case a size and an mtime cannot tell apart");
        after.ChangedNs.Should().BeGreaterThan(before.ChangedNs);
        after.Should().NotBe(before);
    }
}
