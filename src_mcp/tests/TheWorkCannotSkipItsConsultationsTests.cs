using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Through the service: the plan and the page of a gate are refused without their consultation, and what a call comes to is kept (issue #1266).</summary>
[Collection("fakecli-env")]
public sealed class TheWorkCannotSkipItsConsultationsTests : MandatoryConsScenarioBase
{
    private static readonly Dictionary<string, Says> BothAnswer = new() { ["a"] = new("Advice of a."), ["b"] = new("Advice of b.") };

    private static SessionState AtADesignGate(SessionState fresh) => fresh with
    {
        Stage = Stage.DesignGate,
        PlanProceeded = true,
        Declarations = new PlanDeclarations(true, "a new list on the page", false, "one function in one file"),
        DesignTrack = new GateTrack { FileNumber = 1, ReviewRan = true, ReviewResolved = true },
    };

    [Fact]
    public async Task The_first_plan_round_waits_for_both_and_then_goes()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given();
        var service = Owing(Consultants("a", "b"));

        ErrorOf(await ReviewPlan(service)).Should().Contain("before_plan was not had yet");
        ErrorOf(await Step(service, ConsultSteps.AfterPlan, plan: Plan)).Should().Contain("comes first");

        var before = await Step(service, ConsultSteps.BeforePlan);
        NoError(before);
        Settled(before).Should().BeTrue();
        before.GetProperty("step").GetProperty("next").GetString().Should().Contain("after_plan");
        ErrorOf(await ReviewPlan(service)).Should().Contain("after_plan was not had yet");
        ErrorOf(await Step(service, ConsultSteps.AfterPlan)).Should().Contain("over the written plan", "without the plan there is nothing to read");

        // The same conversation may carry both steps.
        Settled(await Step(service, ConsultSteps.AfterPlan, id: before.GetProperty("consultationId").GetString()!, plan: Plan)).Should().BeTrue();
        Session.Duties!.Select(duty => duty.State).Should().Equal(ConsultDutyStates.Answered, ConsultDutyStates.Answered);
        ErrorOf(await ReviewPlan(service)).Should().NotContain("was not had yet");
    }

    [Fact]
    public async Task A_consultant_is_handed_the_plan_and_is_not_told_that_somebody_is_stuck()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given(duties: [Had(ConsultSteps.BeforePlan)]);
        var prompts = new System.Collections.Concurrent.ConcurrentBag<string>();
        var seen = new TurnLauncher(_launcher) { Consultant = (request, ct) => { prompts.Add(request.StdIn); return _launcher.RunAsync(request, ct); } };

        await Step(Owing(Consultants("a", "b"), seen), ConsultSteps.AfterPlan, plan: Plan);

        prompts.Should().HaveCount(2).And.OnlyContain(prompt => prompt.Contains("Count the separator.") && prompt.Contains("The written plan") && !prompt.Contains("AI that is stuck"));
    }

    [Fact]
    public async Task A_new_page_waits_for_its_consultation_and_the_same_page_again_does_not()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given(AtADesignGate);
        var service = Owing(Consultants("a", "b"));

        ErrorOf(await Show(service)).Should().Contain("gate_design was not had yet");
        GateFiles.ReadMeta(GateFiles.FolderOf(_data, "s-owes", GateKind.Design, 1)).Should().BeNull("a refused page leaves nothing behind");

        Settled(await Step(service, ConsultSteps.GateDesign)).Should().BeTrue();
        ErrorOf(await Show(service)).Should().BeEmpty();

        Sessions.Save(Session with { Duties = [] });
        ErrorOf(await Show(service)).Should().BeEmpty("the page is already shown: the same content answers the stored result");
    }

    [Fact]
    public async Task A_drawing_after_Neither_owes_its_own()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Given(fresh => AtADesignGate(fresh) with { DesignTrack = new GateTrack { FileNumber = 2, ReviewRan = true, ReviewResolved = true } }, [Had(ConsultSteps.GateDesign, file: 1)]);

        ErrorOf(await Show(Owing(Consultants("a")))).Should().Contain("gate_design was not had yet");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task An_older_session_and_a_switched_off_setting_are_refused_nothing(bool older, bool mandatory)
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Given(AtADesignGate, older: older);

        ErrorOf(await Show(Owing(Consultants("a"), mandatory: mandatory))).Should().BeEmpty();
    }

    [Fact]
    public async Task Yesterdays_consultation_of_another_session_on_the_branch_does_not_count()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given();
        var service = Owing(Consultants("a", "b"));
        await Step(service, ConsultSteps.BeforePlan);

        Sessions.Save(new PersistedSession(Session.State with { SessionId = "s-today" }, []) { Duties = [] });

        ErrorOf(await ReviewPlan(service)).Should().Contain("before_plan was not had yet");
    }

    [Fact]
    public async Task One_of_two_is_enough_and_the_other_is_named()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("Advice of a."), ["b"] = new(string.Empty) { Exit = 3 } });
        Given();

        Settled(await Step(Owing(Consultants("a", "b")), ConsultSteps.BeforePlan)).Should().BeTrue();

        var duty = Session.Duties.Should().ContainSingle().Which;
        duty.State.Should().Be(ConsultDutyStates.Partly);
        duty.Said.Should().StartWith("b: ");
        Stats().Steps.Should().ContainSingle().Which.Should().Be(new ConsultStepCount(ConsultSteps.BeforePlan, 1, 1, 0, 1, 0, 0, 0));
    }

    [Fact]
    public async Task Nobody_answering_settles_it_and_is_said()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new(string.Empty) { Exit = 3 }, ["b"] = new(string.Empty) { Exit = 3 } });
        Given();
        var reply = await Step(Owing(Consultants("a", "b")), ConsultSteps.BeforePlan);

        Settled(reply).Should().BeTrue();
        reply.GetProperty("step").GetProperty("next").GetString().Should().Contain("Nobody answered");
        Session.Duties!.Single().State.Should().Be(ConsultDutyStates.NotAnswered);
        Stats().Steps.Single().Nobody.Should().Be(1);
    }

    [Fact]
    public async Task With_nobody_to_ask_the_step_is_settled_and_still_a_line_in_the_log()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Given();
        var nobody = new Dictionary<string, IReadOnlyList<ConsultantChoice>> { [CallerIdentity.Claude] = [new("no-such-vendor-1"), new("no-such-vendor-2")] };

        var reply = await Step(Owing(nobody), ConsultSteps.BeforePlan);

        ErrorOf(reply).Should().NotBeEmpty();
        Settled(reply).Should().BeTrue();
        var call = Stats().Calls.Should().ContainSingle().Which;
        call.Consultants.Should().HaveCount(2).And.OnlyContain(one => one.Outcome == CallOutcomes.Refused);
        call.ConsultationId.Should().BeEmpty();
    }

    [Fact]
    public async Task A_withdrawn_call_settles_nothing_and_says_nothing_against_the_consultants()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given();
        var gates = new Gates(this, ModelOf("a"), ModelOf("b"));
        using var caller = new CancellationTokenSource();

        var asking = Step(Owing(Consultants("a", "b"), gates.Launcher), ConsultSteps.BeforePlan, ct: caller.Token);
        await gates.EnteredAsync("a");
        await caller.CancelAsync();
        await FluentActions.Awaiting(() => asking).Should().ThrowAsync<OperationCanceledException>();

        Session.Duties.Should().BeEmpty();
        var stats = Stats();
        stats.Steps.Single().Should().Be(new ConsultStepCount(ConsultSteps.BeforePlan, 1, 1, 0, 0, 0, 0, 1));
        stats.Consultants.Should().OnlyContain(one => one.Refused == 0 && one.Failed == 0);
    }

    [Fact]
    public async Task A_late_answer_does_not_settle_what_the_session_has_moved_past()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(BothAnswer);
        Given(AtADesignGate);
        var gates = new Gates(this, ModelOf("a"));

        var asking = Step(Owing(Consultants("a"), gates.Launcher), ConsultSteps.GateDesign);
        await gates.EnteredAsync("a");
        Sessions.Save(Session with { State = Session.State with { DesignTrack = new GateTrack { FileNumber = 2, ReviewRan = true, ReviewResolved = true } } });
        gates.Release("a");

        Settled(await asking).Should().BeFalse();
        Session.Duties.Should().BeEmpty("the answer was about file 1");
        Stats().Calls.Should().ContainSingle("the call was made all the same");
    }

    [Fact]
    public async Task Open_and_status_name_the_step_that_is_due()
    {
        var service = Owing(Consultants("a"));
        foreach (var reply in new[] { await service.OpenAsync(_repo, Branch, ct: TestContext.Current.CancellationToken), await service.StatusAsync(_repo, Branch) })
        {
            System.Text.Json.JsonDocument.Parse(reply).RootElement.GetProperty("nextStep").GetString().Should().Contain("before_plan");
        }
    }
}
