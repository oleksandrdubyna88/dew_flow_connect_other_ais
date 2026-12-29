using CoaiMcp.Core.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, T2 and T6: the call's tree watch — one gate, one sticky state that keeps the FIRST
/// non-empty change list — and the gate the members' health writes go through.
/// </summary>
public sealed class ATreeWatchKeepsTheFirstChangeSeenTests
{
    private static IReadOnlyList<TreeChange> Changes(params string[] paths) => [.. paths.Select(path => new TreeChange(path, "added"))];

    [Fact]
    public void AChangeSeenOnce_StaysSeen_EvenWhenTheTreeIsPutBack_AndEveryComparisonAfterNamesTheSamePaths()
    {
        var watch = new TreeWatch(new CallGate());
        watch.Observe(Changes("First.cs"));

        watch.Observe([]).Select(c => c.Path).Should().Equal(["First.cs"], "its own comparison found a clean tree, and what was seen stays seen");
        watch.Observe(Changes("Second.cs")).Select(c => c.Path).Should().Equal(["First.cs"], "the FIRST non-empty list is kept, not the latest");
        watch.Seen.Select(c => c.Path).Should().Equal("First.cs");
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
        }
        while (value > seen && Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}
