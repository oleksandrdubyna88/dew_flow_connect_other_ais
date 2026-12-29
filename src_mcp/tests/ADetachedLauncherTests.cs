using System.Diagnostics;
using System.Globalization;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The detached launcher and the runner it starts, in REAL processes (epoch 3 E1 s1, scenarios A1 and A14 of <c>v2/epoch-3/e1-role-jobs-ba/SPEC.md</c>; the measurements behind them are
/// <c>v2/spikes/RESULTS_detach.md</c>). The runner here is the built <c>coai-mcp</c> itself, running the <c>probe</c> role — a double in its place would be a second product.
/// </summary>
/// <remarks>
/// The systemd cases are SKIPPED, with the reason, on a machine without a user manager. The <c>setsid</c> road is forced where the unit is not wanted, which is also how a machine with no user manager is simulated.
/// In the serial <c>fakecli-env</c> collection: FakeCli reads its argv verbs only while <c>FAKECLI_MODE</c> is unset.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ADetachedLauncherTests
{
    private static string Runner => ServerBinary.Path;

    private static DetachSpec SpecFor(RoleJobWorld world, string jobId, int megabytes = 512) =>
        new(Runner, RoleRunMode.ArgumentsFor(jobId, world.DataDir), world.Store.FolderOf(jobId)!.Location, RoleJobIds.UnitOf(jobId), megabytes);

    private static RoleJobRecord Prepared(RoleJobWorld world, string brief, int timeoutMinutes = 5)
    {
        var job = world.NewJob(brief, timeoutMinutes);
        world.Store.FolderOf(job.JobId)!.WriteEnvironment(RoleRunEnvironment.Capture(Environment.GetEnvironmentVariables()));

        return job;
    }

    private static void WaitForState(RoleJobWorld world, string jobId, Func<RoleJobRecord, bool> reached, string what, int seconds = 40) =>
        RoleJobWorld.WaitFor(() => world.Store.Read(jobId) is { } job && reached(job), what, seconds);

    // ---- A1: the starter is killed — the job ends succeeded, and a new server reads it ----

    [Theory]
    [InlineData("systemd-run")]
    [InlineData("setsid")]
    public void A1_TheStarterIsKilled_TheRunnerGoesOn_TheJobEndsSucceeded_AndANewStoreReadsIt(string road)
    {
        if (road == "systemd-run")
        {
            Assert.SkipUnless(SystemdUser.Works(out var why), why);
        }
        else
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "setsid is a POSIX program");
            Assert.SkipUnless(SetsidTool.Exists, "this host has no setsid program (macOS): the launcher falls to nohup, which survives the parent's exit only and was not measured");
        }

        using var world = new RoleJobWorld();
        var job = Prepared(world, "sleep 4");
        var spec = SpecFor(world, job.JobId);
        var (program, arguments) = road == "systemd-run"
            ? ("systemd-run", DetachedLauncher.SystemdRunArguments(spec))
            : ("/bin/sh", DetachedLauncher.SetsidShellArguments(spec));

        // The starter: its own session and process group, running the launcher's REAL command line and then staying alive — the way a server stays up after a start_role.
        var starter = Process.Start(new ProcessStartInfo("setsid", ["bash", "-c", "\"$0\" \"$@\"; sleep 300", program, .. arguments]) { UseShellExecute = false })!;
        try
        {
            WaitForState(world, job.JobId, current => current.State == RoleJobStates.Running, "the runner to take the job and run it");
            var runner = world.Store.Read(job.JobId)!.Runner!;

            RoleJobWorld.Signal("KILL", starter, group: true);
            starter.WaitForExit(10_000);
            starter.HasExited.Should().BeTrue("the starter and its whole process group are dead");
            RoleJobWorld.IsAlive(runner).Should().BeTrue("the runner is not a child of the starter: it was detached");

            WaitForState(world, job.JobId, current => current.Terminal, "the job to end although its starter is dead");
        }
        finally
        {
            if (!starter.HasExited)
            {
                starter.Kill(entireProcessTree: true);
            }

            starter.Dispose();
        }

        var after = new RoleJobStore(world.DataDir, TimeProvider.System, Serilog.Core.Logger.None).Read(job.JobId)!;
        after.State.Should().Be(RoleJobStates.Succeeded, "a fresh store — a new server — reads what the detached runner wrote");
        after.Generation.Should().Be(1);
        after.Runner.Should().NotBeNull();
        after.StartedUtc.Should().NotBeNull();
        after.EndedUtc.Should().NotBeNull();
        world.Store.FolderOf(job.JobId)!.ReadResult().Should().Contain("\"probe\":\"ok\"");
        File.Exists(world.Store.FolderOf(job.JobId)!.EnvFile).Should().BeFalse("the environment file is read once and deleted");
    }

    // ---- the order of the roads: by trying, never by probing ----

    [Fact]
    public async Task AUserManagerThatAnswersNonZero_SendsTheStartToSetsid_AndTheResultSaysSo()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the POSIX roads: Windows has one road, CreateProcess, and never asks the process launcher");
        var asked = new List<string>();
        var launcher = new DetachedLauncher(new ScriptedProcesses(asked, request => request.Executable == "systemd-run" ? 1 : 0, stderrOf: _ => "Failed to connect to user scope bus"));

        var result = await launcher.StartAsync(new DetachSpec("/bin/coai-mcp", ["--role-run", "r20261123090000-00000000"], "/work", "coai-role-x", 4096), LauncherChoice.Auto, TestContext.Current.CancellationToken);

        asked.Should().Equal(OperatingSystem.IsLinux() ? ["systemd-run", "/bin/sh"] : ["/bin/sh"]);
        result.Started.Should().BeTrue();
        result.Launcher.Should().Be("setsid", "the road recorded is the one that worked");
    }

    [Fact]
    public void TheSystemdCommand_CarriesBothMemoryProperties_TheUnitAndTheFolder_AndNoValueOfTheEnvironment()
    {
        var spec = new DetachSpec("/opt/coai-mcp", ["--role-run", "r20261123090000-00000000", "--data-dir", "/data"], "/data/roles/jobs/r20261123090000-00000000", "coai-role-r20261123090000-00000000", 2048);

        var arguments = DetachedLauncher.SystemdRunArguments(spec, []);

        arguments.Should().ContainInOrder("--user", "--collect");
        arguments.Should().Contain("MemoryMax=2048M", "the ceiling");
        arguments.Should().Contain("MemorySwapMax=0", "without it the swap absorbs the excess and nothing is killed (RESULTS_spikes_2026-11-23 spike 2)");
        arguments.Should().Contain("OOMPolicy=continue", "or an oom-killed child stops the unit with its runner, and the job is lost instead of failing over");
        arguments.Should().ContainInOrder("--unit", "coai-role-r20261123090000-00000000");
        arguments.Should().ContainInOrder("--working-directory", "/data/roles/jobs/r20261123090000-00000000");
        arguments.Should().ContainInOrder("--", "/opt/coai-mcp", "--role-run");
        arguments.Should().NotContain(argument => argument.StartsWith("--setenv", StringComparison.Ordinal) || argument.Contains("KEY", StringComparison.Ordinal), "no key in argv or unit properties");
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("two words", "\"two words\"")]
    [InlineData("", "\"\"")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData("C:\\dir with space\\", "\"C:\\dir with space\\\\\"")]
    [InlineData("C:\\plain\\dir", "C:\\plain\\dir")]
    public void TheWindowsCommandLine_QuotesAnArgumentByTheRulesOfCommandLineToArgvW(string argument, string quoted)
    {
        WindowsDetach.Quoted(argument).Should().Be(quoted);
        WindowsDetach.CommandLine(new DetachSpec("C:\\coai mcp\\coai-mcp.exe", ["--role-run", argument], "C:\\", "u", 1)).Should().Be($"\"C:\\coai mcp\\coai-mcp.exe\" --role-run {quoted}");
    }

    /// <summary>A process launcher that answers from a script and records which program each request started — the seam the road order is tested through.</summary>
    private sealed class ScriptedProcesses(List<string> asked, Func<ProcessRequest, int> exitOf, Func<ProcessRequest, string> stderrOf) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            asked.Add(request.Executable);
            var exit = exitOf(request);

            return Task.FromResult(exit < 0
                ? new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true)
                : new ProcessResult(exit, string.Empty, stderrOf(request), TimedOut: false));
        }
    }
}
