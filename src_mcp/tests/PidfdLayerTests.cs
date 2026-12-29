using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The pidfd layer and the by-identity signalling built on it (DL9 and S-K21 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; A3 §4.4–§4.5): the layer picks libc's wrapper or the raw
/// <c>syscall</c> and refuses a kernel with no pidfd, and <c>TreeSignals</c> pins → checks → signals through the descriptor, never by number. The logic runs on every platform over a fake
/// of <see cref="IPidfdCalls"/>; the REAL kernel is the Linux arms at the end (the ubuntu CI job; they skip elsewhere).
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class PidfdLayerTests
{
    private const int SigKill = 9;
    private const int Eperm = 1;

    private static readonly DateTime Started = new(2026, 10, 16, 8, 0, 0, DateTimeKind.Utc);

    private static ProcessIdentity Member(int pid) => new(pid, Started);

    /// <summary>The calls, recorded: a descriptor is its pid; any call can be made to answer an errno; one log holds every call in order.</summary>
    private sealed class FakeCalls(List<string>? log = null) : IPidfdCalls
    {
        public List<string> Log { get; } = log ?? [];

        public int OpenAnswer { get; init; }

        public int SignalAnswer { get; init; }

        public bool Readable { get; init; }

        public int Open(int pid)
        {
            Log.Add($"open:{pid}");

            return OpenAnswer != 0 ? -OpenAnswer : pid;
        }

        public int Signal(int fd, int signal)
        {
            Log.Add($"signal:{fd}:{signal}");

            return SignalAnswer;
        }

        public int Poll(IReadOnlyList<int> fds, bool[] ready, int milliseconds)
        {
            Log.Add($"poll:{string.Join(',', fds)}");
            ready[0] = Readable;

            return Readable ? 1 : 0;
        }

        public void Close(int fd) => Log.Add($"close:{fd}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFilterThatRefusesTheSignal_ClosesTheRoad_NamingTheErrno_AndTheDescriptorIsClosed(bool wrapper)
    {
        var calls = new FakeCalls { SignalAnswer = Eperm };

        using (PidfdLayer.Using(wrapper, calls))
        {
            PidfdLayer.Current.Should().BeOfType<PidfdSupport.Missing>("a descriptor that cannot be signalled is not a road");
            PidfdLayer.Refusal().Should().Contain("`pidfd_send_signal` answered errno 1 (EPERM)").And.Contain("does not launch it");
        }

        calls.Log.Should().Equal($"open:{Environment.ProcessId}", $"signal:{Environment.ProcessId}:0", $"close:{Environment.ProcessId}");
    }

    // ---------- TreeSignals over the fake ----------

    private static IReadOnlyList<Signalled> Kill(FakeCalls calls, Liveness liveness, params ProcessIdentity[] members) =>
        TreeSignals.Kill(members, calls, member =>
        {
            calls.Log.Add($"check:{member.Pid}");

            return liveness;
        });

    [Fact]
    public void AnAliveMember_IsPinnedFirst_ThenChecked_ThenSignalledThroughTheDescriptor_AndTheDescriptorIsClosed()
    {
        var calls = new FakeCalls();

        var answers = Kill(calls, new Liveness.Alive(), Member(10));

        answers.Should().Equal(new Signalled.Sent(Member(10)));
        calls.Log.Should().Equal("open:10", "check:10", $"signal:10:{SigKill}", "close:10");
    }

    // ---------- by EXACT start ticks: one read of the stat line, no slack ----------

    private static IReadOnlyList<Signalled> KillByTicks(FakeCalls calls, FakeProcReads proc, ulong recorded) =>
        TreeSignals.Kill([new PinnedMember(Member(10), recorded)], calls, pinned => LivenessCheck.Linux(pinned.Identity, pinned.StartTicks, proc, _ => Started));

    [Fact]
    public void AMemberWhoseStartTicksMatch_IsSignalled_AndOneTickApart_IsAStrangerLeftAlone()
    {
        var proc = new FakeProcReads().With(10, "S");
        var same = new FakeCalls();
        var other = new FakeCalls();

        KillByTicks(same, proc, 4000).Should().Equal(new Signalled.Sent(Member(10)));
        var answers = KillByTicks(other, proc, 4001);

        answers.Should().ContainSingle().Which.Should().BeOfType<Signalled.Gone>().Which.Why.Should().Contain("the pid is reused");
        other.Log.Should().NotContain(call => call.StartsWith("signal:", StringComparison.Ordinal), "a pid whose start ticks differ by ONE is another process: the 1 s identity slack is not the rule here");
    }

    // ---------- the real kernel (Linux CI) ----------

    private static Process Sleeper()
    {
        var info = new ProcessStartInfo("sleep") { UseShellExecute = false, ArgumentList = { "600" } };

        return Process.Start(info)!;
    }

    private static void EndAnyway(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }

        process.Dispose();
    }

    private static ProcessIdentity IdentityOf(Process process) => new(process.Id, ProcessTracking.StartedAt(process.Id)!.Value);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EitherRoad_PinsAndEndsARealProcessByIdentity(bool wrapper)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "pidfd is a Linux call");
        Assert.SkipWhen(wrapper && PidfdLayer.Current is not PidfdSupport.Wrapper, "this libc has no pidfd wrappers (glibc before 2.36): the raw road is the only one, and it is the other row");
        using var road = PidfdLayer.Using(wrapper);
        var calls = PidfdLayer.Current switch
        {
            PidfdSupport.Wrapper w => w.Calls,
            PidfdSupport.Raw r => r.Calls,
            _ => throw new InvalidOperationException("this kernel has no pidfd: Kimi would be refused, and a CI kernel is 5.3 or later"),
        };
        var process = Sleeper();
        try
        {
            var identity = IdentityOf(process);

            var answers = TreeSignals.Kill([identity], calls);

            answers.Should().Equal(new Signalled.Sent(identity));
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            process.ExitCode.Should().Be(128 + SigKill, "it was ended by SIGKILL, through the descriptor");
        }
        finally
        {
            EndAnyway(process);
        }
    }

    /// <summary><c>const char *gnu_get_libc_version(void)</c>, called through its exported address: the test project does not allow the unsafe code a <c>LibraryImport</c> needs.</summary>
    private delegate nint GnuGetLibcVersion();

    private static async Task BecomesZombieAsync(int pid)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < until)
        {
            if (ProcStat.ReadFor(pid, ProcReads.Real) is ProcStatRead.Read { Line.State: "Z" })
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Fail("the outer sleep never reaps, so the killed child should have stayed a zombie");
    }
}
