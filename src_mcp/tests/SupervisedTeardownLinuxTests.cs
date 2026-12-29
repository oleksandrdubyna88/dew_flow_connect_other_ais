using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Linux teardown, in REAL processes (DL9 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; S-K6, S-K15, S-K16, S-K22, L-N2, L-N3; A3 §4, §10). A test host must never become a child subreaper — it would
/// collect every other test's orphans — so the subreaper is a child of the test: <c>FakeCli supervise-tree</c> drives the product's <see cref="SupervisedTeardown"/> directly, <c>FakeCli shim-acp</c> runs the
/// ACP client the way <c>--ask-acp</c> runs it (subreaper, <c>SIGTERM</c>/<c>SIGINT</c> into a token, the Kimi supervisor and its marker) against the scripted agent. Linux CI only; elsewhere they skip.
/// </summary>
/// <remarks>
/// What they do NOT prove: the real <c>kimi</c>'s sub-agents, its background shell and its MCP servers (<c>research/RESULTS_kimi_confinement.md</c> §29.8) — a fake agent starts the processes a test names, and
/// a real Kimi starts others.
/// </remarks>
public sealed class SupervisedTeardownLinuxTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly TempDir _dir = TempDir.For("teardown-");
    private readonly List<Process> _started = [];
    private readonly List<PinnedMember> _members = [];

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Kill(int pid, int signal);

    /// <summary>Writes down WHO a process is — its pid with the start time and exact start ticks it has right now — so the end of the test can end it by identity (a pidfd, checked on the pin), never by a bare number. A process that is already gone is nobody to end.</summary>
    private void Remember(int pid)
    {
        if (ProcessTracking.StartedAt(pid) is { } started)
        {
            _members.Add(PinnedMember.Of(new ProcessIdentity(pid, started), ProcReads.Real));
        }
    }

    public void Dispose()
    {
        // Every process this test made, ended BY IDENTITY (the product TreeSignals: pin, check the start, signal through the pidfd) — never by a bare number or an image name — so a red run
        // leaks nothing into the suite and a pid that somebody else has reused is left alone.
        if (OperatingSystem.IsLinux() && _members.Count > 0)
        {
            _ = TreeSignals.Kill([.. _members.DistinctBy(member => member.Identity.Pid)], PidfdLayer.Calls);
        }

        _started.ForEach(process => process.Dispose());
        _dir.Dispose();
    }

    private static void OnLinux() => Assert.SkipUnless(OperatingSystem.IsLinux(), "the Linux teardown (subreaper, pidfd, /proc) runs on the Linux CI job");

    private Process StartFakeCli(params string[] arguments)
    {
        var info = new ProcessStartInfo(FakeAcpAgent.FakeCliExe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        var process = Process.Start(info)!;
        _started.Add(process);
        Remember(process.Id);

        return process;
    }

    private static async Task<(int Exit, string Out, string Err)> FinishedAsync(Process process)
    {
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var limit = new CancellationTokenSource(Patience);
        await process.WaitForExitAsync(limit.Token);

        return (process.ExitCode, await output, await error);
    }

    private static bool IsGone(int pid) => ProcStat.ReadFor(pid, ProcReads.Real) is ProcStatRead.Gone;

    private static async Task<bool> GoneSoonAsync(int pid)
    {
        var until = DateTime.UtcNow + Patience;
        while (!IsGone(pid) && DateTime.UtcNow < until)
        {
            await Task.Delay(50);
        }

        return IsGone(pid);
    }

    private int PidIn(string file)
    {
        var until = DateTime.UtcNow + Patience;
        while (!(File.Exists(file) && int.TryParse(File.ReadAllText(file), out _)) && DateTime.UtcNow < until)
        {
            Thread.Sleep(25);
        }

        var pid = int.Parse(File.ReadAllText(file));
        Remember(pid);

        return pid;
    }

    // ---------- supervise-tree: the product's SupervisedTeardown, under a real subreaper ----------

    private async Task<JsonElement> SupervisedAsync(string mode)
    {
        var (exit, output, error) = await FinishedAsync(StartFakeCli("supervise-tree", mode, _dir));
        exit.Should().Be(0, error);

        return JsonDocument.Parse(output.Trim()).RootElement.Clone();
    }

    private static string StateOf(JsonElement report, string file) => report.GetProperty("states").GetProperty(file).GetString()!;

    [Fact]
    public async Task AnAgentThatExitsFirst_LeavesNoSameGroupAndNoSetsidChild()
    {
        OnLinux();

        var report = await SupervisedAsync("orphans");

        var c1 = PidIn(_dir.At("c1.pid"));
        var c2 = PidIn(_dir.At("c2.pid"));
        report.GetProperty("survivors").GetArrayLength().Should().Be(0);
        StateOf(report, "c1.pid").Should().Be("gone", $"the same-group grandchild of an agent that crashed first is still alive (pid {c1})");
        StateOf(report, "c2.pid").Should().Be("gone", $"the setsid grandchild of an agent that crashed first is still alive (pid {c2})");
        (await GoneSoonAsync(c1)).Should().BeTrue();
        (await GoneSoonAsync(c2)).Should().BeTrue();
    }

    // ---------- shim-acp: the ACP client as --ask-acp runs it ----------

    private string MarkerPath => _dir.At("locks", "0123456789abcdef.survivors.json");

    private Process StartShim(FakeAcpAgent agent, int deadlineSeconds) => StartFakeCli("shim-acp", agent.Script, MarkerPath, agent.Cwd, deadlineSeconds.ToString());

    private static async Task WaitAsync(Func<bool> done, string what)
    {
        var until = DateTime.UtcNow + Patience;
        while (!done() && DateTime.UtcNow < until)
        {
            await Task.Delay(25);
        }

        done().Should().BeTrue(what);
    }

    // ---------- L-N3: the real-process arms of the survivor gate (the seam arm is KimiSurvivorGateTests') ----------

    [Fact]
    public async Task AStandingMarkerNamingALivingCoaiChild_IsEndedByIdentity_ThenCleared()
    {
        OnLinux();
        var sleeper = StartFakeCli("sleep", "600000");
        var identity = new ProcessIdentity(sleeper.Id, ProcessTracking.StartedAt(sleeper.Id)!.Value);
        KimiSurvivorMarker.Write(
            MarkerPath, new KimiSurvivorMarkerDto(new ReaderMarkerDto(ReaderPhases.Running, 1, DateTime.UtcNow, DateTimeOffset.UtcNow, [identity]), "/owned/kimi-root", "/people/sign-in"));

        var verdict = await KimiSurvivorGate.ReconcileAsync(MarkerPath, () => new KimiPresence.NoKimi(), ReconcileSeams.Real);

        verdict.Should().BeOfType<SurvivorVerdict.Cleared>($"a launch proceeded on a sign-in whose previous tree still has a survivor (pid {sleeper.Id})");
        await sleeper.WaitForExitAsync(TestContext.Current.CancellationToken);
        sleeper.ExitCode.Should().Be(137, "ended by SIGKILL through its pidfd");
        File.Exists(MarkerPath).Should().BeFalse();
    }
}

/// <summary>Which listed descendants the drain takes the status of — pure, so it runs everywhere (the real drain is <see cref="SupervisedTeardownLinuxTests"/>').</summary>
public sealed class ReapSelectionTests
{
    private static readonly DateTime Started = new(2026, 10, 16, 8, 0, 0, DateTimeKind.Utc);

    private static ProcessIdentity Member(int pid) => new(pid, Started);

    [Fact]
    public void OnlyAnExitedEntry_ThatThisProcessDidNotStart_IsReaped()
    {
        IReadOnlyList<ProcessIdentity> listed = [Member(10), Member(11), Member(12), Member(13)];

        var targets = ReapSelection.Of(listed, new HashSet<int> { 11 }, pid => pid is 11 or 12);

        targets.Should().Equal([12], "11 is a child .NET started and reaps itself, 10 and 13 are not zombies");
    }
}
