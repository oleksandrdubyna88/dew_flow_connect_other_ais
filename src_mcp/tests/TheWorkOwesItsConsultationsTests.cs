using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Which consultation a session owes, and which call may have it (issue #1266). The rules alone, without a server.</summary>
public sealed class TheWorkOwesItsConsultationsTests
{
    private static readonly string Problem = "The parser has two ways to count a field and I do not know which one the writers of the files meant. " + new string('x', 40);

    private static readonly SessionState Fresh = new("s-1", "D:/repo", "feature/x", new PanelConfig());

    private static ConsultDuty Had(string step, string state = ConsultDutyStates.Answered, int file = 0, string problem = "another question") =>
        new(step, file, state, "call", "2027-01-02T00:00:00Z", ConsultDuties.HashOf(problem));

    /// <summary>A design gate whose file was reviewed and resolved.</summary>
    private static SessionState AtTheGate(int file = 1)
    {
        var two = ReviewerSummary.AllAnswered(2);
        var planned = Fresh with { Declarations = new PlanDeclarations(true, "a reason with words", false, "a reason with words") };
        var gated = ((Transition.Moved)RoundMachine.Resolve(((Transition.Ok)RoundMachine.CompleteRound(planned, GateResult.Empty, two)).State, [])).State;
        var at = gated;
        for (var n = 1; ; n++)
        {
            at = ((Transition.Moved)RoundMachine.Resolve(((Transition.Ok)RoundMachine.CompleteRound(at, GateResult.Empty, two)).State, [])).State;
            if (n == file)
            {
                return at;
            }

            at = RoundMachine.Choose(at, GateKind.Design, n, "neither", "", "again", "person");
        }
    }

    [Fact]
    public void A_new_session_owes_the_one_before_the_plan_and_then_the_one_after_it()
    {
        ConsultDuties.Owed(Fresh, []).Should().Be(ConsultSteps.BeforePlan);
        ConsultDuties.Owed(Fresh, [Had(ConsultSteps.BeforePlan)]).Should().Be(ConsultSteps.AfterPlan);
        ConsultDuties.Owed(Fresh, [Had(ConsultSteps.BeforePlan), Had(ConsultSteps.AfterPlan)]).Should().BeEmpty();
        ConsultDuties.Refusal(Fresh, []).Should().Contain("step: \"before_plan\"").And.Contain("does not stop you");
    }

    [Fact]
    public void The_one_after_the_plan_does_not_go_first()
    {
        ConsultDuties.AskRefusal(Fresh, [], ConsultSteps.AfterPlan, Problem).Should().Contain("comes first");
        ConsultDuties.AskRefusal(Fresh, [Had(ConsultSteps.BeforePlan)], ConsultSteps.AfterPlan, Problem).Should().BeEmpty();
    }

    [Fact]
    public void A_call_nobody_answered_settles_it_and_a_later_answer_raises_it_but_never_the_other_way()
    {
        List<ConsultDuty> duties = [Had(ConsultSteps.BeforePlan, ConsultDutyStates.NotAnswered)];
        ConsultDuties.Owed(Fresh, duties).Should().Be(ConsultSteps.AfterPlan, "a vendor that is down does not stop the work");

        duties = ConsultDuties.With(duties, Had(ConsultSteps.BeforePlan));
        ConsultDuties.With(duties, Had(ConsultSteps.BeforePlan, ConsultDutyStates.NotAnswered)).Should().ContainSingle().Which.State.Should().Be(ConsultDutyStates.Answered);
    }

    [Fact]
    public void Each_round_of_manual_tests_owes_its_own_and_one_before_the_person_owes_none()
    {
        var done = new ConsultPlace(Fresh with { Stage = Stage.Done, PlanProceeded = true }, ManualRound: 2);
        List<ConsultDuty> first = [Had(ConsultSteps.GateManual, file: 1)];

        ConsultDuties.Owed(done, first).Should().Be(ConsultSteps.GateManual, "the answer to round 1 is not about round 2");
        ConsultDuties.Standing(done, first, ConsultSteps.GateManual).Should().Be(ConsultDutyStates.NotYet);
        ConsultDuties.Owed(done with { ManualWaits = true }, first).Should().BeEmpty();
        ConsultDuties.Standing(done with { ManualWaits = true }, first, ConsultSteps.GateManual).Should().Be(ConsultDutyStates.Answered);
        ConsultDuties.Owed(done with { ManualRound = 0 }, first).Should().BeEmpty("nothing is left for a person");
        ConsultDuties.AskRefusal(Fresh, [], ConsultSteps.GateManual, Problem).Should().Contain("before show_manual_tests");
    }

    [Fact]
    public void A_session_from_before_this_version_owes_nothing_and_is_not_known()
    {
        ConsultDuties.Owed(Fresh, null).Should().BeEmpty();
        ConsultDuties.Refusal(Fresh, null).Should().BeEmpty();
        ConsultDuties.Standing(Fresh, null, ConsultSteps.BeforePlan).Should().BeEmpty("coai does not know, which is not 'not yet'");
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void A_second_plan_round_or_a_plan_that_proceeded_owes_nothing(int rounds, bool proceeded) =>
        ConsultDuties.Owed(Fresh with { RoundsRunThisStage = rounds, PlanProceeded = proceeded }, []).Should().BeEmpty();

    [Fact]
    public void Each_file_of_a_gate_owes_its_own_and_a_corrected_file_is_the_same_file()
    {
        var first = AtTheGate();
        ConsultDuties.Owed(first, []).Should().Be(ConsultSteps.GateDesign);
        List<ConsultDuty> had = [Had(ConsultSteps.GateDesign, file: 1)];
        ConsultDuties.Owed(first, had).Should().BeEmpty("the file may be corrected after the answers, it is still file 1");

        var second = AtTheGate(file: 2);
        ConsultDuties.Owed(second, had).Should().Be(ConsultSteps.GateDesign, "after 'Neither' it is a new drawing");
    }

    [Fact]
    public void A_gate_is_asked_about_only_after_its_review_round_was_resolved()
    {
        var two = ReviewerSummary.AllAnswered(2);
        var planned = Fresh with { Declarations = new PlanDeclarations(true, "a reason with words", false, "a reason with words") };
        var entered = ((Transition.Moved)RoundMachine.Resolve(((Transition.Ok)RoundMachine.CompleteRound(planned, GateResult.Empty, two)).State, [])).State;

        ConsultDuties.Owed(entered, []).Should().BeEmpty("nothing is drawn yet, and review_variants is what comes now");
        ConsultDuties.AskRefusal(entered, [], ConsultSteps.GateDesign, Problem).Should().Contain("after the review round");
        ConsultDuties.AskRefusal(AtTheGate(), [], ConsultSteps.GateArchitecture, Problem).Should().NotBeEmpty("the design gate is the open one");
    }

    [Fact]
    public void A_step_needs_a_question_of_its_own()
    {
        ConsultDuties.AskRefusal(Fresh, [], ConsultSteps.BeforePlan, "too short").Should().Contain("100 characters");
        ConsultDuties.AskRefusal(Fresh, [], "gate_taste", Problem).Should().Contain("must be one of");
        ConsultDuties.AskRefusal(Fresh, [Had(ConsultSteps.BeforePlan, problem: Problem)], ConsultSteps.AfterPlan, "  " + Problem + "\n").Should().Contain("same question");
        ConsultDuties.AskRefusal(Fresh, [Had(ConsultSteps.BeforePlan, problem: Problem)], ConsultSteps.BeforePlan, Problem).Should().BeEmpty("asked again at the same step it may be");
    }

    [Fact]
    public void A_call_without_a_step_is_filed_where_the_session_stands()
    {
        ConsultSteps.Of(null).Should().Be(ConsultSteps.Other);
        ConsultSteps.Of(Fresh).Should().Be(ConsultSteps.BeforePlan);
        ConsultSteps.Of(Fresh with { RoundsRunThisStage = 1 }).Should().Be(ConsultSteps.AfterPlan);
        ConsultSteps.Of(Fresh with { Stage = Stage.ArchitectureGate }).Should().Be(ConsultSteps.GateArchitecture);
        ConsultSteps.Of(Fresh with { Stage = Stage.DesignGate }).Should().Be(ConsultSteps.GateDesign);
        ConsultSteps.Of(Fresh with { Stage = Stage.CodeReview }).Should().Be(ConsultSteps.Code);
        ConsultSteps.Of(Fresh with { Stage = Stage.TestsReview }).Should().Be(ConsultSteps.Tests);
        ConsultSteps.Of(Fresh with { Stage = Stage.Done }).Should().Be(ConsultSteps.Other);
        ConsultSteps.Of(Fresh with { Document = "doc" }).Should().Be(ConsultSteps.Other);
    }
}
