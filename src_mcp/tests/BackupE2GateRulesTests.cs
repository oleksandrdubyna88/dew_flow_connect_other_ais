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
    public async Task ASpecWithNoEnvironmentAddsNothingToAnyRoad()
    {
        var launcher = new Recording(1, 1, 0);
        DetachSpec? reached = null;

        await new DetachedLauncher(launcher, spec =>
        {
            reached = spec;

            return new DetachResult(true, "windows", string.Empty, string.Empty);
        }).StartAsync(Spec("/bin/true", [], null));

        if (OperatingSystem.IsWindows())
        {
            launcher.Requests.Should().BeEmpty("no POSIX road is tried on Windows");
            reached!.Environment.Should().BeNull("the Windows road is given no names the spec did not name");

            return;
        }

        launcher.Requests.Should().NotBeEmpty().And.OnlyContain(request => request.Environment.Count == 0 && !request.Arguments.Any(argument => argument.StartsWith("--setenv=", StringComparison.Ordinal) && argument.IndexOf('=', "--setenv=".Length) >= 0), "no value of the spec's, and no value of anyone's, is on a command line");
    }

    [Fact]
    public async Task OnTheSetsidRoadTheProgramReallyFindsTheValue_OverTheOneItsCallerHad()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "setsid is a POSIX program");
        Assert.SkipUnless(SetsidTool.Exists, "this host has no setsid program");
        var name = "BK_E2_" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        using var folder = TempDir.For("bk-e2env-");
        var output = folder.At("seen.txt");
        Environment.SetEnvironmentVariable(name, "from-the-caller");
        try
        {
            var spec = Spec("/bin/sh", ["-c", $"printf %s \"${name}\" > '{output}'"], new Dictionary<string, string> { [name] = "from-the-spec" });

            var result = await new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, LauncherChoice.Setsid);

            result.Started.Should().BeTrue(result.Detail);
            await BackupKit.Eventually(() => File.Exists(output) && new FileInfo(output).Length > 0, "the detached program to write what it saw", seconds: 20);
            File.ReadAllText(output).Should().Be("from-the-spec");
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    /// <summary>The real launcher, except that the <c>setsid</c> road is refused — as on a host that has no <c>setsid</c> — so the launcher falls to the <c>nohup</c> road.</summary>
    private sealed class NoSetsid : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            request.Arguments.Any(argument => argument.Contains("setsid", StringComparison.Ordinal))
                ? Task.FromResult(new ProcessResult(127, string.Empty, "setsid: not found", false))
                : new ProcessLauncher().RunAsync(request, ct);
    }

    [Fact]
    public async Task OnTheNohupRoadTheProgramReallyFindsTheValue()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "nohup is a POSIX program");
        var name = "BK_E2_" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        using var folder = TempDir.For("bk-e2nohup-");
        var output = folder.At("seen.txt");
        var spec = Spec("/bin/sh", ["-c", $"printf %s \"${name}\" > '{output}'"], new Dictionary<string, string> { [name] = "from-the-nohup-road" });

        var result = await new DetachedLauncher(new NoSetsid()).StartAsync(spec, LauncherChoice.Setsid);

        result.Started.Should().BeTrue(result.Detail);
        result.Launcher.Should().Be("sh-nohup");
        await BackupKit.Eventually(() => File.Exists(output) && new FileInfo(output).Length > 0, "the detached program to write what it saw", seconds: 20);
        File.ReadAllText(output).Should().Be("from-the-nohup-road");
    }

    [Fact]
    public async Task OnTheSystemdRoadTheProgramReallyFindsTheValue()
    {
        Assert.SkipWhen(!OperatingSystem.IsLinux(), "systemd is a Linux service manager");
        Assert.SkipUnless(SystemdUser.Works(out var why), why);
        var name = "BK_E2_" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        using var folder = TempDir.For("bk-e2unit-");
        var output = folder.At("seen.txt");
        var spec = Spec("/bin/sh", ["-c", $"printf %s \"${name}\" > '{output}'"], new Dictionary<string, string> { [name] = "from-the-unit" });

        var result = await new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, LauncherChoice.SystemdRun);

        result.Started.Should().BeTrue(result.Detail);
        await BackupKit.Eventually(() => File.Exists(output) && new FileInfo(output).Length > 0, "the unit to write what it saw", seconds: 20);
        File.ReadAllText(output).Should().Be("from-the-unit");
    }

    [Fact]
    public void TheWindowsEnvironmentBlockIsTheCallersWithTheSpecsValuesOverIt_SortedAndDoubleTerminated()
    {
        var caller = new Dictionary<string, string> { ["Path"] = "C:\\bin", ["COAI_BACKUP_DIR"] = "old", ["Zeta"] = "z" };
        var spec = Spec("coai-mcp.exe", [], new Dictionary<string, string> { ["COAI_BACKUP_DIR"] = "V:\\b", ["COAI_BACKUP_MAX_KBPS"] = "5" });

        var block = WindowsDetach.EnvironmentBlock(spec, caller);

        block.Should().Be("COAI_BACKUP_DIR=V:\\b\0COAI_BACKUP_MAX_KBPS=5\0Path=C:\\bin\0Zeta=z\0\0");
    }

    [Fact]
    public void TheWindowsEnvironmentBlockOfASpecWithNoEnvironmentIsNone_SoTheCallersOwnIsInherited()
    {
        WindowsDetach.EnvironmentBlock(Spec("coai-mcp.exe", [], null), new Dictionary<string, string> { ["A"] = "b" }).Should().BeNull();
    }

    // ---------- 9: the carry test does not stat the share for every old entry ----------

    private static BackupManifestEntry Entry(string path, char hash, string @in, long size = 10) => new(path, size, H(hash), @in, null, null, null, false);

    private static BackupLocalFile Local(string path, char hash, long size = 10) => new(path, H(hash), size, false, "/x/" + path, null);

    private static BackupManifest Manifest(params BackupManifestEntry[] files) => new(BackupManifest.CurrentFormat, BackupKit.Id(1), DateTimeOffset.UnixEpoch, files, [], []);

    [Fact]
    public void TheShareIsAskedOnceAndOnlyAboutEntriesThatCouldBeCarried()
    {
        var old = BackupKit.Id(1);
        var calls = new List<IReadOnlyList<string>>();
        var manifest = Manifest(Entry("sessions/same.json", 'a', old), Entry("sessions/changed.json", 'b', old), Entry("sessions/gone.json", 'c', old));

        var diff = BackupDiffer.Of(
            manifest,
            [Local("sessions/same.json", 'a'), Local("sessions/changed.json", 'z'), Local("sessions/new.json", 'd')],
            entries =>
            {
                calls.Add([.. entries.Select(entry => entry.Path)]);

                return new HashSet<string>(entries.Select(entry => entry.Path), StringComparer.Ordinal);
            });

        calls.Should().ContainSingle("one batch, not one question for every file");
        calls[0].Should().Equal("sessions/same.json");
        diff.Carried.Select(entry => entry.Path).Should().Equal("sessions/same.json");
        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/changed.json", "sessions/new.json");
        diff.Fallbacks.Should().ContainKey("sessions/changed.json", "a changed file keeps its earlier entry to fall back to, checked only if it is needed");
    }

    [Fact]
    public void AnEntryTheBatchDoesNotNameAsPresentIsCopiedAgain()
    {
        var old = BackupKit.Id(1);

        var diff = BackupDiffer.Of(Manifest(Entry("sessions/a.json", 'a', old)), [Local("sessions/a.json", 'a')], _ => new HashSet<string>());

        diff.ToCopy.Select(file => file.Path).Should().Equal("sessions/a.json");
        diff.Carried.Should().BeEmpty();
    }

    [Fact]
    public async Task PresentInHomeKnowsWhichBytesAreThere_ByFolder_AndTakesNoLinkForAFile()
    {
        using var data = TempDir.For("bk-present-data-");
        using var share = TempDir.For("bk-present-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        (await BackupKit.Work(settings, BackupKit.Id(3))).Ok.Should().BeTrue();
        var layout = new BackupLayout(data);
        var manifest = BackupRestorePoints.Read(settings.Home, BackupKit.Id(3)).Point!.Manifest;
        var entries = manifest.Files.ToList();

        BackupPrevious.PresentInHome(layout, settings.Home, entries).Should().BeEquivalentTo(entries.Select(entry => entry.Path), "every file was just written");

        File.Delete(Path.Combine(settings.Home, BackupKit.Id(3), "data", "sessions", "a.json"));
        File.WriteAllText(Path.Combine(settings.Home, BackupKit.Id(3), "data", "sessions", "b.json"), "a different length");
        var present = BackupPrevious.PresentInHome(layout, settings.Home, entries);

        present.Should().NotContain("sessions/a.json", "its bytes are gone");
        present.Should().NotContain("sessions/b.json", "its size is not the manifest's");
        present.Should().Contain("usage.jsonl");
    }

    [Fact]
    public void PresentInHomeForAFolderThatIsNotThereIsNothing()
    {
        using var data = TempDir.For("bk-present2-data-");
        using var share = TempDir.For("bk-present2-share-");
        var settings = BackupKit.Settings(data, share);
        Directory.CreateDirectory(settings.Home);

        BackupPrevious.PresentInHome(new BackupLayout(data), settings.Home, [Entry("sessions/a.json", 'a', BackupKit.Id(9))]).Should().BeEmpty();
    }

    // ---------- 10: a wait that ended without an answer is not "nothing is running" ----------

    [Fact]
    public async Task AWaitThatEndedWithoutAnAnswerSaysTheOutcomeIsUnknownAndNamesTheStatus()
    {
        using var data = TempDir.For("bk-unknown-data-");
        using var share = TempDir.For("bk-unknown-share-");
        BackupKit.Seed(data);
        var settings = BackupKit.Settings(data, share);
        await BackupKit.StartSeries(settings);
        var output = new StringWriter();
        var seams = new BackupModeSeams(Detach: (_, _) => Task.FromResult(new DetachResult(true, "test", string.Empty, string.Empty)), DetachWait: TimeSpan.FromMilliseconds(300));

        var exit = await BackupMode.RunAsync(["--detach"], BackupKit.Env(data, share), output, _ => { }, TimeProvider.System, CancellationToken.None, seams);

        exit.Should().Be(74);
        var answer = JsonDocument.Parse(output.ToString()).RootElement;
        answer.GetProperty("reason").GetString().Should().Be("outcome-unknown");
        var sentence = answer.GetProperty("sentence").GetString()!;
        sentence.Should().Contain("--backup-status").And.NotContain("nothing is running");
    }

    // ---------- 6 and 1: the lister's own decisions are the shared ones ----------

    [Fact]
    public void TheListerJudgesAJobByTheRoleJobsOwnTerminalStates_AndHoldsNoListOfItsOwn()
    {
        var code = ProductionSources.CodeOf("src_mcp/src/Server/Backup/BackupFileLister.cs") + ProductionSources.CodeOf("src_mcp/src/Server/Backup/BackupJobRule.cs");

        code.Should().Contain("RoleJobStates.IsTerminal");
        code.Should().NotContain("\"succeeded\"").And.NotContain("\"cancelled\"");
    }

    [Fact]
    public void NoFileOfTheBackupIsAPartialClass_AndNoneBuildsARegexOfItsOwn()
    {
        foreach (var file in ProductionSources.Files().Where(path => path.StartsWith("src_mcp/src/Server/Backup/", StringComparison.Ordinal)))
        {
            var code = ProductionSources.CodeOf(file);
            code.Should().NotContain("partial class", $"{file}: a split is made by extracting a named unit, never with partial");
            code.Should().NotContain("GeneratedRegex", $"{file}: the job id shape is the role jobs' own (RoleJobIds)");
        }
    }
}
