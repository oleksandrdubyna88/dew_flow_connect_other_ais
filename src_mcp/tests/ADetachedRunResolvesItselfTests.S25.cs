using CoaiMcp.Core.Notices;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-S25 of epoch 3 E5 s4 (the part that follows the owner's rule "in auto mode, failures and important facts become notifications"): when the resolver REJECTS a finding that gates (blocking or major), the person gets one work notice for the task that names the task, the finding
/// id and title, and says that the resolver rejected it. A reject of a minor finding, an accept, and a round that the main AI resolved write none.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    private const string RejectedCode = "work-resolver-rejected-gating";

    private IReadOnlyList<ServerNotice> RejectedByResolver() => [.. _notices.Where(notice => notice.Code == RejectedCode)];

    private async Task<SelfStep> ResolverAnswersAsync(string output)
    {
        await PendingRoundAsync();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        Seconds(60);
        await self.StepAsync(Task, Ct);
        jobs.Answer(jobs.Last, output);

        return await StepAfter(self, 5);
    }

    [Fact]
    public async Task S25_AResolverThatRejectsAGatingFinding_WritesOneNotice_ThatNamesTheTask_TheFinding_AndTheRejection()
    {
        var step = await ResolverAnswersAsync(Valid());

        step.Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("resolver");
        var notice = RejectedByResolver().Should().ContainSingle("one notice for the task").Subject;
        notice.Subject.Should().Be($"{_runJobId}/{Task}");
        notice.Title.Should().Contain(Task);
        notice.Detail.Should().Contain("f2").And.Contain("the timeout is missing").And.Contain("resolver").And.Contain("reject");
        notice.Detail.Should().NotContain("the retry is missing", "f1 was accepted: it is not named");
        Good().Should().BeEmpty();
    }

    [Fact]
    public async Task S25_AResolverThatRejectsBoth_NamesBothInTheOneNotice()
    {
        await ResolverAnswersAsync(Decisions(("f1", "reject"), ("f2", "reject")));

        var notice = RejectedByResolver().Should().ContainSingle().Subject;
        notice.Detail.Should().Contain("f1").And.Contain("the retry is missing").And.Contain("f2").And.Contain("the timeout is missing");
    }

    [Fact]
    public async Task S25_AResolverThatAcceptsEverything_WritesNoNotice()
    {
        await ResolverAnswersAsync(Decisions(("f1", "accept"), ("f2", "accept")));

        RejectedByResolver().Should().BeEmpty();
    }

    [Fact]
    public async Task S25_AResolverThatRejectsOnlyAMinorFinding_WritesNoNotice_AndAMainAiThatRejectsWritesNone()
    {
        await PendingRoundAsync();
        _store.Update(Task, current => current with { Findings = [.. current.Findings.Select(f => f with { Severity = "minor" })] }).Should().BeTrue();
        var jobs = new ControlledJobs(_store);
        var self = SelfWith(jobs);
        Seconds(60);
        await self.StepAsync(Task, Ct);
        jobs.Answer(jobs.Last, Decisions(("f1", "reject"), ("f2", "reject")));

        (await StepAfter(self, 5)).Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("resolver");

        RejectedByResolver().Should().BeEmpty("a minor finding does not gate");
    }

    [Fact]
    public async Task S25_ARoundTheMainAiResolved_WritesNoResolverNotice()
    {
        await PendingRoundAsync();
        var self = SelfWith(new ControlledJobs(_store));
        await _service.ResolveAsync(Repo, Branch, RejectBoth());

        (await StepAfter(self, 5)).Should().BeOfType<SelfStep.Closed>().Which.Record.By.Should().Be("main");

        RejectedByResolver().Should().BeEmpty();
    }
}
