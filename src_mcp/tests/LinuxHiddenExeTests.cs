using CoaiMcp.Runners.Kimi;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// DL10's re-decision of 2026-10-17 (<c>research/PLAN_kimi_and_vibe_on_linux.md</c>): Linux reads <c>/proc/&lt;pid&gt;/exe</c> under <c>PTRACE_MODE_READ_FSCREDS</c>, so a SAME-account process can still hide it — one with extra
/// capabilities, or a non-dumpable one. The ubuntu runner has <c>systemd --user</c> hiding it, and so does the owner's WSL2 (<c>systemd</c> and <c>(sd-pam)</c>). Every Kimi launch there would be Busy, which is "refuse
/// everything", not "refuse only what cannot be made safe". So the identity is read from <c>exe</c>, then — when it is denied — from <c>argv[0]</c> and <c>comm</c>; only a process whose <c>exe</c> AND <c>cmdline</c> are
/// both unreadable makes the listing unreadable. The three shapes measured, on the fake <c>/proc</c>.
/// </summary>
public sealed class LinuxHiddenExeTests
{
    private const int Shim = 100;

    private static FakeProcReads Machine() => new FakeProcReads()
        .Running(1, 0, "/sbin/init", "init")
        .Running(Shim, 1, "/usr/local/bin/coai-mcp", "coai-mcp");

    private static ProcessListing Listing(FakeProcReads proc) => new LinuxProcessListing(proc, Shim).Snapshot();

    private static IReadOnlyList<ProcessEntry> Listed(FakeProcReads proc) =>
        Listing(proc).Should().BeOfType<ProcessListing.Listed>("a hidden exe with a readable cmdline made the whole listing unreadable").Subject.Processes;

    [Fact]
    public void AHiddenExe_WhoseCmdlineNamesSystemd_IsNotKimi_AndDoesNotMakeTheListingUnreadable()
    {
        var proc = Machine().Hidden(700, 1, ["/usr/lib/systemd/systemd", "--user"], comm: "systemd");

        var processes = Listed(proc);

        processes.Single(entry => entry.Pid == 700).Name.Should().Be("systemd", "the identity is the basename of argv[0] when the exe is denied");
        ForeignKimiWatch.Foreign(processes, Shim).Should().BeEmpty("systemd --user is not a Kimi");
        KimiPresence.Of(new Fixed(Listing(proc))).Should().BeOfType<KimiPresence.NoKimi>();
    }

    private sealed class Fixed(ProcessListing listing) : IProcessList
    {
        public ProcessListing Snapshot() => listing;
    }
}
