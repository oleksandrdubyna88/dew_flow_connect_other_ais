using CoaiMcp.Runners.Detach;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E2.S1 — a detached backup must find the settings the serving process had. A transient <c>systemd-run</c> unit starts from the user manager's environment and not the caller's, so the
/// folder, the schedule, the speed cap and the data folder are named in the unit's own <c>--setenv</c> (by name, the value copied from the launcher's environment); the other roads pass the caller's environment along.
/// </summary>
public sealed class ABackupLaunchCarriesItsSettingsTests
{
    private static DetachSpec Spec(IReadOnlyDictionary<string, string>? environment) =>
        new("/usr/bin/coai-mcp", ["--backup", "--if-due"], "/data", "coai-backup-test", 1024, environment);

    [Fact]
    public void ASystemdRunUnitIsGivenEachNameBeforeTheProgram_AndNothingWhenThereIsNone()
    {
        var withEnv = DetachedLauncher.SystemdRunArguments(Spec(new Dictionary<string, string> { ["COAI_BACKUP_DIR"] = "/mnt/v/b", ["COAI_BACKUP_SCHEDULE"] = "every12h" }), []).ToList();
        var without = DetachedLauncher.SystemdRunArguments(Spec(null), []).ToList();

        withEnv.Should().Contain(["--setenv=COAI_BACKUP_DIR", "--setenv=COAI_BACKUP_SCHEDULE"], "each by name: systemd-run copies the value from its own environment, which holds the spec's value");
        withEnv.Should().NotContain(argument => argument.Contains("/mnt/v/b", StringComparison.Ordinal) || argument.Contains("every12h", StringComparison.Ordinal), "no value in the command line");
        withEnv.IndexOf("--setenv=COAI_BACKUP_DIR").Should().BeLessThan(withEnv.IndexOf("--"), "an option after -- would be the program's argument");
        without.Should().NotContain(argument => argument.StartsWith("--setenv", StringComparison.Ordinal));
    }

    [Fact]
    public void ALaunchCarriesTheFiveKeysItWasGiven_AndOnlyThose()
    {
        using var data = TempDir.For("bk-launch-keys-data-");
        using var share = TempDir.For("bk-launch-keys-share-");
        var env = BackupKit.Env(data, share, (BackupKeys.Schedule, "every12h"), (BackupKeys.MaxKbps, "250"), ("COAI_DATA_SIDE", "wsl-ubuntu"), ("COAI_OTHER", "x"));
        var settings = ((BackupSettingsRead.Usable)BackupSettings.Read(env)).Settings;

        var spec = BackupLaunch.SpecOf(["--backup", "--if-due"], settings, env);

        spec.Environment.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["COAI_DATA_DIR"] = data.Path,
            [BackupKeys.Directory] = share.Path,
            [BackupKeys.Schedule] = "every12h",
            [BackupKeys.MaxKbps] = "250",
            ["COAI_DATA_SIDE"] = "wsl-ubuntu",
        });
    }

    [Fact]
    public async Task TheDetachedPressOfAPersonCarriesThemToo()
    {
        using var data = TempDir.For("bk-launch-data-");
        using var share = TempDir.For("bk-launch-share-");
        BackupKit.Seed(data);
        await BackupKit.StartSeries(BackupKit.Settings(data, share));
        var env = BackupKit.Env(data, share, (BackupKeys.Schedule, "every12h"));
        DetachSpec? seen = null;
        var seams = new BackupModeSeams(Detach: (spec, _) => { seen = spec; return Task.FromResult(new DetachResult(false, string.Empty, string.Empty, "stop here")); });

        await BackupMode.RunAsync(["--detach"], env, new StringWriter(), _ => { }, TimeProvider.System, CancellationToken.None, seams);

        seen.Should().NotBeNull();
        seen!.Environment.Should().Contain(new KeyValuePair<string, string>(BackupKeys.Schedule, "every12h"));
    }
}
