using System.Collections.Immutable;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.Rounds;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The feature stage's second round runs only when it is needed (D23 of the feature-review plan, S3.4).
/// </summary>
/// <remarks>
/// <para>At most two rounds, and round 2 is admitted by the machine on exactly one of two grounds,
/// recorded on the state: round 1 had a reviewer failure (some or all), or round 1 carried a
/// <c>blocking</c> finding. A round 1 whose findings gate but none of them
/// blocking CLOSES the review on <c>resolve</c> — the accepted fixes land without a second review — and
/// <c>again</c> over the same base is then refused naming the grounds. A round 2 that still carries a
/// blocking finding or fails again ends as <c>good_enough</c> (or <c>not_reviewed</c> when nobody answered) with
/// nobody waited for; a third round is refused.</para>
/// </remarks>
public sealed class TheSecondFeatureRoundTests
{
    private const string Plan = "todo/PLAN_feature_review.md";

    /// <summary>A feature session with the shipped feature budget: two rounds, at most five open.</summary>
    private static SessionState Feature(int maxRounds = 2, int threshold = 5) =>
        new("s1", "/repo", SessionKey.FeatureBranch, PanelConfig.Uniform(maxRounds, threshold)) { Stage = Stage.FeatureReview, Feature = Plan };

    private static Finding F(Severity severity, string title) =>
        new(severity, Category.Reliability, "src/A.cs", 1, title, "why", "fix", ["codex"]);

    private static GateResult Gate(params Finding[] findings) =>
        GateRule.Evaluate([.. findings], [], _ => 5);

    private static GateResult OneMajor() => Gate(F(Severity.Major, "a major"));

    private static GateResult OneBlocking() => Gate(F(Severity.Blocking, "a broken contract"));

    private static readonly ReviewerSummary Both = ReviewerSummary.AllAnswered(2);

    private static readonly ReviewerSummary OneOfTwoFailed = new(2, 1, ["gemini/FeatureReview: exit 1"]);

    private static readonly ReviewerSummary Nobody = new(2, 0, ["codex/FeatureReview: 429", "gemini/FeatureReview: 429"]);

    private static SessionState Completed(SessionState s, GateResult gate, ReviewerSummary reviewers) =>
        ((Transition.Ok)RoundMachine.CompleteRound(s, gate, reviewers)).State;

    private static SessionState Resolved(SessionState s) =>
        ((Transition.Moved)RoundMachine.Resolve(s, [])).State;

    // ---------- a blocking finding admits round 2 ----------

    [Fact]
    public void ABlockingFinding_AdmitsTheSecondRound_AndIsRecordedAsItsGround()
    {
        var ok = RoundMachine.CompleteRound(Feature(), OneBlocking(), Both).Should().BeOfType<Transition.Ok>().Subject;

        ok.Verdict.Should().BeOfType<RoundVerdict.Revise>().Which.RoundsLeft.Should().Be(1);
        ok.State.AdvanceOnResolve.Should().BeFalse("the review stays open for its second round");
        ok.State.SecondRound.Should().Be(SecondRoundGround.BlockingFinding);

        var open = Resolved(ok.State);
        open.Stage.Should().Be(Stage.FeatureReview);
        RoundMachine.BeginFeatureRound(open).Should().BeOfType<Transition.Moved>();
    }

    [Fact]
    public void ACleanRoundTwo_ClosesOnResolve_AndAThirdIsRefused()
    {
        var open = Resolved(Completed(Feature(), OneBlocking(), Both));

        var ok = RoundMachine.CompleteRound(open, OneMajor(), Both).Should().BeOfType<Transition.Ok>().Subject;
        ok.Verdict.Should().BeOfType<RoundVerdict.Proceed>();
        var done = Resolved(ok.State);

        done.Stage.Should().Be(Stage.Done);
        RoundMachine.BeginFeatureRoundAgain(done).Should().BeOfType<Transition.Refused>()
            .Which.Sentence.Should().Contain("two rounds", "D23: at most two, ever");
    }

    // ---------- silence holds nothing (issue #1295) ----------

    [Fact]
    public void AReviewerThatDidNotAnswer_BesideOneThatDid_HoldsNothing()
    {
        var ok = RoundMachine.CompleteRound(Feature(), GateResult.Empty, OneOfTwoFailed).Should().BeOfType<Transition.Ok>().Subject;

        ok.Verdict.Should().BeOfType<RoundVerdict.Proceed>("the round is judged on the answers there are; the silent one is named in the reviewers line");
        Resolved(ok.State).Stage.Should().Be(Stage.Done);
    }

    [Fact]
    public void ARoundNobodyAnswered_IsNotReviewed_NeverAProceed_AndABlockingFindingOfTheSecurityLaneStillBuysTheSecondRound()
    {
        var silent = RoundMachine.CompleteRound(Feature(), GateResult.Empty, Nobody).Should().BeOfType<Transition.Ok>().Subject;
        silent.Verdict.Should().BeOfType<RoundVerdict.NotReviewed>();
        Resolved(silent.State).Stage.Should().Be(Stage.Done, "nobody is waited for");

        RoundMachine.CompleteRound(Feature(), OneBlocking(), Nobody, awaiting: 1).Should().BeOfType<Transition.Ok>()
            .Which.Verdict.Should().BeOfType<RoundVerdict.Revise>();
    }
}
