using System.Diagnostics;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;
using static CoaiMcp.Tests.BackupRestoreKit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S2 of <c>todo/PLAN_data_folder_backup.md</c> (D16): the procedure by hand gives exactly the files of the chosen manifest. A series with a file added, one changed and one deleted is restored by
/// the command and by the script; the two results are the same set of files, hash by hash, and the deleted file is in neither. The script refuses what the manifest rules refuse and names a damaged file.
/// The README and the help text say how.
/// </summary>
public sealed class BackupRestoreByHandTests
{
    private static string Scripts => Path.Combine(RepoPaths.Root(), "scripts", "backup");

    private static bool OnPath(string tool) =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator).Any(folder => folder.Length > 0 && File.Exists(Path.Combine(folder, tool)));

    private static void NeedShell()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the sh script runs where there is a sh; the PowerShell script has its own test");
        Assert.SkipUnless(OnPath("jq") && OnPath("gzip") && OnPath("sha256sum"), "the script needs jq, gzip and sha256sum");
    }

    private static (int Code, string Out, string Err) Run(string program, params string[] args)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        return OneShotProcess.Run(info, TimeSpan.FromMinutes(2));
    }

    private static (int Code, string Out, string Err) Script(string home, string id, string target) =>
        Run("/bin/sh", Path.Combine(Scripts, "restore-by-hand.sh"), home, id, target);

    private static async Task<Bed> ASeriesWithAnAddedAChangedAndADeletedFile() =>
        await Make(3, between: (data, minute) =>
        {
            switch (minute)
            {
                case 2:
                    BackupKit.Put(data, "sessions/a.json", "{\"a\":2}");
                    BackupKit.Put(data, "sessions/c.json", "{\"c\":3}");
                    break;
                case 3:
                    File.Delete(Path.Combine(data, "usage.jsonl"));
                    break;
            }
        });

    [Fact]
    public async Task TheScriptAndTheCommandGiveTheSameFiles_HashByHash_AndTheDeletedFileIsInNeither()
    {
        NeedShell();
        using var bed = await ASeriesWithAnAddedAChangedAndADeletedFile();
        var byCommand = Path.Combine(bed.Out, "by-command");
        var byHand = Path.Combine(bed.Out, "by-hand");

        var command = await Restore(bed, bed.Request(string.Empty, byCommand));
        var (code, stdout, stderr) = Script(bed.Settings.Home, BackupKit.Id(3), byHand);

        command.Ok.Should().BeTrue(command.Sentence);
        code.Should().Be(0, stderr);
        stdout.Should().Contain("restored");
        var commandFiles = Hashes(byCommand);
        commandFiles.Remove("backup/identity.json");
        var handFiles = Hashes(byHand);
        handFiles.Should().Equal(commandFiles, "the same set of files with the same hashes; the command alone also writes the series id");
        handFiles.Keys.Should().NotContain("usage.jsonl").And.Contain("sessions/c.json");
        handFiles["sessions/a.json"].Should().Be(BackupKit.Sha(Path.Combine(bed.Data, "sessions", "a.json")), "the changed file is the changed one");
        Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
    }

    [Fact]
    public async Task TheScriptRefusesWhatTheManifestRulesRefuse_AndWritesNothing()
    {
        NeedShell();
        using var bed = await Make();
        var original = BackupKit.PointOf(bed.Settings, BackupKit.Id(1));
        foreach (var path in new[] { "../outside.txt", "/srv/outside.txt", "keys/claude/k1", "sessions//a.json", "C:x" })
        {
            Plant(bed, BackupKit.Id(1), manifest => manifest with { Files = [.. manifest.Files.Select(entry => entry.Path == "sessions/a.json" ? entry with { Path = path } : entry)] }, original);
            var target = Path.Combine(bed.Out, "refused");

            var (code, _, stderr) = Script(bed.Settings.Home, BackupKit.Id(1), target);

            code.Should().Be(74, $"{path}: {stderr}");
            stderr.Should().Contain("restore-by-hand");
            Directory.Exists(target).Should().BeFalse($"{path} wrote nothing");
            Directory.EnumerateFileSystemEntries(bed.Out, ".coai-restore-*").Should().BeEmpty();
        }
    }

    [Fact]
    public async Task TheScriptNamesADamagedFile_AndARefusesANonEmptyFolderAndALink()
    {
        NeedShell();
        using var bed = await Make();
        var data = Path.Combine(BackupKit.DatedFolder(bed.Settings, BackupKit.Id(1)), "data");
        var damaged = Path.Combine(data, "prompts", "p.md");
        var original = File.ReadAllText(damaged);
        File.WriteAllText(damaged, "PROMPT");

        var (code, _, stderr) = Script(bed.Settings.Home, BackupKit.Id(1), Path.Combine(bed.Out, "damaged"));

        code.Should().Be(74);
        stderr.Should().Contain("prompts/p.md");
        Directory.Exists(Path.Combine(bed.Out, "damaged")).Should().BeFalse();

        File.WriteAllText(damaged, original);
        var full = Path.Combine(bed.Out, "full");
        Directory.CreateDirectory(full);
        File.WriteAllText(Path.Combine(full, "mine"), "x");
        Script(bed.Settings.Home, BackupKit.Id(1), full).Code.Should().Be(74, "a folder with anything in it is refused");

        var link = Path.Combine(data, "usage.jsonl");
        var elsewhere = Path.Combine(bed.Out, "elsewhere.jsonl");
        File.Move(link, elsewhere);
        File.CreateSymbolicLink(link, elsewhere);
        var (linkCode, _, linkErr) = Script(bed.Settings.Home, BackupKit.Id(1), Path.Combine(bed.Out, "linked"));
        linkCode.Should().Be(74);
        linkErr.Should().Contain("usage.jsonl");
    }

    [Fact]
    public async Task ThePowerShellScriptGivesTheSameFilesAsTheCommand()
    {
        Assert.SkipUnless(OnPath("pwsh"), "pwsh is not on this machine; the check runs where it is (the CI runners have it)");
        using var bed = await ASeriesWithAnAddedAChangedAndADeletedFile();
        var byCommand = Path.Combine(bed.Out, "by-command");
        var byHand = Path.Combine(bed.Out, "by-hand");
        (await Restore(bed, bed.Request(string.Empty, byCommand))).Ok.Should().BeTrue();

        var (code, _, stderr) = Run("pwsh", "-NoProfile", "-File", Path.Combine(Scripts, "restore-by-hand.ps1"), "-BackupHome", bed.Settings.Home, "-Id", BackupKit.Id(3), "-To", byHand);

        code.Should().Be(0, stderr);
        var commandFiles = Hashes(byCommand);
        commandFiles.Remove("backup/identity.json");
        Hashes(byHand).Should().Equal(commandFiles);
    }

    [Fact]
    public void TheReadmeAndTheHelpTextTellHowToRestore_WithTheCommandAndByHand()
    {
        var readme = File.ReadAllText(Path.Combine(RepoPaths.Root(), "README.md"));
        var help = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Program.cs"));

        readme.Should().Contain("--backup-restore").And.Contain("restore-by-hand.sh").And.Contain("restore-by-hand.ps1").And.Contain("Continue this series here");
        help.Should().Contain("`--backup-restore").And.Contain("restore-by-hand");
    }
}
