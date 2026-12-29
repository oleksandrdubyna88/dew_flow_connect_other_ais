using System.Collections.Immutable;
using Xunit;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.Rounds;
using FluentAssertions;

namespace CoaiMcp.Tests;

public sealed class RoundMachineTests
{
    private static SessionState Fresh(PanelConfig? config = null) =>
        new("s-1", "D:/repo", "feature/x", config ?? new PanelConfig());

    private static Finding F(string title = "finding") =>
        new(Severity.Major, Category.Security, "src/A.cs", 1, title, "why it breaks", "fix", ["codex"]);

    private static GateResult Failing(int count = 3) =>
        new(count, false, [.. Enumerable.Range(0, count).Select(i => F($"finding {i}"))], []);

    private static GateResult Passing() => GateResult.Empty;

    private static readonly ReviewerSummary AllSix = ReviewerSummary.AllAnswered(6);

    /// <summary>Run one full round: begin → complete → resolve(accept all).</summary>
    private static SessionState RoundTrip(SessionState s, GateResult gate)
    {
        var ok = (Transition.Ok)RoundMachine.CompleteRound(s, gate, AllSix);
        return ((Transition.Moved)RoundMachine.Resolve(
            ok.State,
            [.. gate.Gating.Select(f => (Decision)new Decision.Accepted(f))])).State;
    }

    [Fact]
    public void SecondRound_BeforeResolve_Refuses()
    {
        var awaiting = ((Transition.Ok)RoundMachine.CompleteRound(Fresh(), Failing(), AllSix)).State;

        RoundMachine.BeginPlanRound(awaiting).Should().BeOfType<Transition.Refused>()
            .Which.Sentence.Should().Contain("resolve");
    }

    // The four outcomes a round can end in — the whole verdict set of v2. Each test below fails if its branch is deleted
    // (checked by breaking the branch in RoundMachine / AutoVerdicts, then restoring it).

    private static PanelConfig Patient(int rounds = 3) =>
        new(new Dictionary<string, RoleGate> { ["PlanCritique"] = new(rounds, 2) });

    [Fact]
    public void OverTheThreshold_WithRoundsLeft_IsRevise_AndTheStageStays()
    {
        var ok = (Transition.Ok)RoundMachine.CompleteRound(Fresh(Patient()), Failing(), AllSix);

        var revise = ok.Verdict.Should().BeOfType<RoundVerdict.Revise>().Subject;
        revise.RoundsLeft.Should().Be(2);
        ok.State.AdvanceOnResolve.Should().BeFalse("a revise asks for another round, it does not end the stage");
        ok.State.RoundsRunThisStage.Should().Be(1);
    }

    [Fact]
    public void ARoundOverTheThresholdOnTheLastRound_IsGoodEnough_NotARevise()
    {
        var s = Fresh(Patient(2));
        var first = (Transition.Ok)RoundMachine.CompleteRound(s, Failing(), AllSix);
        first.Verdict.Should().BeOfType<RoundVerdict.Revise>();
        var again = ((Transition.Moved)RoundMachine.Resolve(first.State, [])).State;

        RoundMachine.CompleteRound(again, Failing(), AllSix).Should().BeOfType<Transition.Ok>()
            .Which.Verdict.Should().BeOfType<RoundVerdict.GoodEnough>();
    }

    [Fact]
    public void AFinishedCodeStage_IsReopenedByAgain_KeepingWhatWasAgreed()
    {
        // Issue #490: the refusal named a door ("open a new one") that `open` does not have.
        var done = RoundTrip(RoundTrip(Fresh(), Passing()), Passing());

        var reopened = RoundMachine.BeginCodeRoundAgain(done).Should().BeOfType<Transition.Moved>().Which.State;

        reopened.Stage.Should().Be(Stage.CodeReview);
        reopened.RoundsRunThisStage.Should().Be(0, "a fresh budget, not a round past an exhausted one");
        reopened.PlanProceeded.Should().BeTrue("the plan the stage agreed on still stands");
        reopened.SessionId.Should().Be(done.SessionId);
    }
}
