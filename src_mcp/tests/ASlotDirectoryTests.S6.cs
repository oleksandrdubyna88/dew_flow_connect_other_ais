using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-S6): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    [Theory]
    [InlineData(0x1A4)]
    [InlineData(0x1A0)]
    [InlineData(0x184)]
    public void S6_AFileThatGroupOrOthersMayRead_IsRefused_AndLeftAlone(int mode)
    {
        var directory = Fresh();
        var path = Path.Combine(directory.Path, "heavy-0");
        File.WriteAllText(path, string.Empty);
        File.SetUnixFileMode(path, (UnixFileMode)mode);

        directory.Take("heavy-0").Should().BeOfType<Hold.Unusable>().Which.Cause.Message.Should().Contain(path).And.Contain("readable");
        directory.Probe("heavy-0").Should().Be(LockProbe.Unknown);
        ModeOf(path).Should().Be((UnixFileMode)mode, "the file is refused, not repaired");
    }

    [Fact]
    public void S6_InTheSharedFolder_OthersMayNotReadAFile_ButTheGroupMay()
    {
        var shared = SharedAt(_bed.At("shared"));
        var other = Path.Combine(shared.Path, "heavy-0");
        File.WriteAllText(other, string.Empty);
        File.SetUnixFileMode(other, (UnixFileMode)0x1B4);
        var group = Path.Combine(shared.Path, "heavy-1");
        File.WriteAllText(group, string.Empty);
        File.SetUnixFileMode(group, (UnixFileMode)0x1A0);

        shared.Take("heavy-0").Should().BeOfType<Hold.Unusable>().Which.Cause.Message.Should().Contain(other).And.Contain("others");
        shared.Take("heavy-1").Should().BeOfType<Hold.Taken>().Which.Stream.Dispose();
    }

}
