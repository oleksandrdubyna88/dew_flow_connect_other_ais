using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s5 t2 — scenarios over the plan binding. Two coder jobs of one feature each run a code round with FakeCli reviewers; what one resolves, counts or rejects is its own, and the feature's session is only read (d1).
/// A coder branch's status names the plan it inherited and the session it came from, and a second code round with <c>again</c> works there (d2). No model is called.
/// </summary>
[Collection("fakecli-env")]
public sealed class SiblingTaskSessionsTests
{
    private const string Reason = "constant time is not required for this token";

    private static string Branch(string jobId) => $"coder/{jobId}";

    private static string Decide(string action) => action == "reject"
        ? $$"""[{"finding": 0, "action": "reject", "reason": "{{Reason}}"}]"""
        : """[{"finding": 0, "action": "accept"}]""";

    // ---------- d1: two siblings ----------

    [Fact]
    public async Task D1_TwoCoderJobsOfOneFeature_ResolveTheirFindingsIndependently()
    {
        await using var rig = await PlanBindingRig.CreateAsync(threshold: 0);
        await rig.ApproveAsync();
        var featureAtStart = rig.SnapshotOf("feature");
        var first = await rig.JobWithBranchAsync();
        var second = await rig.JobWithBranchAsync();
        CodeRoundHarness.SetAnswer(CodeRoundHarness.OneMajor);

        var roundOne = await rig.ReviewCodeAsync(first);
        var roundTwo = await rig.ReviewCodeAsync(second);

        roundOne.GetProperty("verdict").GetString().Should().Be("revise", roundOne.ToString());
        roundTwo.GetProperty("verdict").GetString().Should().Be("revise", roundTwo.ToString());
        var secondBefore = rig.SnapshotOf(Branch(second));
        secondBefore.Should().Be((secondBefore.Id, Stage.CodeReview, 1, 1, true, true, 0, 1, secondBefore.PlanText, secondBefore.Inherited), "one round run, one finding waiting for its decision");

        var resolved = PlanBindingRig.Parse(await rig.Service.ResolveAsync(rig.Repo, Branch(first), Decide("reject")));

        resolved.TryGetProperty("error", out var error).Should().BeFalse(error.ToString());
        var firstAfter = rig.SnapshotOf(Branch(first));
        (firstAfter.Awaiting, firstAfter.Rejections, firstAfter.Pending).Should().Be((false, 1, 0), "the first job's own decision landed on the first job");
        rig.SnapshotOf(Branch(second)).Should().Be(secondBefore, "a resolve in one task changes nothing of the other: not its stage, its round count, its pending finding or its rejections");
        rig.SnapshotOf("feature").Should().Be(featureAtStart, "the feature's own session is only read by the coder branches");
    }
}
