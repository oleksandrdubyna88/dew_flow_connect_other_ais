using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-S24 of epoch 3 E5 s4 (t5), the part that is E5's now: the answer of the notice write is kept (a notice that was not written is said in the step, not dropped), and the detail of the good_enough notice names the findings by severity — blocking first, then major — so
/// that the cut at 4,096 characters never takes a blocking finding at the end of a long list.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    [Fact]
    public async Task S24_ANoticeThatCouldNotBeWritten_IsSaidInTheStep()
    {
        await PendingRoundAsync();
        var self = new SelfResolution(_runJobId, Repo, _store, _gate, new ControlledJobs(_store), _ => false, _clock, ResolutionSettings.Default, _ => Request());
        Seconds(60);
        await self.StepAsync(Task, Ct);
        Seconds(700);

        var step = await self.StepAsync(Task, Ct);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("good_enough");
        (closed.GetType().GetProperty("Problem")?.GetValue(closed) as string ?? string.Empty).Should().Contain("notice", "the person was not told: the step says so");
    }

    [Fact]
    public void S24_TheDetailOfTheGoodEnoughNotice_NamesTheBlockingFindingsFirst_SoTheCutKeepsThem()
    {
        var open = new List<PendingFinding>();
        for (var i = 1; i <= 60; i++)
        {
            open.Add(new PendingFinding($"f{i}", "minor", $"a minor remark number {i} {new string('m', 100)}"));
        }

        open.Add(new PendingFinding("f61", "major", "a major finding at the end of a long list"));
        open.Add(new PendingFinding("f62", "blocking", "a blocking finding at the very end"));

        var notice = WorkNotices.GoodEnough("r20261201090000-1a2b3c4d", Task, open, string.Empty, DateTime.UtcNow);

        var written = Redaction.SafeText(notice.Detail!, Redaction.DetailLimit);
        written.Should().Contain("a blocking finding at the very end").And.Contain("a major finding at the end of a long list");
        written.IndexOf("a blocking finding", StringComparison.Ordinal).Should().BeLessThan(written.IndexOf("a major finding", StringComparison.Ordinal));
    }
}
