using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupByHandKit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// Plan gate finding 6 and the jq decision (D16, D19 of <c>research/PLAN_data_folder_backup.md</c>): the scripts of the restore by hand enforce the boundary the command enforces — no link on the way
/// to a source file, none at the target, every destination below the staging folder by its real path — and each script, given a hostile link, refuses and writes nothing. The shell script needs
/// <c>jq</c> and says so first, before it looks at anything else. The PowerShell script's test runs wherever <c>pwsh</c> is and a link can be made (the Windows runner of CI).
/// </summary>
public sealed class BackupRestoreByHandHostileTests
{
    private static string Point(Bed bed, int minute) => BackupKit.DatedFolder(bed.Settings, BackupKit.Id(minute));

    /// <summary>Moves <paramref name="folder"/> to <paramref name="elsewhere"/> and leaves a link to it at its place.</summary>
    private static void LinkFolder(string folder, string elsewhere)
    {
        Directory.Move(folder, elsewhere);
        Directory.CreateSymbolicLink(folder, elsewhere);
    }

    private static void LinkFile(string file, string elsewhere)
    {
        File.Move(file, elsewhere);
        File.CreateSymbolicLink(file, elsewhere);
    }

    private static void NothingWritten(Bed bed, string target)
    {
        Directory.Exists(target).Should().BeFalse("a refused restore makes nothing at the target");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty("and leaves no staging folder");
    }

    private static void Refused((int Code, string Out, string Err) ran, string because)
    {
        ran.Code.Should().Be(74, $"{because}: {ran.Err}");
        ran.Err.Should().Contain("restore-by-hand");
    }

    public static TheoryData<string> Attacks() => ["restore-point", "data", "folder-below-data", "in-folder", "manifest", "complete", "marker"];

    [Theory]
    [MemberData(nameof(Attacks))]
    public async Task TheShellScriptRefusesALinkOnTheWayToAnySource_AndWritesNothing(string attack)
    {
        NeedShell();
        using var bed = await Make(2, between: (data, minute) => BackupKit.Put(data, "sessions/a.json", $"{{\"a\":{minute}}}"));
        using var outside = TempDir.For("bk-hostile-out-");
        var (folder, elsewhere) = (Point(bed, 2), Path.Combine(outside, "moved"));
        switch (attack)
        {
            case "restore-point": LinkFolder(folder, elsewhere); break;
            case "data": LinkFolder(Path.Combine(folder, "data"), elsewhere); break;
            case "folder-below-data": LinkFolder(Path.Combine(Point(bed, 1), "data", "prompts"), elsewhere); break;
            case "in-folder": LinkFolder(Point(bed, 1), elsewhere); break;
            case "manifest": LinkFile(Path.Combine(folder, "manifest.json"), elsewhere); break;
            case "complete": LinkFile(Path.Combine(folder, "complete.json"), elsewhere); break;
            default: LinkFile(Path.Combine(bed.Settings.Home, BackupHomeMarker.FileName), elsewhere); break;
        }

        var target = Path.Combine(bed.Out, "restored");
        Refused(Script(bed.Settings.Home, BackupKit.Id(2), target), attack);

        NothingWritten(bed, target);
    }

    [Fact]
    public async Task TheShellScriptRefusesATargetThatIsALink_AndLeavesWhatItPointsAtAlone()
    {
        NeedShell();
        using var bed = await Make();
        using var elsewhere = TempDir.For("bk-hostile-elsewhere-");
        var target = Path.Combine(bed.Out, "restored");
        Directory.CreateSymbolicLink(target, elsewhere);

        var ran = Script(bed.Settings.Home, BackupKit.Id(1), target);

        Refused(ran, "a target that is a link");
        ran.Err.Should().Contain("link");
        Directory.GetFileSystemEntries(elsewhere).Should().BeEmpty("the folder the link points at was not written into");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
    }

    [Fact]
    public async Task TheShellScriptRestoresIntoAnExistingEmptyFolderWithoutRemovingIt()
    {
        NeedShell();
        using var bed = await Make();
        var target = Path.Combine(bed.Out, "picked");
        Directory.CreateDirectory(target);

        var ran = Script(bed.Settings.Home, BackupKit.Id(1), target);

        ran.Code.Should().Be(0, ran.Err);
        Hashes(target).Should().ContainKey("sessions/a.json");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public async Task TheShellScriptRestoresIntoAnExistingEmptyFolderOfAParentThatCannotBeWritten()
    {
        NeedShell();
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "a privileged process ignores a read-only folder");
        using var bed = await Make();
        var parent = Path.Combine(bed.Out, "locked");
        var target = Path.Combine(parent, "picked");
        Directory.CreateDirectory(target);
        ReadOnly(parent);
        try
        {
            var ran = Script(bed.Settings.Home, BackupKit.Id(1), target);

            ran.Code.Should().Be(0, ran.Err);
            Hashes(target).Should().ContainKey("sessions/a.json");
        }
        finally
        {
            Writable(parent);
        }
    }

    [Fact]
    public void TheShellScriptSaysJqIsNeededBeforeItLooksAtAnythingElse()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the shell script runs where there is a sh");
        using var nothing = TempDir.For("bk-nopath-");

        var ran = RunOn(nothing.Path, "/bin/sh", Path.Combine(Scripts, "restore-by-hand.sh"));

        ran.Code.Should().Be(74, "jq is checked first, even before the arguments");
        ran.Err.Should().Contain("jq");
    }

    [Fact]
    public async Task ThePowerShellScriptRefusesALinkOnTheWayToASourceOrAtTheTarget()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await Make(2, between: (data, minute) => BackupKit.Put(data, "sessions/a.json", $"{{\"a\":{minute}}}"));
        using var outside = TempDir.For("bk-hostile-out-");
        var attempts = 0;
        foreach (var attack in new[] { "in-folder", "data", "target" })
        {
            var target = Path.Combine(bed.Out, $"restored-{attack}");
            var moved = Path.Combine(outside, attack);
            try
            {
                switch (attack)
                {
                    case "in-folder": LinkFolder(Point(bed, 1), moved); break;
                    case "data": LinkFolder(Path.Combine(Point(bed, 2), "data"), moved); break;
                    default: Directory.CreateSymbolicLink(target, outside); break;
                }
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                Assert.Skip($"this machine does not let a test make a link ({e.Message})");
            }

            var ran = RunOn(PathWithoutCoai(), "pwsh", "-NoProfile", "-File", Path.Combine(Scripts, "restore-by-hand.ps1"), "-BackupHome", bed.Settings.Home, "-Id", BackupKit.Id(2), "-To", target);

            Refused(ran, attack);
            Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty(attack);
            attempts++;
            if (attack != "target")
            {
                Directory.Delete(attack == "in-folder" ? Point(bed, 1) : Path.Combine(Point(bed, 2), "data"));
                Directory.Move(moved, attack == "in-folder" ? Point(bed, 1) : Path.Combine(Point(bed, 2), "data"));
            }
        }

        attempts.Should().Be(3);
        Directory.GetFileSystemEntries(outside).Should().BeEmpty("nothing was written through a link");
    }
}
