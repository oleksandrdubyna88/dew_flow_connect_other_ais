using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The decisions of a review by issue that need no repository (issue #1295): what names a feature, when it is large enough, and what a later call over
/// other pull requests means. Each was the person's own rule, and each can be broken without anything else failing.
/// </summary>
public sealed class AFeatureIsNamedByItsIssueTests
{
    [Theory]
    [InlineData("1275", "issue:#1275")]
    [InlineData(" #1275 ", "issue:#1275")]
    [InlineData("issue:#1275", "issue:#1275")]
    [InlineData("abc-12", "issue:ABC-12")]
    [InlineData("./ABC-12", "")]
    [InlineData("todo/PLAN_x.md", "")]
    [InlineData("#0", "")]
    [InlineData("#12 34", "")]
    public void OneIssue_HasOneSpelling_AndAPathIsNotAnIssue(string written, string identity) =>
        FeatureIssue.IdentityOf(written).Should().Be(identity);

    [Theory]
    [InlineData(3, 3, 3, 0, true)]
    [InlineData(3, 3, 1, 3, true)]
    [InlineData(3, 3, 2, 2, false)]
    [InlineData(0, 3, 20, 2, false)]
    [InlineData(3, 0, 2, 50, false)]
    [InlineData(1, 0, 1, 0, true)]
    [InlineData(0, 0, 20, 50, false)]
    public void EitherNumberIsEnough_AndZeroTakesANumberOutOfTheQuestion(int minPrs, int minStories, int prs, int stories, bool reviewed) =>
        new FeatureSize(minPrs, minStories).IsReached(prs, stories).Should().Be(reviewed);

    [Fact]
    public void AStoryOfTwoPullRequests_IsOneStory() =>
        Pulls("""[{"pr":1,"commit":"aaaaaaa","title":"t","summary":"s","stories":["Save  it",7]},{"pr":"#2","commit":"bbbbbbb","title":"t","summary":"s","stories":["save it"]}]""")
            .Should().BeOfType<FeatureInput<FeatureEpics>.Accepted>().Which.Value.Stories.Should().Be(2);

    [Theory]
    [InlineData("""[{"commit":"aaaaaaa","title":"t","summary":"s","stories":[]}]""", "no pr")]
    [InlineData("""[{"pr":1,"title":"t","summary":"s","stories":[]}]""", "no commit")]
    [InlineData("""[{"pr":1,"commit":"--all","title":"t","summary":"s","stories":[]}]""", "no commit")]
    [InlineData("""[{"pr":1,"commit":"aaaaaaa","title":"t","summary":"s"}]""", "no stories array")]
    [InlineData("""[{"pr":1,"commit":"aaaaaaa","title":"t","summary":"s","stories":[""]}]""", "not a title")]
    [InlineData("""[{"pr":1,"commit":"aaaaaaa","title":"t","summary":"s","stories":[]},{"pr":"#1","commit":"bbbbbbb","title":"t","summary":"s","stories":[]}]""", "#1 is named 2 times")]
    public void WhatTheServerCannotCount_IsRefused(string epics, string reason) =>
        Pulls(epics).Should().BeOfType<FeatureInput<FeatureEpics>.Refused>().Which.Sentence.Should().Contain(reason);

    /// <summary>A plan's twenty epics are not the measure: a feature of twenty pull requests whose fix is one more could not have its second round.</summary>
    [Fact]
    public void AFeatureOfAHundredPullRequests_IsTaken_AndOneMoreIsRefused()
    {
        static string Named(int count) => $"[{string.Join(',', Enumerable.Range(1, count).Select(n =>
            $$"""{"pr":{{n}},"commit":"{{n:x8}}","title":"Part {{n}}","summary":"{{new string('s', 200)}}","stories":[]}"""))}]";

        Pulls(Named(100)).Should().BeOfType<FeatureInput<FeatureEpics>.Accepted>().Which.Value.Count.Should().Be(100);
        Pulls(Named(101)).Should().BeOfType<FeatureInput<FeatureEpics>.Refused>().Which.Sentence.Should().Contain("it has 101 entries");
    }

    private static FeatureInput<FeatureEpics> Pulls(string json) => FeatureInputs.ParsePulls(json);

    [Theory]
    [InlineData("a,b", "b,a", SecondRoundGround.None, false, FeatureMeaning.TheSame)]
    [InlineData("a,b", "a,b,c", SecondRoundGround.BlockingFinding, false, FeatureMeaning.TheFix)]
    [InlineData("a,b", "a,c", SecondRoundGround.BlockingFinding, false, FeatureMeaning.Another)]
    [InlineData("a,b", "a,b,c", SecondRoundGround.None, false, FeatureMeaning.Another)]
    [InlineData("a,b", "a,b", SecondRoundGround.None, true, FeatureMeaning.AFirstReview)]
    [InlineData("a,b", "a,b,c", SecondRoundGround.None, true, FeatureMeaning.AFirstReview)]
    public void WhatALaterCallMeans(string recorded, string asked, SecondRoundGround owed, bool nothingWasReviewed, FeatureMeaning meaning) =>
        FeatureBases.Means(FeatureCommitSet.Of(recorded.Split(',')), FeatureCommitSet.Of(asked.Split(',')), owed, nothingWasReviewed).Should().Be(meaning);
}
