using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Rounds and threshold belong to a ROLE, not to a stage.
/// </summary>
/// <remarks>
/// <para>The four code reviewers do different jobs and deserve different budgets: architecture may
/// be worth two passes with different lenses, security three, performance one, conventions one. One
/// number for the whole stage forces the cheapest role to pay for the most expensive one.</para>
/// <para>The consequence is that a finding must be counted against the threshold of the role that
/// RAISED it, which is why <see cref="Finding.Role"/> exists.</para>
/// </remarks>
public sealed class RoleGateTests
{
    private static PanelConfig Config(params (string Role, int Rounds, int Threshold)[] roles) =>
        new(roles.ToDictionary(r => r.Role, r => new RoleGate(r.Rounds, r.Threshold)));

    private static Finding From(string role, string title) =>
        new(Severity.Major, Category.Reliability, "a.cs", 1, title, "why", "fix", []) { Role = role };

    [Fact]
    public void ARoleWithNoBudgetLeft_DoesNotTakePartInTheRound()
    {
        var config = Config(
            (RoleCatalog.ArchitectureRole, 2, 3),
            (RoleCatalog.SecurityRole, 3, 3),
            (RoleCatalog.UxDxRole, 1, 3));

        // Conventions is not in the config above and takes part anyway, on its DEFAULT gate — an
        // unconfigured role is a role nobody changed, not a role nobody wants. This assertion used
        // to be a bare `HaveCount(3)` and went red the day Conventions became a role; naming the
        // roles is what makes the next addition read as a decision instead of an off-by-one.
        config.RolesForRound(Stage.CodeReview, round: 1).Should().BeEquivalentTo(
            [RoleCatalog.ConventionsRole, RoleCatalog.ArchitectureRole, RoleCatalog.SecurityRole, RoleCatalog.UxDxRole]);
        config.RolesForRound(Stage.CodeReview, round: 2).Should().BeEquivalentTo(
            [RoleCatalog.ArchitectureRole, RoleCatalog.SecurityRole],
            "performance had one round, and conventions defaults to one");
        config.RolesForRound(Stage.CodeReview, round: 3).Should().BeEquivalentTo([RoleCatalog.SecurityRole]);
    }

    // ---------- a finding is counted against ITS role's threshold ----------

    [Fact]
    public void EachRolesFindings_AreCountedAgainstThatRolesThreshold()
    {
        var config = Config(
            (RoleCatalog.ArchitectureRole, 2, 2),
            (RoleCatalog.SecurityRole, 2, 0),
            (RoleCatalog.UxDxRole, 2, 2));

        var gate = GateRule.Evaluate(
            [
                From(RoleCatalog.ArchitectureRole, "a layer reaches around another"),
                From(RoleCatalog.ArchitectureRole, "two implementations of one thing"),
                From(RoleCatalog.SecurityRole, "token compared with =="),
            ],
            [],
            role => config.For(role).Threshold);

        gate.Passed.Should().BeFalse("security allows none and has one");
        gate.OverThreshold.Should().BeEquivalentTo([RoleCatalog.SecurityRole],
            "architecture is at its threshold of two, which passes");
    }

    [Fact]
    public void AFindingWithNoRole_IsCountedSomewhere_NeverDropped()
    {
        // A plan-stage finding, or one from an older session file. Silently not counting it would
        // make a round pass on findings nobody looked at.
        var gate = GateRule.Evaluate(
            [new Finding(Severity.Blocking, Category.Security, "", 0, "no rollback", "why", "fix", [])],
            [],
            _ => 0);

        gate.Passed.Should().BeFalse();
        gate.GatingCount.Should().Be(1);
    }

    // ---------- the settings ----------

    [Fact]
    public void ARolesOwnKeys_OutrankTheStageKeys()
    {
        var env = new Dictionary<string, string>
        {
            ["COAI_MAX_ROUNDS_CODE"] = "2",
            ["COAI_ROUNDS_SECURITYRELIABILITY"] = "3",
            ["COAI_THRESHOLD_UXDXPERFORMANCE"] = "0",
            ["COAI_ON_EXHAUSTED"] = "human",
        };
        var settings = PanelSettings.FromEnvironment(name => env.GetValueOrDefault(name));

        settings.Rounds.For(RoleCatalog.SecurityRole).MaxRounds.Should().Be(3);
        settings.Rounds.For(RoleCatalog.ArchitectureRole).MaxRounds.Should().Be(2, "the stage key fills in");
        settings.Rounds.For(RoleCatalog.UxDxRole).Threshold.Should().Be(0);
    }

