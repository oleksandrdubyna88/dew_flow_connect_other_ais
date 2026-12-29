using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Each stage gets its own rounds and its own threshold.
/// </summary>
/// <remarks>
/// <para>One threshold for both was wrong in a way that only showed up in use. A plan is a
/// document: two findings still open is a lot of doubt about a page of text. A diff is hundreds of
/// lines across a dozen files, and three open findings there is an ordinary Tuesday — so the same
/// number that makes the plan gate strict makes the code gate a permanent <c>call_human</c>.</para>
/// <para>Measured on this product's own rounds: the plan stage passed at two and the code stage
/// never passed at all.</para>
/// </remarks>
public sealed class StageGateTests
{

    // ---------- a person who set the old keys does not get a changed gate ----------

    [Fact]
    public void TheLegacySingleValue_AppliesToBothStages()
    {
        var env = new Dictionary<string, string> { ["COAI_MAX_ROUNDS"] = "5", ["COAI_GATE_THRESHOLD"] = "1", ["COAI_ON_EXHAUSTED"] = "human" };
        var settings = PanelSettings.FromEnvironment(name => env.GetValueOrDefault(name));

        settings.Rounds.For(Stage.PlanReview).Should().Be(new StageGate(5, 1));
        settings.Rounds.For(Stage.CodeReview).Should().Be(new StageGate(5, 1),
            "somebody who set this once must not have their gate silently change under them");
    }

    private static Finding Gating(string title) =>
        new(Severity.Major, Category.Reliability, "a.cs", 1, title, "why", "fix", []);
}
