using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The tri-state liveness (DL9 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>, the cadence consult 8df043b8): <c>Gone</c> only for ENOENT, another start time or an exited entry;
/// <c>Unknown</c> for any other failure — never <c>Gone</c>, because a caller that CLEARS something because a process is gone must not read "could not look" as "gone".
/// Over a fake <c>/proc</c> and a fake start-time read, so every answer runs on every platform.
/// </summary>
public sealed class LivenessCheckTests
{
    private static readonly DateTime Started = new(2026, 10, 16, 8, 0, 0, DateTimeKind.Utc);

    private static ProcessIdentity Member(int pid = 500) => new(pid, Started);

    private static Liveness Linux(FakeProcReads proc, Func<int, DateTime?>? startedAt = null, int pid = 500) =>
        LivenessCheck.Linux(Member(pid), proc, startedAt ?? (_ => Started));

    [Theory]
    [InlineData("EACCES")]
    [InlineData("EIO")]
    public void AnUnreadableStat_IsUnknown_NotGone(string errno)
    {
        var proc = new FakeProcReads();
        proc.Stats[500] = () => errno == "EACCES" ? throw new UnauthorizedAccessException(errno) : throw new IOException(errno);

        Linux(proc).Should().BeOfType<Liveness.Unknown>().Which.Reason.Should().Contain("/proc/500/stat", "EACCES on /proc/<pid>/stat was read as Gone");
    }

    // ---------- exact start ticks: one read of the stat line, one exact comparison ----------

    private static Liveness Exact(FakeProcReads proc, ulong ticks, Func<int, DateTime?>? startedAt = null) => LivenessCheck.Linux(Member(), ticks, proc, startedAt ?? (_ => Started));

    [Fact]
    public void ExactTicks_ThatMatch_ButTheListingsStartTimeDoesNot_IsAReusedPid_NeverPinned()
    {
        var proc = new FakeProcReads().With(500, "S");

        Exact(proc, 4000, _ => Started + TimeSpan.FromHours(1)).Should().BeOfType<Liveness.Gone>("the pid was reused between the listing and the pin: the new process has the ticks just read, and not the listed start time")
            .Which.Why.Should().Contain("reused");
        Exact(proc, 4000, _ => Started + TimeSpan.FromMilliseconds(400)).Should().BeOfType<Liveness.Alive>("within the identity slack it is the same process");
    }
}
