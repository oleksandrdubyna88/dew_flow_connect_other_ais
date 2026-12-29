using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>What story 2's plan round found — the four that were true.</summary>
public sealed class ConsultStoryTwoGateTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-s2-gate-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    [Fact]
    public void AnAnswerFilePastRetentionIsRemoved_AndAFreshOneIsNot()
    {
        // Every turn leaves one, and they hold the working-tree diff and the caller's problem —
        // somebody's source code. Nothing was deleting them.
        var store = new ConsultationStore(_data);
        var answers = Directory.CreateDirectory(Path.Combine(store.Directory, "answers")).FullName;
        var old = Path.Combine(answers, "codex-consult-old.txt");
        var fresh = Path.Combine(answers, "codex-consult-fresh.txt");
        // A file this product did NOT write, exactly as old as the one it did. Age is not ownership,
        // and a sweep that removes what it did not put there is a sweep nobody can trust with a
        // directory. (codex, code round.)
        var somebodyElses = Path.Combine(answers, "notes-i-left-here.md");
        File.WriteAllText(old, "a diff nobody needs any more");
        File.WriteAllText(fresh, "a turn that is running right now");
        File.WriteAllText(somebodyElses, "mine, and just as old");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-9));
        File.SetLastWriteTimeUtc(somebodyElses, DateTime.UtcNow.AddDays(-9));

        store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(1);

        File.Exists(old).Should().BeFalse();
        File.Exists(fresh).Should().BeTrue("a file a running turn is still writing is younger than the window by definition");
        File.Exists(somebodyElses).Should().BeTrue("age is not ownership");
    }
}

/// <summary>The cumulative-usage rule itself, in the core, where the service reads it from.</summary>
/// <remarks>
/// Against the running total the record keeps (<see cref="ConsultationBilled"/>) since epic 2 of
/// PLAN_the_consultant_works_on_every_vendor.md — it was a list of the answered turns, which billed a failed
/// or interrupted turn again inside the next answer — and through the one subtraction, <c>Less</c>.
/// </remarks>
public sealed class CumulativeUsageTests
{
    private static Usage Reported(long tokensIn, long tokensOut, double? cost = null) => new(tokensIn, tokensOut, cost);

    /// <summary>
    /// E5.4 deviations 31 and 35: agy declares no restart, and its next report is measured against its LAST report, not the sum of what was billed —
    /// the rule a question row's agy lookup and a consultation share (both call <see cref="ConsultationUsage.Next"/>). The output of turn 2 is below
    /// turn 1's (agy's output is not measured cumulative): floored to 0, and turn 3's output is billed past turn 2's report (10), where the sum of the
    /// shares (1 342) would have floored it to 0 again.
    /// </summary>
    [Fact]
    public void AnAgyCounter_IsMeasuredAgainstItsLastReport_AcrossThreeTurns()
    {
        IConsultantRuntime agy = new AntigravityConsultant(new AntigravityRuntime());

        var first = ConsultationUsage.Next(Reported(14_138, 1_342), new ConsultationBilled(), agy.UsageCounterMayRestart);
        var second = ConsultationUsage.Next(Reported(30_843, 50), first.Counter, agy.UsageCounterMayRestart);
        var third = ConsultationUsage.Next(Reported(31_000, 60), second.Counter, agy.UsageCounterMayRestart);

        (second.Share.TokensIn, second.Share.TokensOut).Should().Be((16_705L, 0L), "no restart: the input is a delta, the output floored");
        second.Counter.Should().Be(new ConsultationBilled(30_843, 50), "the counter is agy's own last report");
        (third.Share.TokensIn, third.Share.TokensOut).Should().Be((157L, 10L), "measured against turn 2's report, never against the sum of the shares");
    }

    /// <summary>
    /// A turn that reached no model reports <see cref="Usage.None"/> — captured, and all zeros: an empty launch list (the deadline struck in the
    /// wait for the sign-in's gate), a refused or not-started launch, a timed-out one. That is "this turn consumed nothing", never "the vendor's
    /// counter is now 0": it moves no counter and is no restart, so the NEXT real report is still measured against the last one (the E5.4 review
    /// of 2026-10-27, R1 — moving it to 0/0 billed turn 1 again inside turn 3).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReportOfNothing_MovesNoCounter_AndIsNoReset(bool mayRestart)
    {
        var first = ConsultationUsage.Next(Reported(20_000, 30), new ConsultationBilled(), mayRestart);
        var nothing = ConsultationUsage.Next(Usage.None, first.Counter, mayRestart);
        var third = ConsultationUsage.Next(Reported(20_004, 42), nothing.Counter, mayRestart);

        (nothing.Share.TokensIn, nothing.Share.TokensOut).Should().Be((0L, 0L), "a turn that reached no model consumed nothing");
        nothing.Counter.Should().Be(first.Counter, "a report of nothing is not the vendor's counter");
        ConsultationUsage.IsAReset(Usage.None, first.Counter).Should().BeFalse("nothing reported is no restart");
        (third.Share.TokensIn, third.Share.TokensOut).Should().Be((4L, 12L), "the next real report is billed its delta, not turn 1 again");
    }
}
