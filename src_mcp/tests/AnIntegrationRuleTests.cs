using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s3 t4, DoD d1 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t4-integrator/task.yaml</c>; plan gate F0): <see cref="IntegrationRule"/> is pure. From the check id of the candidate, a green record for that id or none, the tree of the candidate and the tree that the task's last resolved code
/// round read, it answers the steps — checks or not, a code round again or not. The compare for the code round is of two tree ids, the whole tree; a record for the same tree under another check id does not stand.
/// </summary>
public sealed class AnIntegrationRuleTests
{
    private static readonly string Id = new('1', 64);

    private static readonly string OtherId = new('2', 64);

    private static readonly string TreeC = new('c', 40);

    // ---------- F0: a record that is not for this id, and the compare of the whole tree ----------

    [Fact]
    public void D1_F0_ARecordForTheSameTreeUnderAnotherCheckId_DoesNotStand()
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(OtherId, TreeC), TreeC, TreeC);

        steps.RunChecks.Should().BeTrue("the checks of that record were other checks");
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("cccccccccccccccccccccccccccccccccccccccc", false)]
    [InlineData("CCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCCC", true)]
    [InlineData("cccccccccccccccccccccccccccccccccccccccd", true)]
    public void D1_TheCompareForTheCodeRound_IsOfTwoTreeIds_TheWholeTree_ExactlyAndNothingKnownIsADifference(string read, bool again)
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(Id, TreeC), TreeC, read);

        steps.CodeRoundAgain.Should().Be(again, "a tree the round did not read gets a round of its own; there is no 'close enough' and no file list");
    }
}
