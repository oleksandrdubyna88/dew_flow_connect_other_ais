using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A feature session is identified by the PLAN, lives under a branch no git ref can spell, and every
/// key already on disk is byte-identical to what it was.
/// </summary>
/// <remarks>
/// <para>S2.1 of the feature-review plan (§4.3). A feature review is not a branch review: the head
/// moves as fix pull requests land, so the head cannot be part of the key, and it is not a document
/// review either, because the plan is reviewed against CODE. So the session is keyed by the plan's
/// repository-relative path under the constant branch <see cref="SessionKey.FeatureBranch"/> — a
/// colon cannot appear in a git ref, so that segment collides with no branch anybody can have.</para>
/// <para>The load-bearing tests are the dull ones, exactly as they were for the document session: the
/// two- and three-argument keys are pinned by LITERAL, because every session file on this machine and
/// every other one is named by a hash of that string.</para>
/// </remarks>
public sealed class AFeatureSessionIsKeptApartTests
{
    private const string Plan = "todo/PLAN_feature_review.md";

    private static SessionState Fresh(Stage stage = Stage.PlanReview) =>
        new("s1", "/repo", "main", PanelConfig.Uniform(3, 5)) { Stage = stage };

    /// <summary>A feature session: the same state, under the feature branch, carrying its plan.</summary>
    private static SessionState Feature(Stage stage = Stage.FeatureReview) =>
        new("s1", "/repo", SessionKey.FeatureBranch, PanelConfig.Uniform(3, 5)) { Stage = stage, Feature = Plan };

    // ---------- the key ----------

    /// <summary>Pinned as LITERALS: the thing protected is every session file already written.</summary>
    [Fact]
    public void EveryExistingKey_IsExactlyWhatItHasAlwaysBeen()
    {
        SessionKey.For(@"C:\Work\Repo\", "feature/x").Should().Be("c:/work/repo#feature/x");
        SessionKey.For("/home/me/repo", " main ").Should().Be("/home/me/repo#main");
        SessionKey.For("/repo", "main", "docs/spec.md").Should().Be("/repo#main#docs/spec.md");
    }

    [Fact]
    public void Again_OnAFinishedReviewOfTwoRounds_IsRefused()
    {
        var finished = Feature(Stage.Done) with { RoundsRunThisStage = 2, SecondRound = SecondRoundGround.BlockingFinding };

        RoundMachine.BeginFeatureRoundAgain(finished).Should().BeOfType<Transition.Refused>()
            .Which.Sentence.Should().Contain("two rounds", "D23: at most two, and a new base is the only fresh start");
    }

    // ---------- the store, the claim and the record ----------

    private static PersistedSession FeatureFile(string repo, string plan = Plan) =>
        new(new SessionState("f1", repo, SessionKey.FeatureBranch, new PanelConfig()) { Feature = plan, Stage = Stage.FeatureReview }, [])
        {
            OpenedUtc = DateTime.UtcNow,
            PlanText = "# the plan",
        };

    [Fact]
    public void AFeatureSession_IsSavedUnderItsOwnFile_AndLoadedBackByItsPlan()
    {
        using var dir = TempDir.For("coai-feature-store-");
        var store = new SessionStore(dir);

        store.Save(FeatureFile("/repo"));

        store.Load("/repo", SessionKey.FeatureBranch, "", Plan).Should().NotBeNull("the feature argument finds it");
        store.Exists("/repo", SessionKey.FeatureBranch, "", Plan).Should().BeTrue();
        store.Load("/repo", SessionKey.FeatureBranch).Should().BeNull("the branch's own session is a different file");
        store.Exists("/repo", SessionKey.FeatureBranch).Should().BeFalse();
        store.Load("/repo", SessionKey.FeatureBranch, "", "todo/PLAN_other.md").Should().BeNull("another plan is another session");
        store.FileFor("/repo", SessionKey.FeatureBranch, "", Plan)
            .Should().NotBe(store.FileFor("/repo", SessionKey.FeatureBranch));
    }

    /// <summary>
    /// The startup sweep re-saves a swept session under the key it was READ from — `Save` takes the
    /// feature off the state, so a feature session with a dead round lands back in its own file.
    /// </summary>
    [Fact]
    public void TheOrphanSweep_ReSavesAFeatureSessionUnderItsOwnKey()
    {
        using var dir = TempDir.For("coai-feature-sweep-");
        var store = new SessionStore(dir);
        var running = new RoundRecord("FeatureReview", 1, "running", 0, "0 of 1 answered", DateTime.UtcNow)
        {
            Status = RoundRecord.Running,
            RunnerPid = 999_999,
        };
        store.Save(FeatureFile("/repo") with { Rounds = [running] });

        store.SweepOrphanedRounds(_ => false).Should().Be(1);

        var swept = store.Load("/repo", SessionKey.FeatureBranch, "", Plan);
        swept.Should().NotBeNull("the sweep wrote it back where it read it");
        swept!.Rounds.Should().ContainSingle().Which.Status.Should().Be(RoundRecord.Interrupted);
        Directory.GetFiles(Path.Combine(dir, "sessions"), "session-*.json")
            .Should().ContainSingle("one session, one file — a sweep that saved under the branch key would leave two");
    }
}
