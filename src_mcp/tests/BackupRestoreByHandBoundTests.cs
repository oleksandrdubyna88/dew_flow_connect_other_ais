using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupByHandKit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// The backup code gate's findings on the restore by hand (<c>scripts/backup/restore-by-hand.sh</c> and <c>.ps1</c>): a staging folder this run made and nothing else is ever removed, <c>Keys/</c> and <c>SERVERS/</c> are refused as
/// <c>keys/</c> and <c>servers/</c> are, a database that expands past the size its manifest declares is stopped, the manifest is read in one pass (no program started per file), and a long restore says where it is.
/// </summary>
public sealed class BackupRestoreByHandBoundTests
{

    private static string Point(Bed bed) => BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1));

    private static void Refused((int Code, string Out, string Err) ran, string expected)
    {
        ran.Code.Should().Be(74, ran.Err);
        ran.Err.Should().Contain(expected);
    }

    // ---- the staging folder ----

    [Fact]
    public async Task AFolderThatWasAlreadyThereWithTheOldPredictableStagingName_IsLeftAlone_AndTheRestoreGoesOn()
    {
        NeedShell();
        using var bed = await Make();
        var lure = Path.Combine(bed.Out, ".coai-restore-hand-$");
        Directory.CreateDirectory(lure);
        File.WriteAllText(Path.Combine(lure, "precious.txt"), "not made by the restore");

        var ran = Script(bed.Settings.Home, BackupKit.Id(1), bed.Target);

        ran.Code.Should().Be(0, ran.Err);
        File.ReadAllText(Path.Combine(lure, "precious.txt")).Should().Be("not made by the restore", "a folder this run did not make is never removed");
        Hashes(bed.Target).Should().ContainKey("sessions/a.json");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-hand.*").Should().BeEmpty("the folder this run made is gone");
    }

    [Fact]
    public async Task ThePowerShellScriptRefusesKeysAndServersInAnyLetterCase()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await Make();
        var original = BackupKit.PointOf(bed.Settings, BackupKit.Id(1));
        foreach (var path in new[] { "Keys/claude/k1", "SERVERS/x" })
        {
            Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "sessions/a.json" ? entry with { Path = path } : entry)] }, original);

            Refused(PowerShell(bed.Settings.Home, BackupKit.Id(1), bed.Target), "keys/ or servers/");
        }
    }

    // ---- one pass over the manifest, and progress ----

    private static string Shims(TempDir bin, string log, params string[] tools)
    {
        foreach (var tool in tools)
        {
            var real = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator).Select(folder => Path.Combine(folder, tool)).First(File.Exists);
            var shim = Path.Combine(bin, tool);
            File.WriteAllText(shim, $"#!/bin/sh\necho {tool} >> \"{log}\"\nexec \"{real}\" \"$@\"\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(shim, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        return bin.Path + Path.PathSeparator + PathWithoutCoai();
    }
}
