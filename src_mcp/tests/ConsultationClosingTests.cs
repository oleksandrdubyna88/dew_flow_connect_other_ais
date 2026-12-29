using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Who may end a consultation, with what word, and what may never be overwritten.
/// </summary>
/// <remarks>
/// <para>A table, like <see cref="ConsultationRules"/> beside it, and for the same reason: every
/// refusal names its cure, and a rule that lives inside an async service is a rule no test reaches.</para>
/// <para>The distinction the whole thing turns on: <c>lapsed</c> is NOT a verdict. It is the server
/// saying the clock ran out, which is a fact about time rather than about whether the advice was any
/// good — so a person may still record what they found. A verdict somebody actually reached is
/// immutable. (issue #309.)</para>
/// </remarks>
public sealed class ConsultationClosingTests
{
    private static ConsultationRecord Record(string outcome = "", string status = ConsultationStatuses.Open) =>
        new("c1", "caller-a", "claude", "s1", "D:/repo", "main", "sha", "codex", "gpt-6", "codex",
            ConsultationMemories.VendorRemembers, 5, "2026-09-17T09:00:00.0000000Z")
        {
            Status = status,
            Outcome = outcome,
        };

    [Fact]
    public void LapsingNeverOVERWRITESAVerdictSomebodyReached()
    {
        // A caller that closed its consultation as `solved` and then let the clock run out must
        // keep its verdict: the sweep runs later and would otherwise erase it.
        var already = ConsultationClosing.Lapse(Record(ConsultationOutcomes.Solved));

        already.Outcome.Should().Be(ConsultationOutcomes.Solved);
    }

}
