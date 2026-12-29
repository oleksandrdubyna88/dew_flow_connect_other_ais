using System.Runtime.Versioning;
using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ported file status and its <c>statx</c> read: a folder is named by its device and inode, never by its
/// spelling. The layout half is pure and runs on every platform; the half that asks the kernel runs on Linux.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class FileStatusTests
{
    private const uint TypeAndInode = 0x101;

    // ---------- the real call: Linux only ----------

    private static FileStatus Found(StatxRead result) => result.Should().BeOfType<StatxRead.Read>().Subject.Status;

    private static FileStatus Of(string path) => Found(LinuxStatx.OfPath(path, 0, TypeAndInode));
}
