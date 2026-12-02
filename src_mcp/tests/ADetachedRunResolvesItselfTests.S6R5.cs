using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// S6-R5 of epoch 3 E5 s6 (a defect that the acceptance found; the lead decided it is a bug fix and not a plan change): a code round with NO finding is resolved at once by the run, with an empty list of decisions — no grace, no resolver job, no <c>good_enough</c>, no notice. Before the fix the
/// session still awaited its resolve, the run waited the 60 seconds of the grace for a main AI that was not there, started the resolver three times for a round with nothing to decide and recorded <c>good_enough</c> with the notice "the resolver gave no valid answer".
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    /// <summary>The round of the coder branch with NO finding, and its pending resolution on the disk at the time of the clock.</summary>
    private async Task<TaskGateAnswer> CleanPendingRoundAsync()
    {
        Script(Clean);
        var answer = await _gate.RunRoundAsync(Request(), Ct);
        answer.Refused.Should().BeFalse(answer.Sentence);
        answer.Findings.Should().BeEmpty();
        answer.ResolveAwaited.Should().BeTrue("the session of the gate awaits a resolve even for a round with no finding: that is the defect's whole cause");
        _store.Write(PendingResolutionOf.From(answer, Task, JobId, Scope, _clock.GetUtcNow())).Should().BeEmpty();

        return answer;
    }

    [Fact]
    public async Task S6R5_ACleanRound_IsResolvedAtOnce_ByTheRun_WithNoDecision_NoResolverJob_AndNoNotice()
    {
        await CleanPendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);

        var step = await self.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>("no grace is waited for: a round with nothing to decide is resolved at the first look").Subject;
        closed.Record.By.Should().Be(ResolvedBy.Resolver, "the closest of the three words the spec allows (main, resolver, good_enough): the run resolved it, and the record has no decision");
        closed.Record.Decisions.Should().BeEmpty();
        closed.Record.Open.Should().BeEmpty("nothing was left open");
        closed.Next.Should().BeOfType<TaskGateNext.Advanced>("the stage advanced: the task goes on as a clean round");
        closed.Problem.Should().BeEmpty();
        jobs.Asked.Should().Be(0, "no resolver job is started, so nothing is paid for");
        Good().Should().BeEmpty("no work-task-good-enough notice");
        _notices.Should().BeEmpty("no notice of any kind");
        Session().State.AwaitingResolve.Should().BeFalse("the gate took the resolve");
        _store.Read(Task).Should().BeNull("the pending file is gone");
        _store.Resolved().Resolved.Should().ContainSingle(record => record.Task == Task && record.By == ResolvedBy.Resolver && record.Decisions.Count == 0 && record.Open.Count == 0);
    }

    [Fact]
    public async Task S6R5_ACleanRound_ThatTheMainAiResolvedFirst_IsNotResolvedAgain_AndMakesNoResolverJob()
    {
        await CleanPendingRoundAsync();
        await _service.ResolveAsync(Repo, Branch, "[]");
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);

        var step = await self.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be(ResolvedBy.Main, "the session shows the round resolved before the run looked: the first valid write wins");
        jobs.Asked.Should().Be(0);
        Good().Should().BeEmpty();
    }

    [Fact]
    public async Task S6R5_ARoundWithFindings_StillWaitsForTheGrace_AndAsksTheResolver()
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);

        (await self.StepAsync(Task, Ct)).Should().BeOfType<SelfStep.Waiting>("a round WITH findings keeps the grace: a main AI that is there can still be first");
        jobs.Asked.Should().Be(0);
        await StepAfter(self, 60);
        jobs.Asked.Should().Be(1);
    }
}
