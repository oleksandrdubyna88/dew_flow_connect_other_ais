using System.Text.Json;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-M11 of epoch 3 E5 s4: what the main AI accepted is read from the rejections that the session kept for THIS round, by a fingerprint of the finding as the session holds it — not by title against every rejection that the session ever kept, and not by a title that the
/// redaction pass or the cut may have changed.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    private static string LongTitle => new('x', 600);

    private static string Reviewers(params (string Title, string Why, int Line)[] findings) =>
        JsonSerializer.Serialize(new { findings = findings.Select(f => new { severity = "major", category = "reliability", file = "app.cs", line = f.Line, title = f.Title, why = f.Why, fix = "fix it" }) });

    [Fact]
    public async Task M11_ARejectInRound1_RaisedAgainWithTheSameTitleInRound2_AndAcceptedByTheMain_IsReadAsAccepted()
    {
        await PendingRoundAsync();
        var self = SelfWith(new ControlledJobs(_store));
        await _service.ResolveAsync(Repo, Branch, RejectBoth());
        Script(TwoMajorsOnceMore);

        var first = await StepAfter(self, 5);

        var next = first.Should().BeOfType<SelfStep.Closed>().Which.Next.Should().BeOfType<TaskGateNext.NextRound>().Subject;
        next.Answer.Round.Should().Be(2);
        next.Answer.Findings.Select(f => f.Title).Should().Equal("the retry is missing", "the timeout is missing");
        _store.Write(PendingResolutionOf.From(next.Answer, Task, JobId, Scope, _clock.GetUtcNow())).Should().BeEmpty();
        await _service.ResolveAsync(Repo, Branch, Decisions(next.Answer));

        var second = await StepAfter(self, 5);

        var closed = second.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main");
        closed.Record.Round.Should().Be(2);
        closed.Next.Should().BeOfType<TaskGateNext.FindingsAccepted>("the main AI accepted f1 in round 2: the reject of the same title in round 1 is not its decision").Which.Accepted.Select(f => f.Id).Should().Equal("f1");
        closed.Record.Decisions.Select(d => (d.Id, d.Decision)).Should().Equal(("f1", "accept"), ("f2", "reject"));
        closed.Record.Decisions[1].Reason.Should().Be("the caller sets the timeout");
    }

    [Fact]
    public async Task M11_ALongTitle_AndATitleTheRedactionPassChanges_StillMatch_TheMainAiRejectedBoth_SoTheNextRoundIsAskedFor()
    {
        var redacted = "hardcoded password=hunter2secretvalue in the config";
        Script(Reviewers((LongTitle, "the first claim is long", 10), (redacted, "the second claim holds a value that the pass hides", 20)));
        var round = await _gate.RunRoundAsync(Request(), Ct);
        round.Findings.Should().HaveCount(2);
        _store.Write(PendingResolutionOf.From(round, Task, JobId, Scope, _clock.GetUtcNow())).Should().BeEmpty();
        var kept = _store.Read(Task)!.Findings;
        kept[0].Title.Should().NotBe(round.Findings[0].Title, "the pending file cuts a title at 500 characters");
        kept[1].Title.Should().NotBe(round.Findings[1].Title, "the pending file hides a value that looks like a secret");
        await _service.ResolveAsync(Repo, Branch, RejectBoth());
        var self = SelfWith(new ControlledJobs(_store));
        Script(Reviewers((LongTitle, "an argument that is nothing like the first one at all", 10), (redacted, "another argument, as far from the first as one can write", 20)));

        var step = await StepAfter(self, 5);

        var closed = step.Should().BeOfType<SelfStep.Closed>().Subject;
        closed.Record.By.Should().Be("main");
        closed.Next.Should().BeOfType<TaskGateNext.NextRound>("the main AI rejected both findings: none is accepted");
        closed.Record.Decisions.Select(d => d.Decision).Should().Equal("reject", "reject");
    }
}
