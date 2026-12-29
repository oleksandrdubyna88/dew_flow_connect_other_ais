using System.Text.Json;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S4 tests 19–35, 46, 49, 50 and 52–54, and 56: the reader says which of the four states it reached and why — in a closed
/// vocabulary — and a gap it could not see is a named reason, never a silent default.
/// </summary>
/// <remarks>
/// Every reason is asserted through <c>State.Render()</c>, the one text E5 will show. A test that cuts a file by bytes computes the cut
/// from the raw bytes, each line with its OWN terminator, after every mutation that changes them.
/// </remarks>
public sealed class TheCallerTranscriptSaysWhatItDidNotSeeTests
{
    private const string Prefix = "unseen-";
    private const string C02Agent = "303b2866f0b3022b2";
    private const string C07Depth1 = "207bc560f3fb5a452";
    private const string C14Agent = "2edf3ddec8861a853";

    private static string Reasons(ObservedSession session) => session.State.Render();

    private static ObservedSession Read(string name, TempDir dir, Action<CallerTranscriptFixture>? mutate = null)
    {
        var fixture = CallerTranscriptFixture.Materialise(name, dir);
        mutate?.Invoke(fixture);

        return fixture.Read();
    }

    [Fact]
    public void The_read_stops_at_the_time_budget_and_says_so()
    {
        using var dir = TempDir.For(Prefix);
        var fixture = CallerTranscriptFixture.Materialise("resumed-agent", dir);
        var clock = new SteppingClock(new DateTimeOffset(fixture.LargestStamp(), TimeSpan.Zero), TimeSpan.FromSeconds(1));

        var session = fixture.Read(new ReadBudget(long.MaxValue, TimeSpan.FromSeconds(2), clock));

        Reasons(session).Should().Be("partial: read budget");
        var inReadOrder = fixture.ByteLengths(TranscriptFile.Main).Concat(fixture.ByteLengths(TranscriptFile.Agent(C14Agent)));
        session.Diagnostics.BytesInSlice.Should().Be(inReadOrder.Take(2).Sum(n => (long)n), "the clock was read once per line (main first, then the agent file) and the third line was past the budget");
    }

    // ---- added after the E3 code gate (finding 15): an id is kept only on its shape ---------------------------------------

    private const string Sentence = "a sentence an id never is";

    /// <summary>Every member of a session that holds an id read from a transcript or a meta.</summary>
    private static IEnumerable<string> Ids(ObservedSession session) =>
    [
        .. session.Agents.SelectMany(a => new[] { a.Key, a.ParentKey, a.ToolUseId }),
        .. session.Messages.SelectMany(m => new[] { m.AgentKey, m.MessageId }),
        .. session.Writes.Select(w => w.AgentKey),
        .. session.UnobservedLaunches.SelectMany(u => new[] { u.ParentKey, u.ToolUseId }),
    ];
}
