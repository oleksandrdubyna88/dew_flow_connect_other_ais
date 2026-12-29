using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Kimi;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The person's OWN Kimi beside a coai launch (decision 74 of <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>, the epic 4 code gate): coai's sign-in locks
/// serialise coai's launches only, so a <c>kimi</c> the person runs near the token's expiry could refresh the rotating token at the same time as coai's
/// agent. Before the hold is taken and the agent started the shim looks — through a fake process list here — and waits within the deadline.
/// </summary>
public sealed class ForeignKimiTests
{
    private const int Shim = 100;
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    private static ProcessEntry P(int pid, int parent, string name) => new(pid, parent, name);

    /// <summary>A process list that answers the scripted listings in order, the last one for ever.</summary>
    private sealed class ScriptedList(params ProcessListing[] listings) : IProcessList
    {
        public int Asked { get; private set; }

        public ScriptedList(params IReadOnlyList<ProcessEntry>[] listed)
            : this([.. listed.Select(processes => (ProcessListing)new ProcessListing.Listed(processes))])
        {
        }

        public ProcessListing Snapshot() => listings[Math.Min(Asked++, listings.Length - 1)];
    }

    private static KimiPlaces Places() => KimiPlaces.ForShim(Path.Combine(TempDir.Root, "foreign-kimi-not-made"), TempDir.Root);

    private static ForeignKimiWatch Watch(IProcessList list) => Watch(list, []);

    private static ForeignKimiWatch Watch(IProcessList list, List<TimeSpan> slept) => new(list, Shim, Poll, slept.Add);

    [Fact]
    public void TheKimiProfileAsksItsWatch_NotTheHost()
    {
        var profile = new KimiAcpProfile(Watch(new ScriptedList([P(4242, 2, "kimi.exe")])));
        var ask = new AcpAsk("kimi.exe", TempDir.Root, "kimi-code/k3-256k", "x", TimeSpan.FromSeconds(2), Path.Combine(TempDir.Root, "foreign-kimi-not-made"), TempDir.Root);

        profile.Hold(ask, TimeSpan.FromSeconds(2)).Should().BeOfType<AcpHolding.Busy>();
    }

    // ---------- Linux: the listing over /proc (DL10; S-K7, S-K13, S-K13b) ----------

    private const string KimiExe = "/home/me/.kimi-code/bin/kimi";

    private static ForeignKimiWatch OnLinux(FakeProcReads proc, List<TimeSpan> slept) => new(new LinuxProcessListing(proc, Shim), Shim, Poll, slept.Add);

    /// <summary>The shim, its ancestors, and one stranger's <c>kimi acp</c> (comm <c>MainThread</c>, as measured) under a shell under node.</summary>
    private static FakeProcReads ATerminalsKimi() => new FakeProcReads()
        .Running(1, 0, "/sbin/init", "init")
        .Running(Shim, 1, "/usr/local/bin/coai-mcp", "coai-mcp")
        .Running(301, 1, "/usr/bin/node", "MainThread")
        .Running(300, 301, "/usr/bin/bash", "bash")
        .Running(4242, 300, KimiExe);

    [Fact]
    public void ALinuxKimiWithNoCoaiMcpInItsChain_MakesTheWaitWait_ThenBusy()
    {
        var slept = new List<TimeSpan>();

        var answer = OnLinux(ATerminalsKimi(), slept).Wait(TimeSpan.FromSeconds(3));

        answer.Should().BeOfType<ForeignKimiAnswer.Running>("the Linux listing found no process — the foreign-Kimi wait never waits").Which.Still.Select(p => p.Pid).Should().Equal(4242);
        slept.Should().HaveCount(3, "a kimi that never ends is waited for the whole deadline");
    }

    [Fact]
    public void TheShimsOwnKimi_OnLinux_IsNotForeign()
    {
        var proc = new FakeProcReads().Running(1, 0, "/sbin/init", "init").Running(Shim, 1, "/usr/local/bin/coai-mcp", "coai-mcp").Running(200, Shim, KimiExe).Running(201, 200, KimiExe);

        OnLinux(proc, []).Wait(TimeSpan.FromSeconds(3)).Should().BeOfType<ForeignKimiAnswer.Clear>("a kimi whose parent chain reaches this shim is coai's, a grandchild kimi included");
    }

    [Fact]
    public void AnUnreadableListing_IsBusyWithTheReason_NeverClear()
    {
        var proc = ATerminalsKimi();
        proc.Stats[777] = () => throw new UnauthorizedAccessException("denied");
        var slept = new List<TimeSpan>();

        var answer = OnLinux(proc, slept).Wait(TimeSpan.FromSeconds(30));

        answer.Should().BeOfType<ForeignKimiAnswer.Unreadable>("an unreadable process listing was read as 'nobody is running'").Which.Reason.Should().Contain("/proc/777/stat");
        slept.Should().BeEmpty("an unreadable /proc does not become readable by waiting: the wait ends at once");
    }
}
