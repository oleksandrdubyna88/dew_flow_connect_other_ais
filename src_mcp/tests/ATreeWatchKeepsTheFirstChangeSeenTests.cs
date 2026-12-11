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
    public void ACleanWatch_PassesEveryCleanComparison()
    {
        var watch = new TreeWatch(new CallGate());

        watch.Observe([]).Should().BeEmpty();
        watch.Observe([]).Should().BeEmpty();
        watch.Seen.Should().BeEmpty();
    }

    [Fact]
    public void AComparisonBeforeTheChange_StaysClean_AndTheFirstThatSeesOneNamesIt()
    {
        var watch = new TreeWatch(new CallGate());

        watch.Observe([]).Should().BeEmpty("the member that ended first passed a clean check");
        watch.Observe(Changes("Written.cs")).Select(c => c.Path).Should().Equal("Written.cs");
        watch.Seen.Select(c => c.Path).Should().Equal("Written.cs");
    }

    [Fact]
    public void AChangeSeenOnce_StaysSeen_EvenWhenTheTreeIsPutBack_AndEveryComparisonAfterNamesTheSamePaths()
    {
        var watch = new TreeWatch(new CallGate());
        watch.Observe(Changes("First.cs"));

        watch.Observe([]).Select(c => c.Path).Should().Equal(["First.cs"], "its own comparison found a clean tree, and what was seen stays seen");
        watch.Observe(Changes("Second.cs")).Select(c => c.Path).Should().Equal(["First.cs"], "the FIRST non-empty list is kept, not the latest");
        watch.Seen.Select(c => c.Path).Should().Equal("First.cs");
    }

    [Fact]
    public async Task ComparisonsThatFinishAtOnce_AllAgreeOnOneChangeList()
    {
        var watch = new TreeWatch(new CallGate());

        var answers = await Task.WhenAll(Enumerable.Range(0, 16).Select(at => Task.Run(() => watch.Observe(Changes($"File{at}.cs")), TestContext.Current.CancellationToken)));

        answers.Select(a => string.Join(",", a.Select(c => c.Path))).Distinct().Should().ContainSingle("every comparison after the first change names the same paths");
        answers[0].Select(c => c.Path).Should().Equal(watch.Seen.Select(c => c.Path));
    }

    [Fact]
    public async Task TheGate_LetsOneWorkRunAtATime_ForTheHealthWritesOfTheMembers()
    {
        var gate = new CallGate();
        var inside = 0;
        var most = 0;

        await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => Task.Run(() => CallGate.Serialize(gate, () =>
        {
            var now = Interlocked.Increment(ref inside);
            InterlockedMax(ref most, now);
            Thread.Sleep(2);
            Interlocked.Decrement(ref inside);
        }), TestContext.Current.CancellationToken)));

        most.Should().Be(1, "two members' whole-file read-modify-writes must not overlap");
    }

    [Fact]
    public void WithoutAGate_TheWorkRunsPlainly_ForACallThatAsksOneConsultant()
    {
        var ran = false;

        CallGate.Serialize(null, () => ran = true);

        ran.Should().BeTrue();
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
