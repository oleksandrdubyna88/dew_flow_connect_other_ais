using System.Diagnostics;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupByHandKit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// The backup code gate's second round on the restore by hand: a target that is the data folder in use, inside it or around it is refused before any staging folder is made (the rule of
/// <c>coai-mcp --backup-restore</c>, real paths compared), and one big file that is copied, hashed or unpacked is never a silent wait. The shell script is run here; the PowerShell one
/// has the same cases behind <c>OnPath("pwsh")</c> and runs where PowerShell is.
/// </summary>
public sealed class BackupRestoreByHandGuardTests
{
    private static Dictionary<string, string> Live(string dataDirectory, string side = "") =>
        new() { ["COAI_DATA_DIR"] = dataDirectory, ["COAI_DATA_SIDE"] = side };

    private static void RefusedAsTheDataFolder((int Code, string Out, string Err) ran)
    {
        ran.Code.Should().Be(74, ran.Err);
        ran.Err.Should().Contain("the data folder in use").And.Contain("Nothing was changed");
    }

    [Fact]
    public async Task AnEmptyDataFolderInUseIsNeverRestoredInto_AndNothingIsMade()
    {
        NeedShell();
        using var bed = await Make();
        var live = Path.Combine(bed.Out, "live");
        Directory.CreateDirectory(live);

        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), live, Live(live));

        RefusedAsTheDataFolder(ran);
        Directory.EnumerateFileSystemEntries(live).Should().BeEmpty("a restore never writes into the data folder in use, not even an empty one, and no staging folder is made in it");
    }

    [Fact]
    public async Task AFolderInsideTheDataFolderInUseIsRefused_BeforeItIsMade()
    {
        NeedShell();
        using var bed = await Make();
        var live = Path.Combine(bed.Out, "live");
        Directory.CreateDirectory(live);
        var inside = Path.Combine(live, "restored");

        RefusedAsTheDataFolder(ScriptWith(bed.Settings.Home, BackupKit.Id(1), inside, Live(live)));

        Directory.Exists(inside).Should().BeFalse();
        Directory.EnumerateFileSystemEntries(live).Should().BeEmpty();
    }

    [Fact]
    public async Task AFolderThatWouldHoldTheDataFolderInUseIsRefused_EvenWhenNeitherIsThereYet()
    {
        NeedShell();
        using var bed = await Make();
        var around = Path.Combine(bed.Out, "around");
        var live = Path.Combine(around, "data", "coai");

        RefusedAsTheDataFolder(ScriptWith(bed.Settings.Home, BackupKit.Id(1), around, Live(live)));

        Directory.Exists(around).Should().BeFalse("nothing was made");
    }

    [Fact]
    public async Task TheRealPathsAreCompared_SoALinkToTheDataFolderIsTheDataFolder()
    {
        NeedShell();
        using var bed = await Make();
        var real = Path.Combine(bed.Out, "real");
        Directory.CreateDirectory(real);
        var link = Path.Combine(bed.Out, "link");
        Directory.CreateSymbolicLink(link, real);

        RefusedAsTheDataFolder(ScriptWith(bed.Settings.Home, BackupKit.Id(1), real, Live(link)));
        RefusedAsTheDataFolder(ScriptWith(bed.Settings.Home, BackupKit.Id(1), Path.Combine(real, "sub"), Live(link)));

        Directory.EnumerateFileSystemEntries(real).Should().BeEmpty();
    }

    [Fact]
    public async Task ASiblingWithTheSameBeginningIsNotTheDataFolder_AndTheSideIsPartOfIt()
    {
        NeedShell();
        using var bed = await Make();
        var root = Path.Combine(bed.Out, "root");
        Directory.CreateDirectory(Path.Combine(root, "s1"));

        var sibling = ScriptWith(bed.Settings.Home, BackupKit.Id(1), Path.Combine(root, "s1-restored"), Live(root, "s1"));
        var other = ScriptWith(bed.Settings.Home, BackupKit.Id(1), Path.Combine(root, "other"), Live(root, "s1"));
        var inside = ScriptWith(bed.Settings.Home, BackupKit.Id(1), Path.Combine(root, "s1", "x"), Live(root, "s1"));

        sibling.Code.Should().Be(0, sibling.Err);
        other.Code.Should().Be(0, other.Err);
        RefusedAsTheDataFolder(inside);
    }

    [Fact]
    public async Task WithNoFolderNamed_TheDefaultDataFolderOfTheUserIsTheOneThatIsGuarded()
    {
        NeedShell();
        using var bed = await Make();
        var home = Path.Combine(bed.Out, "home");
        var fallback = Path.Combine(home, ".local", "share", "coai-mcp");
        Directory.CreateDirectory(fallback);
        var environment = new Dictionary<string, string> { ["COAI_DATA_DIR"] = string.Empty, ["COAI_DATA_SIDE"] = string.Empty, ["HOME"] = home, ["XDG_DATA_HOME"] = string.Empty };

        RefusedAsTheDataFolder(ScriptWith(bed.Settings.Home, BackupKit.Id(1), fallback, environment));
    }

    [Fact]
    public async Task ThePowerShellScriptRefusesTheDataFolderInUseToo()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await Make();
        var live = Path.Combine(bed.Out, "live");
        Directory.CreateDirectory(live);

        var ran = PowerShellWith(bed.Settings.Home, BackupKit.Id(1), live, Live(live));

        RefusedAsTheDataFolder(ran);
        Directory.EnumerateFileSystemEntries(live).Should().BeEmpty();
    }

    // ---- one big file is never a silent wait ----

    /// <summary>A folder with a <c>sha256sum</c> that takes its time and then is the real one, found once, here, outside that folder: every file takes long enough for the heartbeat to be seen.</summary>
    private static string SlowHashPath(TempDir bin)
    {
        var real = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder, "sha256sum")).First(File.Exists);
        var shim = Path.Combine(bin, "sha256sum");
        File.WriteAllText(shim, $"#!/bin/sh\nsleep 0.3\nexec \"{real}\" \"$@\"\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(shim, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return bin.Path + Path.PathSeparator + PathWithoutCoai();
    }

    [Fact]
    public async Task OneFileThatTakesLong_SaysItIsStillWorkingOnIt_NamingTheFileAndTheSeconds()
    {
        NeedShell();
        using var bed = await Make();
        using var bin = TempDir.For("bk-shim-");
        var environment = new Dictionary<string, string> { ["COAI_RESTORE_PROGRESS_SECONDS"] = "0", ["COAI_RESTORE_HEARTBEAT_BYTES"] = "0" };

        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, environment, SlowHashPath(bin));

        ran.Code.Should().Be(0, ran.Err);
        Regex.Matches(ran.Err, @"restore-by-hand: still working on coai\.db \(\d+ s; \d+ of \d+ files done\)").Should().NotBeEmpty("the database is hashed twice and unpacked; the person sees it is alive");
        Regex.Matches(ran.Err, @"restore-by-hand: still working on sessions/a\.json ").Should().NotBeEmpty("a plain file is copied and hashed with the same line");
        Hashes(bed.Target).Should().ContainKey("coai.db");
    }

    [Fact]
    public async Task AFileUnderTheBound_GetsNoHeartbeat_SoManySmallFilesStartNoProgramEach()
    {
        NeedShell();
        using var bed = await Make();
        using var bin = TempDir.For("bk-shim-");
        var environment = new Dictionary<string, string> { ["COAI_RESTORE_PROGRESS_SECONDS"] = "0" };

        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, environment, SlowHashPath(bin));

        ran.Code.Should().Be(0, ran.Err);
        ran.Err.Should().NotContain("still working on", "none of the files reaches the default 4 MiB, so no heartbeat is started for any of them");
    }

    [Fact]
    public async Task AFailureInTheMiddleOfAHeartbeat_LeavesNothingRunningAndNothingBehind()
    {
        NeedShell();
        using var bed = await Make();
        using var bin = TempDir.For("bk-shim-");
        File.AppendAllText(Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data", "sessions", "a.json"), "damaged");
        var environment = new Dictionary<string, string> { ["COAI_RESTORE_PROGRESS_SECONDS"] = "0", ["COAI_RESTORE_HEARTBEAT_BYTES"] = "0" };

        var watch = Stopwatch.StartNew();
        var ran = ScriptWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, environment, SlowHashPath(bin));

        ran.Code.Should().Be(74, ran.Err);
        ran.Err.Should().Contain("is damaged");
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(60), "the harness read the end of both pipes, so no loop of the heartbeat outlived the script");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
    }

    [Fact]
    public async Task ThePowerShellScriptSaysItIsStillWorkingOnABigFileToo()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await Make();
        var environment = new Dictionary<string, string> { ["COAI_RESTORE_PROGRESS_SECONDS"] = "0", ["COAI_RESTORE_HEARTBEAT_BYTES"] = "0" };

        var ran = PowerShellWith(bed.Settings.Home, BackupKit.Id(1), bed.Target, environment);

        ran.Code.Should().Be(0, ran.Err);
        ran.Err.Should().MatchRegex(@"restore-by-hand: still working on coai\.db \(\d+ s; \d+ of \d+ files done\)");
    }

    /// <summary>The script cannot be run here without PowerShell, so what it must be is read from its text: ONE buffer of a megabyte, made at the start of the run and used by the hash and the copy, never one per file.</summary>
    [Fact]
    public void ThePowerShellScriptAllocatesItsMegabyteBufferOnce_AndTheHashAndTheCopyReuseIt()
    {
        var text = File.ReadAllText(Path.Combine(Scripts, "restore-by-hand.ps1"));
        var code = string.Join('\n', text.Split('\n').Where(line => !line.TrimStart().StartsWith('#')));

        Regex.Matches(code, @"New-Object byte\[\]\s+1048576").Should().HaveCount(1, "a second allocation is one per file again");
        code.Should().Contain("$script:chunk = New-Object byte[] 1048576");
        Regex.Matches(code, @"\.Read\(\$script:chunk, 0, \$script:chunk\.Length\)").Should().HaveCount(2, "Get-Sha and Copy-Chunked read through it");
        code.IndexOf("$script:chunk = New", StringComparison.Ordinal).Should().BeLessThan(code.IndexOf("function Get-Sha", StringComparison.Ordinal), "made before the first function that uses it can run");
    }
}
