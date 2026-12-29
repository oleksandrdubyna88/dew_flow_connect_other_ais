using CoaiMcp;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What one poll means for the loop — every branch, without a server.
/// </summary>
/// <remarks>
/// <para>The loop these decide for is covered end to end by <see cref="RemoteShimScenarioTests"/>,
/// which runs the real binary in its own process. That is the right test for the wiring and the wrong
/// one for the branches: a separate process cannot be steered into "three dropped polls in a row" on
/// demand, and its lines are invisible to coverage anyway.</para>
/// <para>So the decision was extracted as a pure function — which the repository's complexity rule
/// wanted regardless — and this is it, exercised directly.</para>
/// </remarks>
public sealed class RemotePollDecisionTests
{
    private const string Server = "https://coai.example.com";

    private static RemotePoll Poll(RemoteState state, string raw = "queued", int position = 0) =>
        new(state, raw, position, "", "", "", 0, 0);

    private static AskRemote.PollAttempt Answered(RemotePoll poll) => new(poll, null, false);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ADroppedPollIsABlipAndTheReviewCarriesOn(int failuresSoFar) =>
        // A long poll held open across a proxy or a laptop's wifi drops for reasons that have nothing
        // to do with the review. Aborting on the first one abandoned reviews that were running
        // perfectly. Raised on the code round.
        AskRemote.Decide(new AskRemote.PollAttempt(null, null, Transient: true), failuresSoFar, Server)
            .Verdict.Should().Be(AskRemote.PollVerdict.KeepWaiting);
}
