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

    private static readonly string TreeR = new('d', 40);

    // ---------- the four cases ----------

    [Fact]
    public void D1_ARecordForTheId_AndTheSameTreeAsTheCodeRound_NeedsNoChecksAndNoRound()
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(Id, TreeC), TreeC, TreeC);

        steps.Should().Be(new IntegrationSteps(RunChecks: false, CodeRoundAgain: false));
    }

    [Fact]
    public void D1_ARecordForTheId_AndAnotherTree_NeedsNoChecks_ButACodeRoundAgain()
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(Id, TreeC), TreeC, TreeR);

        steps.Should().Be(new IntegrationSteps(RunChecks: false, CodeRoundAgain: true));
    }

    [Fact]
    public void D1_NoRecord_AndTheSameTree_NeedsChecks_ButNoCodeRound()
    {
        var steps = IntegrationRule.Decide(Id, null, TreeC, TreeC);

        steps.Should().Be(new IntegrationSteps(RunChecks: true, CodeRoundAgain: false));
    }

    [Fact]
    public void D1_NoRecord_AndAnotherTree_NeedsChecks_AndACodeRoundAgain()
    {
        var steps = IntegrationRule.Decide(Id, null, TreeC, TreeR);

        steps.Should().Be(new IntegrationSteps(RunChecks: true, CodeRoundAgain: true));
    }

    // ---------- F0: a record that is not for this id, and the compare of the whole tree ----------

    [Fact]
    public void D1_F0_ARecordForTheSameTreeUnderAnotherCheckId_DoesNotStand()
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(OtherId, TreeC), TreeC, TreeC);

        steps.RunChecks.Should().BeTrue("the checks of that record were other checks");
    }

    [Fact]
    public void D1_ARecordThatNamesTheRightIdButAnotherTree_DoesNotStand()
    {
        var steps = IntegrationRule.Decide(Id, new GreenClaim(Id, TreeR), TreeC, TreeC);

        steps.RunChecks.Should().BeTrue("the claim is inconsistent with the candidate's own tree");
    }

    [Fact]
    public void D1_ACandidateWithNoCheckId_HasNoRecordThatCouldStand_ForNotConfiguredIsNeverGreen()
    {
        IntegrationRule.Decide(null, new GreenClaim(Id, TreeC), TreeC, TreeC).RunChecks.Should().BeTrue();
        IntegrationRule.Decide(string.Empty, new GreenClaim(string.Empty, TreeC), TreeC, TreeC).RunChecks.Should().BeTrue();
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

    [Fact]
    public void D1_TheRule_IsPure_TheSameInputsGiveTheSameAnswer()
    {
        var record = new GreenClaim(Id, TreeC);

        Enumerable.Range(0, 5).Select(_ => IntegrationRule.Decide(Id, record, TreeC, TreeR)).Distinct().Should().ContainSingle();
    }
}
