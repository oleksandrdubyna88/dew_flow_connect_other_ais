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

    [Fact]
    public void AFolderInsideTheDataFolder_IsRefused()
    {
        Refused(("COAI_BACKUP_DIR", Path.Combine(Data, "backups"))).Reason.Should().Be("folder-overlaps-data");
    }
}
