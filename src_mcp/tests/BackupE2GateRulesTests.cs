using System.Runtime.Versioning;
using System.Text.Json;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Code-gate findings 5, 6, 9, 10 and 1 of E2 (<c>research/PLAN_data_folder_backup.md</c>): the settings of a detached run reach it on EVERY launch road with one override rule; the carry
/// test asks the share about entries that can be carried, a folder at a time; a wait that ended is "outcome unknown" and names <c>--backup-status</c>; the lister takes the role jobs'
/// own decision of a terminal state; and no backup file is a <c>partial</c> class.
/// </summary>
[Collection("console-out")]
public sealed class BackupE2GateRulesTests
{
    private static string H(char c) => new(c, 64);

    // ---------- 5: DetachSpec.Environment on every road ----------

    private sealed class Recording(params int[] exits) : IProcessLauncher
    {
        public List<ProcessRequest> Requests { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);

            return Task.FromResult(new ProcessResult(exits[Math.Min(Requests.Count - 1, exits.Length - 1)], string.Empty, string.Empty, false));
        }
    }

    private static DetachSpec Spec(string program, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string>? environment) =>
        new(program, arguments, AppContext.BaseDirectory, "coai-backup-bk-e2gate", 64, environment);

    private static readonly Dictionary<string, string> Settings = new() { ["COAI_BACKUP_DIR"] = "/mnt/v/b", ["COAI_BACKUP_SCHEDULE"] = "every12h" };

    [Fact]
    public async Task EveryRoadOfTheLauncherIsGivenTheEnvironment_WithTheSpecsValueOverTheCallers()
    {
        if (OperatingSystem.IsWindows())
        {
            await TheWindowsRoadIsGivenTheSpecWhole();

            return;
        }

        // The roads the host has: Linux tries systemd-run, setsid and the nohup shell; macOS has no systemd and tries the last two. The last one answers, so each earlier one was tried.
        var systemd = OperatingSystem.IsLinux();
        var launcher = systemd ? new Recording(1, 1, 0) : new Recording(1, 0);
        var result = await new DetachedLauncher(launcher).StartAsync(Spec("/bin/true", [], Settings));

        result.Started.Should().BeTrue();
        launcher.Requests.Should().HaveCount(systemd ? 3 : 2, "every road this host has was tried");
        if (systemd)
        {
            launcher.Requests[0].Arguments.Should().Contain(["--setenv=COAI_BACKUP_DIR", "--setenv=COAI_BACKUP_SCHEDULE"], "the systemd-run road names them on the unit, by name only");
            launcher.Requests[0].Environment.Should().Contain(new KeyValuePair<string, string?>("COAI_BACKUP_DIR", "/mnt/v/b"), "and the value is in the environment of systemd-run, which copies it");
        }

        var shells = launcher.Requests.Skip(systemd ? 1 : 0).ToList();
        shells[0].Environment.Should().Contain(new KeyValuePair<string, string?>("COAI_BACKUP_DIR", "/mnt/v/b"), "the setsid road gives the shell the names, and the program inherits them");
        shells[1].Environment.Should().Contain(new KeyValuePair<string, string?>("COAI_BACKUP_SCHEDULE", "every12h"), "so does the nohup road");
    }

    /// <summary>Windows has no shell road: the launcher hands the whole spec, environment included, to the one road it has, and starts no process of its own through the launcher seam.</summary>
    private static async Task TheWindowsRoadIsGivenTheSpecWhole()
    {
        var launcher = new Recording(1);
        DetachSpec? reached = null;
        var windows = new DetachedLauncher(launcher, spec =>
        {
            reached = spec;

            return new DetachResult(true, "windows", string.Empty, string.Empty);
        });

        var result = await windows.StartAsync(Spec("coai-mcp.exe", [], Settings));

        result.Started.Should().BeTrue();
        launcher.Requests.Should().BeEmpty("no POSIX road is tried on Windows");
        reached!.Environment.Should().BeEquivalentTo(Settings, "the spec's environment is the Windows road's own block, built where the process is created");
    }

    [Fact]
    public void TheWindowsEnvironmentBlockIsTheCallersWithTheSpecsValuesOverIt_SortedAndDoubleTerminated()
    {
        var caller = new Dictionary<string, string> { ["Path"] = "C:\\bin", ["COAI_BACKUP_DIR"] = "old", ["Zeta"] = "z" };
        var spec = Spec("coai-mcp.exe", [], new Dictionary<string, string> { ["COAI_BACKUP_DIR"] = "V:\\b", ["COAI_BACKUP_MAX_KBPS"] = "5" });

        var block = WindowsDetach.EnvironmentBlock(spec, caller);

        block.Should().Be("COAI_BACKUP_DIR=V:\\b\0COAI_BACKUP_MAX_KBPS=5\0Path=C:\\bin\0Zeta=z\0\0");
    }

    // ---------- 9: the carry test does not stat the share for every old entry ----------

    private static BackupManifestEntry Entry(string path, char hash, string @in, long size = 10) => new(path, size, H(hash), @in, null, null, null, false);

    private static BackupLocalFile Local(string path, char hash, long size = 10) => new(path, H(hash), size, false, "/x/" + path, null);

    private static BackupManifest Manifest(params BackupManifestEntry[] files) => new(BackupManifest.CurrentFormat, BackupKit.Id(1), DateTimeOffset.UnixEpoch, files, [], []);
}
