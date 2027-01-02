using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>What the page is told of the consultations: the step, who answered, who did not and why (issue #1266), as <c>shared</c> with the extension.</summary>
[Collection("fakecli-env")]
public sealed class TheLogSaysAtWhichStepOthersWereAskedTests : MandatoryConsScenarioBase
{
    private void InTheDatabase(Action<RoundsDb> write)
    {
        using var db = RoundsDb.Open(_data, Logger.None)!;
        write(db);
    }

    private void Sql(string sql) => InTheDatabase(db =>
    {
        using var command = db.Command();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    });

    private static ConsultCallModelRow Model(string name, string outcome, string reason = "", string advice = "") =>
        new(name, ModelOf(name), outcome, reason, string.Empty, string.Empty, 10, 5, null, advice, string.Empty);

    private static ConsultCallRow Call(string id, string step, string branch, string at, params ConsultCallModelRow[] models) =>
        new(id, ConsultCallRow.Cons, step, true, "s-" + branch, "/repo/garden", branch, CallerIdentity.Claude, "a-model", at, at, "The question of " + id) { ConsultationId = "c-" + id, Models = models };

    [Theory]
    [InlineData(Stage.PlanReview, 0, ConsultSteps.BeforePlan)]
    [InlineData(Stage.PlanReview, 1, ConsultSteps.AfterPlan)]
    [InlineData(Stage.DesignGate, 0, ConsultSteps.GateDesign)]
    [InlineData(Stage.CodeReview, 0, ConsultSteps.Code)]
    [InlineData(Stage.TestsReview, 0, ConsultSteps.Tests)]
    public async Task A_call_without_a_step_is_counted_where_the_session_stands_and_is_not_one_it_owed(Stage stage, int rounds, string step)
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("Advice of a.") });
        Given(fresh => fresh with { Stage = stage, RoundsRunThisStage = rounds });

        NoError(await Consult(Owing(Consultants("a")), "The second test is red and I do not see why."));

        Stats().Steps.Should().ContainSingle().Which.Should().Be(new ConsultStepCount(step, 1, 0, 1, 0, 0, 0, 0));
        Session.Duties.Should().BeEmpty("only a call that names the step has it");
    }

    [Fact]
    public async Task Every_turn_of_a_conversation_has_the_step_it_was_asked_at()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("Advice of a.") });
        Given();
        var service = Owing(Consultants("a"));
        var id = (await Step(service, ConsultSteps.BeforePlan)).GetProperty("consultationId").GetString()!;
        NoError(await Step(service, ConsultSteps.AfterPlan, id: id, plan: Plan));

        var stats = Stats();
        stats.Steps.Select(step => (step.Step, step.Cons)).Should().Equal((ConsultSteps.BeforePlan, 1), (ConsultSteps.AfterPlan, 1));
        stats.Calls.Should().HaveCount(2).And.OnlyContain(call => call.ConsultationId == id);
        stats.Calls.Select(call => call.Turn).Should().Equal(2, 1);
    }

    [Fact]
    public async Task A_question_of_consask_is_counted_at_its_step_too()
    {
        var scripted = new ScriptedLauncher(_launcher, launch => Task.FromResult<ScriptedAnswer?>(launch.Request.Executable == "claude" ? ScriptedAnswer.Claude("Fix the count.") : null));
        var service = new QuestionConsultService(
            new PanelSettings
            {
                Rounds = new PanelConfig(),
                DataDir = _data,
                Providers = [],
                QuestionConsult = new QuestionConsultSettings
                {
                    Enabled = true,
                    Rows = [new("sonnet", "claude", "claude", "sonnet", string.Empty, string.Empty, string.Empty, "question-opinion", Enabled: true)],
                    QuestionsPerSession = 10,
                    RowBudget = TimeSpan.FromSeconds(30),
                },
            },
            scripted, new ReviewerExecutor(scripted), new ContextAssembler(scripted), new RolePrompts(_data), new UsageLedger(_data),
            VaultKeys.None("no vault in tests"), Logger.None, _ => null, Noticing.None)
        {
            PlaceOf = _ => (ConsultSteps.Code, "a-model"),
        };

        await service.AskAsync(_repo, "Which of the two?", "I tried both.", string.Empty, string.Empty, (_, _, _, _) => "s-owes", TestContext.Current.CancellationToken);

        var stats = Stats();
        stats.Steps.Should().ContainSingle().Which.Should().Be(new ConsultStepCount(ConsultSteps.Code, 0, 0, 0, 0, 0, 1, 0));
        var call = stats.Calls.Should().ContainSingle().Which;
        (call.Tool, call.ConsultationId).Should().Be((ConsultCallRow.ConsAsk, string.Empty));
        call.Consultants.Should().ContainSingle().Which.Should().Match<ConsultCallConsultant>(one => one.Outcome == CallOutcomes.Answered && one.Advice.Contains("Fix the count"));
    }

    [Fact]
    public void What_an_older_version_wrote_is_one_call_before_the_steps_were_kept()
    {
        Sql("""
            INSERT INTO consultations (id, caller, caller_kind, repo_path, branch, vendor, model, status, started_utc, advice, failure_kind) VALUES
                ('o1', 'x', 'claude', '/repo/garden', 'old', 'codex', 'm1', 'open', '2026-12-30T10:00:00Z', 'Do this.', ''),
                ('o2', 'x', 'claude', '/repo/garden', 'old', 'gemini', 'm2', 'failed', '2026-12-30T10:00:00Z', '', 'quota'),
                ('o3', 'x', 'claude', '/repo/garden', 'old', 'codex', 'm1', 'asking', '2026-12-30T11:00:00Z', '', '');
            INSERT INTO question_consults (id, caller_kind, repo_path, branch, question, status, started_utc) VALUES
                ('q1', 'claude', '/repo/garden', 'old', 'Which?', 'complete', '2026-12-30T12:00:00Z');
            INSERT INTO question_consult_rows (consult_id, row_id, vendor, model, status) VALUES ('q1', 'r1', 'codex', 'm1', 'answered');
            """);

        var stats = Stats();

        stats.Steps.Should().ContainSingle().Which.Should().Be(new ConsultStepCount(ConsultSteps.BeforeVersion, 1, 0, 0, 1, 0, 1, 0));
        stats.Calls.Should().HaveCount(2);
        stats.Consultants.Single(one => one.Consultant == "gemini").FailedWhy.Should().Equal(new ConsultWhy("quota", 1));
        stats.Works.Single().Cells.Single().Duty.Should().BeEmpty("coai does not know whether anything was owed then");
    }

    [Fact]
    public void A_chosen_work_and_step_choose_the_calls_and_never_the_counts()
    {
        InTheDatabase(db =>
        {
            ConsultCallsTable.Record(db, Call("1", ConsultSteps.BeforePlan, "one", "2027-01-01T10:00:00Z", Model("a", CallOutcomes.Answered, advice: new string('x', 9000)), Model("b", CallOutcomes.TimedOut, "time limit")));
            ConsultCallsTable.Record(db, Call("2", ConsultSteps.AfterPlan, "one", "2027-01-01T11:00:00Z", Model("a", CallOutcomes.Answered)));
            ConsultCallsTable.Record(db, Call("3", ConsultSteps.BeforePlan, "two", "2027-01-01T12:00:00Z", Model("a", CallOutcomes.Refused, "quota")));
        });
        var key = ConsultWork.KeyOf("/repo/garden", "one");
        static IEnumerable<string> Ids(ConsultStats stats) => stats.Calls.Select(call => call.Id);

        var whole = Stats();
        Ids(whole).Should().Equal("3", "2", "1");
        whole.Calls[2].Consultants[0].Advice.Should().HaveLength(4000);
        whole.Works.Select(work => work.Branch).Should().Equal("two", "one");
        whole.Works[1].Key.Should().Be(key);
        (whole.WorksTotal, whole.CallsTotal).Should().Be((2, 3));

        foreach (var (stats, ids) in new[] { (Stats(key), new[] { "2", "1" }), (Stats(key, ConsultSteps.BeforePlan), ["1"]), (Stats(step: ConsultSteps.BeforePlan), ["3", "1"]), (Stats("0123456789abcdef"), []) })
        {
            Ids(stats).Should().Equal(ids);
            stats.CallsTotal.Should().Be(ids.Length);
            stats.Steps.Should().Equal(whole.Steps);
            stats.Consultants.Should().BeEquivalentTo(whole.Consultants);
        }

        Stats(key, ConsultSteps.BeforePlan).Calls[0].Consultants[0].Advice.Should().HaveLength(9000);
        Ids(Stats(since: "2027-01-01T11:30:00Z")).Should().Equal("3");
    }

    /// <summary>Through the program itself: the names the page reads, the duty from the session's own file, a work that asked nobody, and a flag without its value.</summary>
    [Fact]
    public void The_program_prints_it_with_the_duty_of_each_work()
    {
        Given(duties: [Had(ConsultSteps.BeforePlan)]);
        Sessions.Save(Session with { State = Session.State with { Branch = "quiet", SessionId = "s-quiet" }, Duties = [] });
        InTheDatabase(db => ConsultCallsTable.Record(
            db, Call("1", ConsultSteps.BeforePlan, Branch, "2027-01-01T10:00:00Z", Model("a", CallOutcomes.Answered, advice: "Not password=" + "made-up-and-long.")) with { RepoPath = Session.State.RepoPath, Problem = "Is password=" + "made-up-and-long right?" }));

        var (code, text, _) = OneShotProcess.Run(_data, "--log", "--paged", "--limit", "1", "--since", "2027-01-01T00:00:00Z");

        code.Should().Be(0);
        var stats = JsonDocument.Parse(text).RootElement.GetProperty("consultStats");
        stats.EnumerateObject().Select(one => one.Name).Should().Equal("steps", "works", "worksTotal", "consultants", "calls", "callsTotal");
        stats.GetProperty("worksTotal").GetInt32().Should().Be(2);
        DutiesOf(Branch).Should().Contain((ConsultSteps.BeforePlan, "answered")).And.Contain((ConsultSteps.AfterPlan, "not_yet"));
        DutiesOf("quiet").Should().Contain((ConsultSteps.BeforePlan, "not_yet"), "a work that asked nobody is what the page is for");
        stats.GetProperty("calls")[0].GetProperty("problem").GetString().Should().StartWith("Is password=").And.NotContain("made-up");
        stats.GetProperty("calls")[0].GetProperty("consultants")[0].GetProperty("advice").GetString().Should().StartWith("Not password=").And.NotContain("made-up");
        stats.GetProperty("calls")[0].GetProperty("consultants")[0].TryGetProperty("costUsd", out _).Should().BeFalse("no price is not a price of nothing");

        OneShotProcess.Run(_data, "--log", "--paged", "--since", "2027-01-01T00:00:00Z", "--calls-work").Code.Should().Be(65);

        IEnumerable<(string?, string?)> DutiesOf(string branch) => stats.GetProperty("works").EnumerateArray()
            .Single(work => work.GetProperty("key").GetString() == ConsultWork.KeyOf(Session.State.RepoPath, branch))
            .GetProperty("cells").EnumerateArray().Select(cell => (cell.GetProperty("step").GetString(), cell.GetProperty("duty").GetString()));
    }
}
