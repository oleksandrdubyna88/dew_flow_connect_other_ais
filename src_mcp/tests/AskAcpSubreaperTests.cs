using System.Runtime.InteropServices;
using System.Text.Json;
using CoaiMcp.Acp;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The shim's first statement and the kernel's refusals (DL9, S-K21; A3 §3, §4.5): the shim becomes a child subreaper before the profile is even looked up, a failure is exit 65 with the written
/// sentence and nothing started, and a Linux kernel with no pidfd refuses the launch before anything is held. In-process, with the reaper a seam — a test host must NEVER become a subreaper.
/// </summary>
public sealed class AskAcpSubreaperTests
{
    private readonly List<string> _stderr = [];
    private readonly StringWriter _stdout = new();

    private string Stderr => string.Join("\n", _stderr);

    private Task<int> RunAsync(FakeAcpAgent agent, Func<SubreaperResult> becomeReaper, IAcpProfile? profile = null) =>
        AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", "fake", "--model", "m-1", "--cwd", agent.Cwd, "--deadline-seconds", "30"],
            new StringReader("say hello"), _stderr.Add, _stdout, becomeReaper, [profile ?? agent.Profile()]);

    [Fact]
    public async Task AFailedPrctl_RefusesWithTheSentence_65_AndStartsNothing()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("x")]);

        var code = await RunAsync(agent, () => new SubreaperResult.Failed(1));

        code.Should().Be(65);
        Stderr.Should().Contain("errno 1").And.Contain("prctl(PR_SET_CHILD_SUBREAPER)").And.Contain("does not launch it");
        agent.Entries().Should().BeEmpty("nothing was started, and never a silent fallback");
        _stdout.ToString().Should().BeEmpty();
    }

    // ---------- StopSignals: SIGTERM and SIGINT reach the token (S-K16) ----------

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Kill(int pid, int signal);

    [Fact]
    public void ASigterm_CancelsTheToken_AndTheProcessLives()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "SIGTERM to this very process is a Linux test");
        using var stopping = new CancellationTokenSource();

        using (StopSignals.Into(stopping))
        {
            _ = Kill(Environment.ProcessId, 15);
            SpinWait.SpinUntil(() => stopping.IsCancellationRequested, TimeSpan.FromSeconds(10)).Should().BeTrue("the signal did not reach the token");
        }
    }
}