    [Fact]
    public void ARoleIsOnUnlessTheVariableSaysOffInSoManyWords()
    {
        // Not the inverse of the ordinary flag helper, and the asymmetry is the point: a role
        // wrongly ON costs one extra pass, a role wrongly OFF is a review nobody performed with
        // nothing on screen saying so. Absent, empty, "no", a typo and a shell-mangled value all
        // leave the reviewer working; only the four spellings of false stop it.
        foreach (var value in new[] { "", "no", "off", "0.0", "FaLsE", "true", " false " })
        {
            var env = new Dictionary<string, string> { ["COAI_ENABLED_UXDXPERFORMANCE"] = value, ["COAI_ON_EXHAUSTED"] = "human" };
            var settings = PanelSettings.FromEnvironment(name => env.GetValueOrDefault(name));

            settings.Rounds.For(RoleCatalog.UxDxRole).Enabled.Should().BeTrue($"'{value}' does not say off");
        }

        foreach (var value in new[] { "0", "false", "FALSE", "False" })
        {
            var env = new Dictionary<string, string> { ["COAI_ENABLED_UXDXPERFORMANCE"] = value, ["COAI_ON_EXHAUSTED"] = "human" };
            var settings = PanelSettings.FromEnvironment(name => env.GetValueOrDefault(name));

            settings.Rounds.For(RoleCatalog.UxDxRole).Enabled.Should().BeFalse($"'{value}' says off");
        }
    }

    [Fact]
    public void AThresholdOfZero_SurvivesTheServer_BecauseThePanelAcceptsIt()
    {
        // A pre-existing disagreement between the halves, found by the per-role test above: the
        // reader required a POSITIVE number, so a person who set "any finding blocks" got the
        // shipped default of three instead, silently. The panel has always accepted zero and has a
        // test saying so.
        var settings = PanelSettings.FromEnvironment(
            name => name == "COAI_GATE_THRESHOLD" ? "0" : name == "COAI_ON_EXHAUSTED" ? "human" : null);

        settings.Rounds.For(RoleCatalog.ArchitectureRole).Threshold.Should().Be(0);
        settings.Rounds.For(RoleCatalog.PlanRole).Threshold.Should().Be(0);
    }

    [Fact]
    public void ARoleThatStillHasRounds_KeepsTheStageRevising()
    {
        var config = new PanelConfig(new Dictionary<string, RoleGate>
        {
            ["PlanCritique"] = PanelConfig.PlanDefault,
            ["Architecture"] = new(1, 9),
            ["SecurityReliability"] = new(3, 0),
            ["UxDxPerformance"] = new(1, 9),
        });
        var state = new SessionState("s", "D:/r", "main", config) with { Stage = Stage.CodeReview };

        var gate = GateRule.Evaluate(
            [From(RoleCatalog.SecurityRole, "token compared with ==")],
            [],
            role => config.For(role).Threshold);

        var ok = (Transition.Ok)RoundMachine.CompleteRound(state, gate, ReviewerSummary.AllAnswered(3));
        ok.Verdict.Should().BeOfType<RoundVerdict.Revise>("security has three rounds and has used one");
    }
    // ---------- a role the operator switched off does not take part ----------

    /// <remarks>
    /// Asked for on 2026-09-08: a checkbox on each of the four code-review boxes, and unticking one
    /// means "this role does not take part in the round at all" — not a reviewer that runs and is
    /// then ignored. Rounds could already keep a role out of a LATER round; nothing could keep it
    /// out of the first one except lying to a control that means something else.
    /// </remarks>
    [Fact]
    public void ARoleSwitchedOff_TakesPartInNoRoundAtAll()
    {
        var config = new PanelConfig(
            new Dictionary<string, RoleGate>
            {
                [RoleCatalog.ConventionsRole] = new(2, 3),
                [RoleCatalog.ArchitectureRole] = new(2, 3, Enabled: false),
                [RoleCatalog.SecurityRole] = new(2, 3),
                [RoleCatalog.UxDxRole] = new(2, 3),
            });

        config.RolesForRound(Stage.CodeReview, round: 1).Should().NotContain(RoleCatalog.ArchitectureRole);
        config.RolesForRound(Stage.CodeReview, round: 2).Should().NotContain(RoleCatalog.ArchitectureRole);
        config.RolesForRound(Stage.CodeReview, round: 1).Should().BeEquivalentTo(
            [RoleCatalog.ConventionsRole, RoleCatalog.SecurityRole, RoleCatalog.UxDxRole]);
    }

    /// <summary>
    /// Which roles a stage HAS comes from the catalog this config was built with.
    /// </summary>
    /// <remarks>
    /// It came from a hard-coded array until the catalog became data, which is why a person's own
    /// role could not take part in a round however it was configured. The gate itself is unchanged:
    /// a role with no gate of its own still falls back to its stage's shipped default, which is what
    /// makes a new role work with no settings at all.
    /// </remarks>
    [Fact]
    public void ACustomRoleInTheCatalog_TakesPartInItsStagesRound()
    {
        var catalog = RoleComposition.Compose([
            new RoleEntry("Requirements", Stage: RoleStages.Result,
                Prompts: [new PromptEntry("req-general", "General", "Whether the requirement is met.")]),
        ]);
        var config = new PanelConfig(Roles: null) { Catalog = catalog };

        config.RolesForRound(Stage.CodeReview, round: 1).Should().Contain("Requirements");
        config.For("Requirements").Should().Be(PanelConfig.CodeDefault,
            "a role nobody gave a budget gets its stage's shipped one");
    }
}
