using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1280: a person chooses the backup folder in the extension, which keeps it in this side's own settings and mirrors it to the settings file of the data folder. That file is all the
/// server gets. Every other test of the backup names the folder in the environment, so none saw that the file was never read. Here it is in the file only, and the program is the real one.
/// </summary>
public sealed class TheBackupReadsTheSettingsFileTests : IDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(1);

    private readonly TempDir _data = TempDir.For("bk-file-data-");

    private readonly TempDir _share = TempDir.For("bk-file-share-");

    private readonly TempDir _home = TempDir.For("bk-file-home-");

    public TheBackupReadsTheSettingsFileTests() => BackupKit.Seed(_data);

    private void APersonChoosesTheFolder() => File.WriteAllText(
        SettingsFile.PathFor(_data),
        JsonSerializer.Serialize(new Dictionary<string, string> { [BackupKeys.Directory] = _share.Path, [BackupKeys.Schedule] = "daily" }));

    public void Dispose()
    {
        _data.Dispose();
        _share.Dispose();
        _home.Dispose();
    }

    private JsonElement Run(params string[] args) => RunWith([], args);

    private JsonElement RunWith(Dictionary<string, string> environment, params string[] args)
    {
        var info = OneShotProcess.StartInfo(_data, args);
        WithoutBackupKeys(info);
        foreach (var (name, value) in environment)
        {
            info.Environment[name] = value;
        }

        var (code, stdout, stderr) = OneShotProcess.Run(info, Deadline);
        code.Should().Be(0, stdout + stderr);

        return JsonDocument.Parse(stdout).RootElement.Clone();
    }

    private void WithoutBackupKeys(ProcessStartInfo info)
    {
        foreach (var name in info.Environment.Keys.Where(key => key.StartsWith("COAI_BACKUP", StringComparison.Ordinal)).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["HOME"] = _home;
    }

    [Fact]
    public void A_folder_that_is_only_in_the_settings_file_gets_the_backup()
    {
        APersonChoosesTheFolder();
        Run("--backup-status").GetProperty("folder").GetString().Should().Be(_share.Path);

        Run("--backup", "--start-new-series", "--allow-same-volume");
        Run("--backup").GetProperty("result").GetString().Should().Be("done");

        Directory.EnumerateFiles(_share, "*", SearchOption.AllDirectories).Should().Contain(file => new FileInfo(file).Length > 0);
        Run("--backup-status").GetProperty("lastSuccess").ValueKind.Should().Be(JsonValueKind.Object);

        RunWith(new() { [BackupKeys.Directory] = _home.Path }, "--backup-status").GetProperty("folder").GetString().Should().Be(_home.Path, "what a client's own entry says still wins");
    }

    [Fact]
    public async Task A_serving_process_finds_a_folder_that_was_chosen_after_its_start_and_hands_it_to_the_run()
    {
        var launched = new List<Runners.Detach.DetachSpec>();
        var options = new BackupSchedulerOptions(
            name => name == "COAI_DATA_DIR" ? _data.Path : null, TimeProvider.System, BackupPace.Of(_ => null), Serilog.Core.Logger.None,
            (spec, _) =>
            {
                launched.Add(spec);

                return Task.FromResult(new Runners.Detach.DetachResult(true, "test", string.Empty, string.Empty));
            });

        (await BackupScheduler.CheckOnceAsync(options, TestContext.Current.CancellationToken)).Should().Be(BackupCheck.NothingToRun);
        APersonChoosesTheFolder();
        (await BackupScheduler.CheckOnceAsync(options, TestContext.Current.CancellationToken)).Should().Be(BackupCheck.Launched);

        launched.Should().ContainSingle().Which.Environment.Should().Contain(BackupKeys.Directory, _share.Path);
    }
}
