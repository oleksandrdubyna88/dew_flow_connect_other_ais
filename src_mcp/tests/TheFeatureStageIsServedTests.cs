using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Which vendor serves the feature stage, which keys its budget reads, and how many epics a plan
/// needs before the gate runs for it.
/// </summary>
/// <remarks>
/// <para>S2.1 of the feature-review plan (§4.2, §4.4, D17). Three settings cross the panel seam here
/// and every one of them is shaped by the lesson the vendor stage flags taught: ABSENT must mean
/// something on its own. A vendor's <c>feature</c> tick is absent on every settings file written
/// before this stage existed, and absent is FALSE — the opposite of the plan and code ticks, because
/// a vendor nobody ticked for a feature review must not silently be sent one, and a Team server
/// never is in this version (D10).</para>
/// <para>The budget keys are the stage's OWN — <c>COAI_MAX_ROUNDS_FEATURE</c>, <c>COAI_THRESHOLD_FEATURE</c>
/// — because without them the stage would read the <c>_CODE</c> keys in silence, and a person who
/// tightened their code gate would have tightened a gate they never meant to.</para>
/// </remarks>
public sealed class TheFeatureStageIsServedTests
{

    [Fact]
    public void TheFeatureTick_IsReadFromTheVendorList_AndAbsentIsFalse()
    {
        var vendors = PanelSettings.ParseVendors(
            """[{"id":"grok","runtime":"api","feature":true},{"id":"codex","feature":false},{"id":"agy"}]""");

        vendors.Single(v => v.Provider == "grok").Feature.Should().BeTrue();
        vendors.Single(v => v.Provider == "codex").Feature.Should().BeFalse();
        vendors.Single(v => v.Provider == "agy").Feature.Should().BeFalse("a row written by an older extension carries no field");
    }

    // ---------- the stage's own budget keys ----------

    private static PanelSettings With(params (string Key, string Value)[] env) =>
        PanelSettings.FromEnvironment(name => env.FirstOrDefault(e => e.Key == name).Value);

    [Fact]
    public void TheFeatureStage_ReadsItsOwnKeys()
    {
        var settings = With(("COAI_MAX_ROUNDS_FEATURE", "3"), ("COAI_THRESHOLD_FEATURE", "0"));

        settings.Rounds.For(RoleCatalog.FeatureRole).MaxRounds.Should().Be(3);
        settings.Rounds.For(RoleCatalog.FeatureRole).Threshold.Should().Be(0, "zero is a legitimate threshold");
        settings.Rounds.For(RoleCatalog.ArchitectureRole).MaxRounds.Should().Be(
            PanelConfig.CodeDefault.MaxRounds, "the feature keys reach no code role");
    }
}
