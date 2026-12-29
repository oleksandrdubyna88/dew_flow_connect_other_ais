using System.Text.Json;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The client’s two E4.3 duties against a scripted agent in a real second process (S3.4, S3.9 and S3.13 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>): the model found in the session’s own announcement, and <c>/usage</c> asked once, bounded,
/// after an answer — whose hang or failure never reaches the turn’s end.
/// </summary>
public sealed class AcpClientUsageTests
{
    private const string UsageText = "Context: 20004 / 262144 tokens (8%) Session total: 19,973 input, 31 output";

    private static AcpClient ClientFor(FakeAcpAgent agent, TimeSpan? usageBound = null, TimeProvider? clock = null) =>
        new(agent.Profile(), new FolderReadBoundary(agent.Cwd, KimiAcpProfile.Exclusions), usageBound ?? AcpClient.DefaultUsageBound, UnsupervisedTree.Instance, clock);

    /// <summary>
    /// The bound is the CLOCK's: the test waits for both timers (the turn's 30 s deadline and the 1 s usage bound, armed once the answer is in)
    /// and moves the clock exactly the bound. The wall-time bound this test used to carry (<c>asked.Elapsed &lt; 10 s</c>) is replaced by the
    /// clock-side proof: the turn ended when the clock had moved the usage bound and no further, so the turn's own deadline was never reached.
    /// </summary>
    [Fact]
    public async Task AUsagePromptThatNeverAnswers_IsGivenUpOnAtItsBound_AndTheAnswerStands()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("OK")], ""","usageHang":true""");
        var clock = new ManualClock(ClockedAcpTurn.Start);
        var bound = TimeSpan.FromSeconds(1);

        var outcome = await ClockedAcpTurn.DrivenAsync(ClientFor(agent, bound, clock), agent.Ask(), ClockedAcpTurn.AdvanceOnceArmed(clock, 2, bound), clock, expectedTimers: 2);

        outcome.End.Should().Be(AcpEnd.Answered, "the answer was given before /usage was asked: " + outcome.Reason);
        outcome.Answer.Should().Be("OK");
        outcome.Tokens.Should().Be(AcpTokens.Unknown);
        (clock.GetUtcNow() - ClockedAcpTurn.Start).Should().Be(bound, "the turn ended when the clock had moved the usage bound, not the turn's 30 seconds");
        AcpClientTests.Gone(outcome.AgentPid).Should().BeTrue("the agent is ended on the way out, on the system clock, with nobody advancing anything");
    }

    [Fact]
    public async Task ARequestTheProfileRefuses_NeverStartsTheAgent()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("x")]);
        var client = new AcpClient(agent.Profile(agentRefusal: "this request is not coai’s"), new FolderReadBoundary(agent.Cwd, []));

        var outcome = await client.AskAsync(agent.Ask(), TestContext.Current.CancellationToken);

        outcome.End.Should().Be(AcpEnd.NotStarted);
        outcome.Reason.Should().Be("this request is not coai’s");
        File.Exists(agent.Log).Should().BeFalse();
    }
}
