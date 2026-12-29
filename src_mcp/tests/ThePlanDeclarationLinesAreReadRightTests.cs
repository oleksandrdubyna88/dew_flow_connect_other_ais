using CoaiMcp.Core.GateVariants;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical test 4 of issue #1174: the two declaration lines are read by a fixed pattern — a quoted example never counts, list
/// and bold marks do not hide a line, a key twice is refused — and a plan without them is refused before any round. A miss skips
/// a gate or refuses good plans.
/// </summary>
public sealed class ThePlanDeclarationLinesAreReadRightTests : FakeCliRoundTests
{
    private const string Reason = "the sidebar gets two sections";

    [Theory]
    [InlineData("UI change: yes — the sidebar gets two sections\nArchitecture change: no — one module changes inside itself", true, false)]
    [InlineData("- **UI change:** yes — the sidebar gets two sections\n- **Architecture change:** no — one module changes inside itself", true, false)]
    [InlineData("1. UI change: no - only a colour changes here\n2. __Architecture change__: YES: a new store in the data folder", false, true)]
    [InlineData("```\nUI change: no — an example in a fence\n```\nUI change: yes — the sidebar gets two sections\nArchitecture change: no — nothing new between parts", true, false)]
    [InlineData("~~~md\nArchitecture change: yes — quoted, not declared\n~~~\nUI change: no — nothing a person sees moves\nArchitecture change: no — one module changes inside itself", false, false)]
    public void The_lines_outside_fences_decide(string plan, bool ui, bool architecture)
    {
        var (declared, refusal) = PlanDeclarationReader.Read("# A plan\n\nSome text.\n\n" + plan + "\n\nMore text.");

        refusal.Should().BeEmpty();
        declared!.Ui.Should().Be(ui);
        declared.Architecture.Should().Be(architecture);
    }

    [Theory]
    [InlineData("UI change: yes — " + Reason + "\nUI change: no — " + Reason + "\nArchitecture change: no — " + Reason, "lines 1, 2")]
    [InlineData("UI change: yes — " + Reason, "'Architecture change: yes|no")]
    [InlineData("UI change: yes\nArchitecture change: no — " + Reason, "has no reason")]
    [InlineData("```\nUI change: yes — " + Reason + "\nArchitecture change: no — " + Reason + "\n```", "is missing")]
    public void A_missing_doubled_or_bare_line_is_refused_with_the_lines_to_add(string plan, string said)
    {
        var (declared, refusal) = PlanDeclarationReader.Read(plan);

        declared.Should().BeNull();
        refusal.Should().Contain(said).And.Contain(PlanDeclarationReader.Example);
    }

    [Fact]
    public async Task A_plan_without_the_lines_is_refused_before_any_round()
    {
        var service = ServiceFor(Defaults());
        await service.OpenAsync(_repo, "feature");
        Script(Clean);

        var answer = Parse(await service.ReviewPlanAsync(_repo, "feature", "A plan that says what it does, and nothing about the gates."));

        answer.GetProperty("error").GetString().Should().Contain("UI change");
        var session = new Server.SessionStore(_data).Load(_repo, "feature");
        session!.Rounds.Should().BeEmpty("no round was spent");
    }
}
