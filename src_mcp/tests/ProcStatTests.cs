using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The one reader of a <c>/proc/&lt;pid&gt;/stat</c> line (DL10 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>), extracted from <c>ProcessTree</c>: pid, parent, <c>comm</c> and
/// state, over fake lines and a fake <see cref="IProcReads"/>. The name field is the trap — the kernel prints any thread name between brackets, spaces and brackets
/// included — and a process that has exited (<c>Z</c>, <c>X</c>) must read as that. <c>TheTreeIsReadByIdentityTests</c> stays green unchanged: that is the proof nothing moved.
/// </summary>
public sealed class ProcStatTests
{
    private const string Tail = "1234 1234 0 -1 4194560 100 0 0 0 1 2 0 0 20 0 1 0 4000 1000 100 18446744073709551615";

    private static ProcStatLine Line(string text, int pid = 1234) =>
        ProcStat.Parse(pid, text).Should().BeOfType<ProcStatRead.Read>($"'{text}' is a stat line").Subject.Line;

    [Theory]
    [InlineData("a)b")]
    [InlineData("(x)")]
    [InlineData("x) S 5 (y")]
    [InlineData("tab\tname")]
    public void ANameWithBrackets_IsCutAtTheLastClosingBracket_AndTheFieldsAreCountedFromThere(string comm) =>
        Line($"42 ({comm}) S 9 {Tail}", 42).Should().Be(new ProcStatLine(42, comm, "S", 9, StartTicks: 4000), "the parent is 9, not the 5 inside the name");
}
