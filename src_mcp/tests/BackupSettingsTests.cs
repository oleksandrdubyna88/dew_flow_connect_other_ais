using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S1.T2 and T3 of <c>research/PLAN_data_folder_backup.md</c> — the backup settings read from the layered settings (the environment the extension's settings
/// file becomes), the overlap rule on the SPELLED paths, and the home path. Nothing here may ask the disk: a backup folder is often a network share that hangs.
/// </summary>
public sealed class BackupSettingsTests
{
    private static readonly string Root = Path.Combine(TempDir.Root, "backup-settings");

    private static string Data => Path.Combine(Root, "data");

    private static string Elsewhere => Path.Combine(Root, "nas");

    private static Func<string, string?> Env(params (string Key, string Value)[] pairs)
    {
        var map = pairs.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        return name => map.GetValueOrDefault(name);
    }

    private static BackupSettings Usable(params (string Key, string Value)[] pairs)
    {
        var read = BackupSettings.Read(Env([("COAI_DATA_DIR", Data), .. pairs]));

        read.Should().BeOfType<BackupSettingsRead.Usable>(read is BackupSettingsRead.Refused refused ? refused.Refusal.Sentence : string.Empty);

        return ((BackupSettingsRead.Usable)read).Settings;
    }

    private static BackupRefusal Refused(params (string Key, string Value)[] pairs)
    {
        var read = BackupSettings.Read(Env([("COAI_DATA_DIR", Data), .. pairs]));

        read.Should().BeOfType<BackupSettingsRead.Refused>();

        return ((BackupSettingsRead.Refused)read).Refusal;
    }

    // ---------- the defaults, and the schedule ----------

    [Fact]
    public void WithNothingSet_TheScheduleIsDaily_TheSpeedIsUnlimited_AndNoFolderMeansNothingRuns()
    {
        var settings = Usable();

        settings.Schedule.Should().Be(BackupSchedule.Daily);
        settings.MaxKbps.Should().Be(0);
        settings.HasFolder.Should().BeFalse();
        settings.Home.Should().BeEmpty("no folder, no home");
        settings.RunsBackups.Should().BeFalse("with no folder nothing is backed up, whatever the schedule says");
    }

    [Theory]
    [InlineData("off", BackupSchedule.Off)]
    [InlineData("daily", BackupSchedule.Daily)]
    [InlineData("every12h", BackupSchedule.Every12Hours)]
    [InlineData("  Every12H ", BackupSchedule.Every12Hours)]
    [InlineData("DAILY", BackupSchedule.Daily)]
    public void EveryLegalWordIsRead_TrimmedAndWithoutRegardToCase(string word, BackupSchedule expected)
    {
        Usable(("COAI_BACKUP_SCHEDULE", word)).Schedule.Should().Be(expected);
    }

    [Theory]
    [InlineData("weekly")]
    [InlineData("12h")]
    [InlineData("every 12h")]
    [InlineData("on")]
    [InlineData("0")]
    public void AnUnknownScheduleWordIsRefused_NeverReadAsDaily_AndTheLegalWordsAreListed(string word)
    {
        var refusal = Refused(("COAI_BACKUP_SCHEDULE", word), ("COAI_BACKUP_DIR", Elsewhere));

        refusal.Reason.Should().Be("unknown-schedule");
        refusal.Sentence.Should().Contain("COAI_BACKUP_SCHEDULE").And.Contain($"'{word}'");
        refusal.Sentence.Should().Contain("off").And.Contain("daily").And.Contain("every12h");
    }

    [Fact]
    public void AnEmptyScheduleWordIsNotSet_NotUnknown()
    {
        Usable(("COAI_BACKUP_SCHEDULE", "   ")).Schedule.Should().Be(BackupSchedule.Daily);
    }

    // ---------- the speed cap ----------

    [Theory]
    [InlineData("0", 0)]
    [InlineData("200", 200)]
    [InlineData(" 4096 ", 4096)]
    [InlineData("10000000", 10_000_000)]
    public void TheSpeedCapIsAWholeNumberOfKilobytesASecond(string text, int expected)
    {
        Usable(("COAI_BACKUP_MAX_KBPS", text)).MaxKbps.Should().Be(expected);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("fast")]
    [InlineData("1.5")]
    [InlineData("10000001")]
    [InlineData("99999999999999999999")]
    public void ASpeedCapThatIsNotAWholeNumberInRangeIsRefused_WithTheRangeNamed(string text)
    {
        var refusal = Refused(("COAI_BACKUP_MAX_KBPS", text));

        refusal.Reason.Should().Be("bad-speed-cap");
        refusal.Sentence.Should().Contain("COAI_BACKUP_MAX_KBPS").And.Contain("10000000");
    }

    // ---------- the folder, the home and the name ----------

    [Fact]
    public void ANamedFolderIsKept_AndTheHomeIsInsideItUnderTheDefaultNameWhenThereIsNoSide()
    {
        var settings = Usable(("COAI_BACKUP_DIR", Elsewhere + Path.DirectorySeparatorChar));

        settings.HasFolder.Should().BeTrue();
        settings.Folder.Should().Be(Elsewhere, "the spelled path, normalised: no trailing separator");
        settings.Name.Should().Be("default");
        settings.Home.Should().Be(Path.Combine(Elsewhere, "coai-backups", "default"));
        settings.RunsBackups.Should().BeTrue();
        settings.DataDir.Should().Be(Data);
    }

    [Fact]
    public void WithADataSide_TheHomeIsNamedForIt_AndTheDataFolderIsTheSideInsideTheRoot()
    {
        var settings = Usable(("COAI_DATA_SIDE", "wsl-ubuntu"), ("COAI_BACKUP_DIR", Elsewhere));

        settings.Name.Should().Be("wsl-ubuntu");
        settings.DataDir.Should().Be(Path.Combine(Data, "wsl-ubuntu"));
        settings.Home.Should().Be(Path.Combine(Elsewhere, "coai-backups", "wsl-ubuntu"));
    }

    [Fact]
    public void TheHomePathAndItsNameAreOnePureFunction()
    {
        BackupHome.Of(Elsewhere, "wsl-ubuntu").Should().Be(new BackupHome("wsl-ubuntu", Path.Combine(Elsewhere, "coai-backups", "wsl-ubuntu")));
        BackupHome.Of(Elsewhere, string.Empty).Should().Be(new BackupHome("default", Path.Combine(Elsewhere, "coai-backups", "default")));
    }

    [Fact]
    public void ARelativeFolderIsRefused_BecauseItMeansWhateverTheWorkingFolderIs()
    {
        var refusal = Refused(("COAI_BACKUP_DIR", Path.Combine("nas", "backups")));

        refusal.Reason.Should().Be("folder-not-absolute");
        refusal.Sentence.Should().Contain("COAI_BACKUP_DIR");
    }

    // ---------- the overlap rule: the folder is never the data folder, inside it, or around it ----------

    [Fact]
    public void TheDataFolderItself_IsRefused()
    {
        Refused(("COAI_BACKUP_DIR", Data)).Reason.Should().Be("folder-overlaps-data");
    }

    [Fact]
    public void AFolderInsideTheDataFolder_IsRefused()
    {
        Refused(("COAI_BACKUP_DIR", Path.Combine(Data, "backups"))).Reason.Should().Be("folder-overlaps-data");
    }

    [Fact]
    public void AFolderThatContainsTheDataFolder_IsRefused_TheSideIncluded()
    {
        Refused(("COAI_BACKUP_DIR", Root)).Reason.Should().Be("folder-overlaps-data");
        Refused(("COAI_DATA_SIDE", "wsl-ubuntu"), ("COAI_BACKUP_DIR", Data)).Reason.Should().Be("folder-overlaps-data", "the data root holds the side's data folder");
    }

    [Fact]
    public void ASpelledPathWithDotsIsNormalisedBeforeItIsCompared()
    {
        Refused(("COAI_BACKUP_DIR", Path.Combine(Elsewhere, "..", "data", "inner"))).Reason.Should().Be("folder-overlaps-data");
        Usable(("COAI_BACKUP_DIR", Path.Combine(Data, "..", "nas"))).Folder.Should().Be(Elsewhere);
    }

    [Fact]
    public void ASiblingWhoseNameBeginsWithTheDataFoldersName_IsNotInsideIt()
    {
        Usable(("COAI_BACKUP_DIR", Data + "-backup")).HasFolder.Should().BeTrue();
        BackupSettings.Overlaps(Data + "-backup", Data, ignoreCase: false).Should().BeFalse();
        BackupSettings.Overlaps(Data, Data + "-backup", ignoreCase: false).Should().BeFalse();
    }

    [Fact]
    public void TheOverlapRuleHonoursTheCaseRuleOfThePlatform()
    {
        var upper = Path.Combine(Root, "DATA", "x");

        BackupSettings.Overlaps(upper, Data, ignoreCase: true).Should().BeTrue("on Windows and macOS DATA is data");
        BackupSettings.Overlaps(upper, Data, ignoreCase: false).Should().BeFalse("on Linux they are two folders");
    }

    [Fact]
    public void TheOverlapRuleIsSymmetricInTheSenseThatMattersToABackup()
    {
        BackupSettings.Overlaps(Data, Data, ignoreCase: false).Should().BeTrue();
        BackupSettings.Overlaps(Path.Combine(Data, "a"), Data, ignoreCase: false).Should().BeTrue();
        BackupSettings.Overlaps(Root, Data, ignoreCase: false).Should().BeTrue();
        BackupSettings.Overlaps(Elsewhere, Data, ignoreCase: false).Should().BeFalse();
    }

    [Fact]
    public void ADataSideThatCannotBeUsed_IsRefusedWithItsSentence_NotThrown()
    {
        var refusal = Refused(("COAI_DATA_SIDE", "wsl/node1"), ("COAI_BACKUP_DIR", Elsewhere));

        refusal.Reason.Should().Be("bad-data-side");
        refusal.Sentence.Should().Contain("COAI_DATA_SIDE");
    }

    // ---------- no settings code touches the disk ----------

    private static readonly string[] SettingsFiles =
    [
        "src_mcp/src/Server/Backup/BackupSettings.cs",
        "src_mcp/src/Server/Backup/BackupSchedule.cs",
        "src_mcp/src/Server/Backup/BackupHome.cs",
        "src_mcp/src/Server/Backup/BackupDue.cs",
    ];

    /// <summary>What asks the disk: the static file-system classes, a drive, a file info, a mount.</summary>
    private static readonly System.Text.RegularExpressions.Regex AsksTheDisk =
        new(@"\b(File|Directory|DriveInfo|FileInfo|DirectoryInfo|FileSystemInfo)\s*\.|new\s+(DriveInfo|FileInfo|DirectoryInfo)\b|\bPath\s*\.\s*Exists\b|\bFileStream\b",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    [Fact]
    public void NoSettingsCodeAsksTheDisk()
    {
        foreach (var file in SettingsFiles)
        {
            AsksTheDisk.Matches(ProductionSources.CodeOf(file)).Select(match => match.Value).Should().BeEmpty($"{file} reads settings and decides dates; a backup folder is a share that can hang");
        }
    }

    [Fact]
    public void TheDiskScanStillFindsAKnownCase()
    {
        AsksTheDisk.IsMatch(ProductionSources.Joined("class A { bool M(string p) => Directory.Exists(p); }")).Should().BeTrue();
        AsksTheDisk.IsMatch(ProductionSources.Joined("class A { object M(string p) => new DriveInfo(p); }")).Should().BeTrue();
        AsksTheDisk.IsMatch(ProductionSources.Joined("class A { string M(string p) => Path.GetFullPath(p); }")).Should().BeFalse("GetFullPath reads no disk");
    }

    [Fact]
    public void TheScannedFilesExist()
    {
        foreach (var file in SettingsFiles)
        {
            File.Exists(Path.Combine(ProductionSources.RepositoryRoot(), file)).Should().BeTrue(file);
        }
    }
}
