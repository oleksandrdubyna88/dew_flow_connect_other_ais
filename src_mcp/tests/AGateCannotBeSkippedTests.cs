using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical test 3 of issue #1174: a plan that declared a UI or architecture change cannot reach the code stage before a
/// variant was chosen at its gate, and a plan that declared neither runs exactly as before. A miss builds code before the
/// person chose.
/// </summary>
public sealed class AGateCannotBeSkippedTests
{
    private static readonly ReviewerSummary Two = ReviewerSummary.AllAnswered(2);

    private static SessionState AfterThePlan(bool ui, bool architecture)
    {
        var planned = new SessionState("s-1", "D:/repo", "feature/x", new PanelConfig())
        {
            Declarations = new PlanDeclarations(ui, "a reason with words", architecture, "a reason with words"),
        };
        var ok = (Transition.Ok)RoundMachine.CompleteRound(planned, GateResult.Empty, Two);
        return ((Transition.Moved)RoundMachine.Resolve(ok.State, [])).State;
    }

    private static SessionState ReviewedAndResolved(SessionState s, GateKind gate)
    {
        ((Transition.Moved)RoundMachine.BeginVariantsRound(gate)(s)).State.Should().Be(s);
        var finding = new Finding(Severity.Major, Category.Ux, "", 0, "v1 misses the plan", "why", "fix", ["codex"]);
        var ok = (Transition.Ok)RoundMachine.CompleteRound(s, new GateResult(1, false, [finding], []), Two);
        ok.Verdict.Should().NotBeOfType<RoundVerdict.Revise>("a variants file has one review round, whatever its findings");
        return ((Transition.Moved)RoundMachine.Resolve(ok.State, [new Decision.Accepted(finding)])).State;
    }

    [Fact]
    public void A_UI_change_holds_the_code_stage_until_a_variant_is_chosen()
    {
        var gated = AfterThePlan(ui: true, architecture: false);

        gated.Stage.Should().Be(Stage.DesignGate);
        RoundMachine.BeginCodeRound(gated).Should().BeOfType<Transition.Refused>().Which.Sentence.Should().Contain("chosen");
        RoundMachine.ShowRefusal(gated, GateKind.Design).Should().NotBeEmpty("nothing was reviewed yet");

        var resolved = ReviewedAndResolved(gated, GateKind.Design);

        resolved.Stage.Should().Be(Stage.DesignGate, "resolve of a gate round never advances it");
        RoundMachine.BeginCodeRound(resolved).Should().BeOfType<Transition.Refused>();
        RoundMachine.BeginVariantsRound(GateKind.Design)(resolved).Should().BeOfType<Transition.Refused>(
            "one review round per file");
        RoundMachine.ShowRefusal(resolved, GateKind.Design).Should().BeEmpty();

        var chosen = RoundMachine.Choose(resolved, GateKind.Design, 1, "v2", "Two: the second", "", "person");

        chosen.Stage.Should().Be(Stage.CodeReview);
        RoundMachine.BeginCodeRound(chosen).Should().BeOfType<Transition.Moved>();
    }

    [Fact]
    public void A_redraw_opens_a_new_file_with_its_own_one_review_round()
    {
        var resolved = ReviewedAndResolved(AfterThePlan(ui: true, architecture: false), GateKind.Design);

        var redraw = RoundMachine.Choose(resolved, GateKind.Design, 1, "neither", "", "bigger buttons", "person");

        redraw.Stage.Should().Be(Stage.DesignGate);
        redraw.TrackOf(GateKind.Design).FileNumber.Should().Be(2);
        redraw.TrackOf(GateKind.Design).RedrawNote.Should().Be("bigger buttons");
        RoundMachine.BeginVariantsRound(GateKind.Design)(redraw).Should().BeOfType<Transition.Moved>();
        RoundMachine.Choose(redraw, GateKind.Design, 1, "v1", "One", "", "person").Should().Be(redraw,
            "a choice for the old file does not move the session");
    }

    [Fact]
    public void Both_changes_run_the_architecture_gate_first_then_the_design_gate()
    {
        var gated = AfterThePlan(ui: true, architecture: true);
        gated.Stage.Should().Be(Stage.ArchitectureGate);
        RoundMachine.BeginVariantsRound(GateKind.Design)(gated).Should().BeOfType<Transition.Refused>();

        var design = RoundMachine.Choose(ReviewedAndResolved(gated, GateKind.Architecture), GateKind.Architecture, 1, "v1", "One", "", "models");
        design.Stage.Should().Be(Stage.DesignGate);
        RoundMachine.BeginCodeRound(design).Should().BeOfType<Transition.Refused>();

        var code = RoundMachine.Choose(ReviewedAndResolved(design, GateKind.Design), GateKind.Design, 1, "v3", "Three", "", "person");
        code.Stage.Should().Be(Stage.CodeReview);
        RoundMachine.ChoicesForTheScope(code).Should().Contain("architecture gate: v1").And.Contain("design gate: v3");
    }

    [Fact]
    public void A_plan_that_declares_neither_goes_straight_to_the_code_stage()
    {
        var plain = AfterThePlan(ui: false, architecture: false);

        plain.Stage.Should().Be(Stage.CodeReview);
        RoundMachine.BeginCodeRound(plain).Should().BeOfType<Transition.Moved>();
        RoundMachine.OpenGate(plain).Should().BeNull("a coder or work job may inherit this plan");
        RoundMachine.OpenGate(AfterThePlan(ui: true, architecture: false)).Should().Be(GateKind.Design,
            "a coder or work job is refused while this is open");
    }
}
