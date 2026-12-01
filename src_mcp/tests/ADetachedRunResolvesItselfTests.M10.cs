using CoaiMcp.Core.Notices;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-M10 of epoch 3 E5 s4: the run asks the session which ROUND of the pending file it is at and what the session KEPT for it — never only "does a round await a resolve", and never "who resolved" by its own mark. The three scenarios of the finding, with the real gate:
/// the main AI resolves after the answer of the resolver was read (the gate refuses the resolve of the run), the same inside the cancel of the good-enough close, and a pending file of round 1 while the session is at round 2.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    private const string TwoMajorsOnceMore = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 10, "title": "the retry is missing", "why": "no attempt is made again when the first call of the network fails, so one bad moment is a lost job", "fix": "retry once"},
          {"severity": "major", "category": "reliability", "file": "app.cs", "line": 20, "title": "the timeout is missing", "why": "a socket that never answers holds the thread for ever; nothing frees it before the process ends", "fix": "add a timeout"}
        ]}
        """;

    private async Task<TaskGateAnswer> SecondRoundAsync()
    {
        Script(TwoMajorsOnceMore);
        var again = await _gate.RunRoundAsync(Request(), Ct);
        again.Refused.Should().BeFalse(again.Sentence);
        again.Round.Should().Be(2);
        again.Verdict.Should().Be("revise");

        return again;
    }

    [Fact]
    public async Task M10_TheMainAiResolvesAfterTheResolversAnswerWasRead_TheRecordSaysMain_TheResolversDecisionsAreInNoRecord_AndTheAcceptedFindingIsNamed()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        Seconds(60);
        await self.StepAsync(Task, Ct);
        jobs.Started.Should().ContainSingle();
        jobs.Answer(jobs.Last, Decisions(("f1", "reject"), ("f2", "reject")));
        // the run looks at the answer twice (the attempts, then the apply): at the second look the main AI resolves — it accepts f1
        jobs.OnRead = (_, reads) =>
        {
            if (reads == 2)
            {
                _service.ResolveAsync(Repo, Branch, Decisions(round)).GetAwaiter().GetResult();
            }
        };
        var rejectionsOfTheMain = new[] { "the caller sets the timeout" };

        var step = await StepAfter(self, 5);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main", "the gate took the resolve of the main AI first and refused the resolver's");
        closed.Record.Decisions.Select(d => d.Reason).Should().NotContain(r => r.StartsWith("the reason for", StringComparison.Ordinal), "the resolver's decisions are in no record");
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>().Which.Accepted.Select(f => f.Id).Should().Equal("f1");
        Session().State.Rejections.Select(r => r.Reason).Should().Equal(rejectionsOfTheMain, "the two rejects of the resolver were not applied");
    }

    [Fact]
    public async Task M10_TheMainAiResolvesInsideTheCancelOfTheGoodEnoughClose_TheRecordSaysMain_NoGoodEnoughRecordAndNoNotice()
    {
        var round = await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        await StepAfter(self, 60);
        jobs.Started.Should().ContainSingle();
        // the clock ends with a resolver job still live; in the cancel of that job the main AI resolves and accepts f1
        jobs.OnCancel = _ => _service.ResolveAsync(Repo, Branch, Decisions(round)).GetAwaiter().GetResult();

        var step = await StepAfter(self, 600);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main");
        closed.Record.Open.Should().BeEmpty("no finding of this round was left open: the main AI decided them");
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>().Which.Accepted.Select(f => f.Id).Should().Equal("f1");
        Good().Should().BeEmpty("nobody was left to say that nobody resolved the round");
        Session().State.Rejections.Should().ContainSingle().Which.Reason.Should().Be("the caller sets the timeout");
    }

    [Fact]
    public async Task M10_APendingFileOfRound1_WhileTheSessionIsAtRound2_AppliesNothing_AndIsClosedMain()
    {
        await PendingRoundAsync();
        await _service.ResolveAsync(Repo, Branch, RejectBoth());
        await SecondRoundAsync();
        var rejections = Session().State.Rejections.Select(r => r.Reason).ToList();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);

        var step = await StepAfter(self, 60);

        var closed = step.Should().BeOfType<SelfStep.Closed>("the pending file is the round 1's, and the session is at round 2").Subject;
        closed.Record.By.Should().Be("main");
        closed.Record.Round.Should().Be(1);
        closed.Next.Should().BeOfType<TaskGateNext.NotApplied>();
        jobs.Started.Should().BeEmpty("no resolver is asked about a round that is over");
        Session().State.AwaitingResolve.Should().BeTrue("round 2 still awaits its own resolve");
        Session().State.Rejections.Select(r => r.Reason).Should().Equal(rejections, "nothing was applied to the findings of round 2");
        Good().Should().BeEmpty();
    }

    private static string RejectBoth() =>
        System.Text.Json.JsonSerializer.Serialize(new[] { new { finding = 0, action = "reject", reason = "the caller retries" }, new { finding = 1, action = "reject", reason = "the caller sets the timeout" } });
}
