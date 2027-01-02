using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Server.ManualTests;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Issue #1266 meets issue #1264, through the service and a real repository: a round of manual tests is shown to the person only after other models were asked about it.</summary>
[Collection("fakecli-env")]
public sealed class ANewRoundOfManualTestsOwesItsConsultationTests : MandatoryConsScenarioBase
{
    private const string Tests = """
        {"language":"en","title":"The total","problem":"There was no total.","issue":"https://example.org/made/up/issues/7",
         "build":{"where":"the shop window","verify":"version 1.2.3"},"tests":[{"id":"total"}]}
        """;

    private async Task<string> HeadAsync() =>
        (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", "HEAD"], _repo), TestContext.Current.CancellationToken)).StdOut.Trim();

    /// <summary>A finished work with one check that only a person can do.</summary>
    private async Task AfterItsTestsRound(List<ConsultDuty>? duties = null)
    {
        await Git("commit", "-qam", "what the work changed");
        Given(fresh => fresh with { Stage = Stage.Done, PlanProceeded = true }, duties);
        Sessions.Save(Session with { Manual = new TestsRoundChecks(new PersonChecks([ManualWork.Check("total")], [], string.Empty), 1, await HeadAsync(), Settled: true) });
        new ManualRecords(_data, TimeProvider.System).OfSession(Session).Should().NotBeNull();
    }

    private async Task<JsonElement> ShowTests(PanelService service, string replace = "") => JsonDocument.Parse(await service.ShowManualTestsAsync(
        new ManualTestsPlace(_repo, Branch, string.Empty), string.Empty, Tests, string.Empty, replace, string.Empty, TestContext.Current.CancellationToken)).RootElement;

    [Fact]
    public async Task A_round_waits_for_its_consultation_the_same_round_again_does_not_and_a_new_one_owes_its_own()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["a"] = new("The step is clear.") });
        await AfterItsTestsRound();
        var prompts = new System.Collections.Concurrent.ConcurrentBag<string>();
        var service = Owing(Consultants("a"), new TurnLauncher(_launcher) { Consultant = (request, ct) => { prompts.Add(request.StdIn); return _launcher.RunAsync(request, ct); } });

        ErrorOf(await ShowTests(service)).Should().Contain("gate_manual was not had yet");
        ManualFiles.OfSession(_data, "s-owes").Should().ContainSingle().Which.Rounds.Should().BeEmpty("a refused round leaves nothing before the person");

        Settled(await Step(service, ConsultSteps.GateManual)).Should().BeTrue();
        prompts.Should().ContainSingle().Which.Should().Contain("The checks for the person").And.Contain("the total is there");
        ErrorOf(await ShowTests(service)).Should().BeEmpty();

        ErrorOf(await ShowTests(service)).Should().BeEmpty("the answer got lost: the same round is answered again");
        ErrorOf(await ShowTests(service, "a step was wrong")).Should().Contain("gate_manual was not had yet", "another text before the person is another round");
        Stats().Steps.Should().ContainSingle(step => step.Step == ConsultSteps.GateManual);
    }

    /// <summary>A later record of the same session counts its rounds from 1 again: the consultation over the first one's round 1 is not its own.</summary>
    [Fact]
    public async Task Later_work_of_the_session_does_not_inherit_the_consultation_of_the_earlier()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        await AfterItsTestsRound([Had(ConsultSteps.BeforePlan), Had(ConsultSteps.AfterPlan), Had(ConsultSteps.GateManual, 1)]);
        var service = Owing(Consultants("a"));
        ErrorOf(await ShowTests(service)).Should().BeEmpty("its own round was consulted on");

        var first = ManualFiles.OfSession(_data, "s-owes").Single().Record;
        ManualFiles.Write(_data, first with { Closed = "the next work begins", ClosedAt = DateTime.UtcNow });
        Sessions.Save(Session with { Manual = Session.Manual! with { Round = 2 } });
        new ManualRecords(_data, TimeProvider.System).OfSession(Session)!.Record.Id.Should().NotBe(first.Id);

        ErrorOf(await ShowTests(service)).Should().Contain("gate_manual was not had yet");
    }

    [Fact]
    public async Task A_switched_off_setting_and_an_older_session_show_it_at_once()
    {
        using var _ = CallingAs("CLAUDE_CODE_SESSION_ID");
        await AfterItsTestsRound();
        ErrorOf(await ShowTests(Owing(Consultants("a"), mandatory: false))).Should().BeEmpty();

        Sessions.Save(Session with { Duties = null });
        ErrorOf(await ShowTests(Owing(Consultants("a")), "a step was wrong")).Should().BeEmpty();
    }
}
