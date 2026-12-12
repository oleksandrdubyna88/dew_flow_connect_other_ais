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
    private const int FilesForProgress = 2100;

    private static string Point(Bed bed) => BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1));

    private static void Refused((int Code, string Out, string Err) ran, string expected)
    {
        ran.Code.Should().Be(74, ran.Err);
        ran.Err.Should().Contain(expected);
    }

    private static Task<Bed> WithFiles(int count) =>
        Make(1, between: (data, _) =>
        {
            for (var index = 0; index < count; index++)
            {
                BackupKit.Put(data, $"sessions/d{index % 40:00}/f{index}.json", $"{{\"n\":{index}}}");
            }
        });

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
    public async Task ARefusedRestoreRemovesTheStagingFolderItMade_AndOnlyThat()
    {
        NeedShell();
        using var bed = await Make();
        var neighbour = Path.Combine(bed.Out, ".coai-restore-hand-neighbour");
        Directory.CreateDirectory(neighbour);
        Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "sessions/a.json" ? entry with { Path = "../x" } : entry)] });

        Refused(Script(bed.Settings.Home, BackupKit.Id(1), bed.Target), "restore-by-hand");

        Directory.Exists(neighbour).Should().BeTrue();
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-hand.*").Should().BeEmpty();
        Directory.Exists(bed.Target).Should().BeFalse();
    }

    [Fact]
    public void ThePowerShellScriptMakesItsStagingFolderByANameNobodyChose_AndRemovesOnlyAFolderItMade()
    {
        var text = File.ReadAllText(Path.Combine(Scripts, "restore-by-hand.ps1"));

        text.Should().NotContain(".coai-restore-hand-$PID", "a name a person can predict is a name a person can plant");
        text.Should().Contain("$created = $true").And.Contain("-not $done -and $created");
    }

    // ---- keys/ and servers/ in any letter case ----

    [Theory]
    [InlineData("Keys/claude/k1")]
    [InlineData("SERVERS/x")]
    [InlineData("sErVeRs")]
    public async Task TheShellScriptRefusesKeysAndServersInAnyLetterCase(string path)
    {
        NeedShell();
        using var bed = await Make();
        Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "sessions/a.json" ? entry with { Path = path } : entry)] });

        Refused(Script(bed.Settings.Home, BackupKit.Id(1), bed.Target), "keys/ or servers/");

        Directory.Exists(bed.Target).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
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

    // ---- a stream that expands past its declared size ----

    private static async Task<Bed> AHomeWhoseDatabaseExpandsPastItsDeclaredSize(long declared)
    {
        var bed = await Make();
        var gzip = Path.Combine(Point(bed), "data", "coai.db.gz");
        File.Exists(gzip).Should().BeTrue("the seeded database is compressible, so it is stored as a gzip");
        using (var output = File.Create(gzip))
        using (var zip = new GZipStream(output, CompressionLevel.Fastest))
        {
            var block = new byte[1 << 20];
            for (var index = 0; index < 100; index++)
            {
                zip.Write(block);
            }
        }

        var (sha, size) = (BackupKit.Sha(gzip), new FileInfo(gzip).Length);
        Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "coai.db" ? entry with { Sha256 = sha, Size = size, PlainSize = declared } : entry)] });

        return bed;
    }

    [Fact]
    public async Task TheShellScriptStopsADatabaseThatExpandsPastItsDeclaredSize_AndNamesIt()
    {
        NeedShell();
        using var bed = await AHomeWhoseDatabaseExpandsPastItsDeclaredSize(declared: 1000);

        var ran = Script(bed.Settings.Home, BackupKit.Id(1), bed.Target);

        Refused(ran, "more than the 1000 bytes");
        ran.Err.Should().Contain("coai.db");
        Directory.Exists(bed.Target).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
    }

    [Fact]
    public async Task ThePowerShellScriptStopsADatabaseThatExpandsPastItsDeclaredSize_AndNamesIt()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await AHomeWhoseDatabaseExpandsPastItsDeclaredSize(declared: 1000);

        var ran = PowerShell(bed.Settings.Home, BackupKit.Id(1), bed.Target);

        Refused(ran, "more than the 1000 bytes");
        Directory.Exists(bed.Target).Should().BeFalse();
    }

    [Fact]
    public async Task TheShellScriptRefusesAGzipEntryThatDeclaresNoSize()
    {
        NeedShell();
        using var bed = await Make();
        Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "coai.db" ? entry with { PlainSize = null } : entry)] });

        Refused(Script(bed.Settings.Home, BackupKit.Id(1), bed.Target), "plain size");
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

    [Fact]
    public async Task TheShellScriptStartsNoGrepDirnameOrBasenamePerFile()
    {
        NeedShell();
        using var bed = await WithFiles(130);
        using var bin = TempDir.For("bk-shims-");
        var log = Path.Combine(bin, "calls.log");

        var ran = Script(bed.Settings.Home, BackupKit.Id(1), bed.Target, Shims(bin, log, "grep", "dirname", "basename"));

        ran.Code.Should().Be(0, ran.Err);
        Hashes(bed.Target).Keys.Count(name => name.StartsWith("sessions/d", StringComparison.Ordinal)).Should().Be(130);
        var calls = File.Exists(log) ? File.ReadAllLines(log).Length : 0;
        calls.Should().BeLessThan(8, "the names are checked in one jq pass; a call per file would be over 130");
    }

    [Fact]
    public async Task AFewHundredFilesAreRestoredWithAProgressLineWhenTheSecondsPass_NamingTheCurrentFile()
    {
        NeedShell();
        using var bed = await WithFiles(130);

        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, new Dictionary<string, string> { ["COAI_RESTORE_PROGRESS_SECONDS"] = "0" });

        ran.Code.Should().Be(0, ran.Err);
        Regex.Matches(ran.Err, @"restore-by-hand: \d+ of \d+ files: \S+").Should().NotBeEmpty("a long restore says where it is (here the interval is zero seconds)");
        ran.Err.Should().MatchRegex(@"restore-by-hand: 50 of \d+ files: ");
    }

    [Fact]
    public async Task ManyFilesGiveAProgressLineEveryThousand_AndTheTimeOfTheRunIsRecorded()
    {
        NeedShell();
        var files = int.TryParse(Environment.GetEnvironmentVariable("COAI_TEST_BYHAND_FILES"), out var asked) ? asked : FilesForProgress;
        using var bed = await WithFiles(files);
        var clock = Stopwatch.StartNew();

        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, new Dictionary<string, string>());

        clock.Stop();
        TestContext.Current.SendDiagnosticMessage("restore by hand of {0} small files: {1:0.0} s", files, clock.Elapsed.TotalSeconds);
        ran.Code.Should().Be(0, ran.Err);
        Hashes(bed.Target).Keys.Count(name => name.StartsWith("sessions/d", StringComparison.Ordinal)).Should().Be(files);
        var lines = Regex.Matches(ran.Err, @"restore-by-hand: (\d+) of (\d+) files: (\S+)").ToList();
        lines.Select(match => match.Groups[1].Value).Should().Contain("1000").And.Contain("2000");
        lines.Should().HaveCountLessThan(files / 100, "about one line a thousand files, never one a file");
        lines.Should().OnlyContain(match => match.Groups[3].Value.Contains('/'), "the current path is named");
    }
}
