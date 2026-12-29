using CoaiMcp.Core.Rounds;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a person's <c>COAI_ROLES</c> does to the shipped catalog — and what it is refused for.
/// </summary>
/// <remarks>
/// <para>Nothing here throws, and that is the contract being tested as much as any single rule: a
/// row this code cannot use becomes a sentence in <c>Dropped</c> and the round runs without it.
/// The opposite case — a seed the binary ships — is <c>BuiltinRoleCatalogTests.ABrokenSeed</c>,
/// where the same mistakes are exceptions, because there is nobody to tell and nothing to salvage.</para>
/// <para>Every refusal is asserted through the SENTENCE a person reads, not through a count: a
/// dropped row whose reason does not name the row is a row that vanished.</para>
/// </remarks>
public sealed class RoleCompositionTests
{
    private static readonly RoleDefinition Architecture =
        RoleCatalog.Builtin.Roles.Single(r => r.Id == RoleCatalog.ArchitectureRole);

    private static RoleEntry Custom(string id, string stage = RoleStages.Result, params string[] promptIds) =>
        new(id, Name: $"The {id} role", Stage: stage,
            Prompts: [.. (promptIds.Length == 0 ? [$"{id.ToLowerInvariant()}-general"] : promptIds)
                .Select(p => new PromptEntry(p, "General", "What it is for."))]);

    private static RoleCatalog Composed(params RoleEntry[] entries) => RoleComposition.Compose(entries);

    /// <summary>
    /// The machine nobody configured, asserted as the thing it is — not as a suite that stayed green.
    /// </summary>
    /// <remarks>
    /// "Nothing observable changes" was the promise of the whole plan, and until this test it was
    /// carried by the absence of failures elsewhere: a catalog that came back in another order, with
    /// another role switched on, or with another budget would have left every existing test passing
    /// and changed what every round runs. Asked for by codex on this story's plan round.
    /// </remarks>
    [Fact]
    public void WithNothingConfigured_TheRoundIsExactlyWhatTheProductShips()
    {
        var config = new PanelConfig(Roles: null) { Catalog = Composed() };

        config.RolesForRound(Stage.PlanReview, round: 1).Should().Equal("PlanCritique");
        config.RolesForRound(Stage.CodeReview, round: 1).Should().Equal(
            "Conventions", "Architecture", "SecurityReliability", "UxDxPerformance");
        // Plan 4's two, shipped switched on so review_document works out of the box — and in their
        // OWN round, which is the whole of what that plan changed about selection.
        config.RolesForRound(Stage.DocumentReview, round: 1).Should().Equal(
            "DocumentReview", "DocumentSummary");

        config.For("PlanCritique").Should().Be(PanelConfig.PlanDefault);
        foreach (var role in config.RolesForRound(Stage.CodeReview, round: 1))
        {
            config.For(role).Should().Be(PanelConfig.CodeDefault, $"{role}'s shipped budget");
        }

        config.Catalog.Roles.Should().OnlyContain(r => r.Active && r.BuiltIn);
        config.Catalog.Roles.Count(r => !r.ProgrammingTask).Should().Be(2,
            "the product ships two DOCUMENT roles since plan 4, and they are shipped roles like any other");
        config.Catalog.Dropped.Should().BeEmpty();
    }

    [Fact]
    public void ARowThatOmitsActive_LeavesTheBuiltInAsShipped()
    {
        // The reason every field but the id is nullable. A non-nullable `Active` would read an
        // omitted one as false and switch a role off for somebody who only wanted to add a prompt.
        var catalog = Composed(new RoleEntry(
            RoleCatalog.ArchitectureRole,
            Prompts: [new PromptEntry("arch-our-layering")]));

        catalog.ById(RoleCatalog.ArchitectureRole)!.Active.Should().BeTrue();
    }

    [Theory]
    [InlineData("../../secrets")]
    [InlineData("Rules")]
    [InlineData("two words")]
    public void APromptIdThatIsNotASlug_IsDroppedAndNamed(string promptId)
    {
        var catalog = Composed(Custom("Requirements", RoleStages.Result, promptId));

        catalog.ById("Requirements").Should().BeNull("its only prompt was refused, so the role has no general one");
        catalog.Dropped.Should().Contain(d => d.Contains(promptId) && d.Contains("names a file"));
    }

    [Fact]
    public void ASixthActiveRoleInABucket_IsInTheCatalogSwitchedOff_AndNamed()
    {
        // Four shipped result roles are active, so exactly one custom result role fits.
        var catalog = Composed(
            Custom("First", RoleStages.Result, "first-general"),
            Custom("Second", RoleStages.Result, "second-general"));

        catalog.ById("First")!.Active.Should().BeTrue();
        catalog.ById("Second")!.Active.Should().BeFalse("five is the limit and the built-ins were there first");
        catalog.InBucket(RoleBuckets.ResultCode).Should().HaveCount(RoleComposition.MaxActivePerBucket);
        catalog.Dropped.Should().ContainSingle().Which.Should().Contain("Second").And.Contain("switched off");
    }

    /// <summary>
    /// A null INSIDE the list — the one shape that made composition break its own contract.
    /// </summary>
    /// <remarks>
    /// <c>[null, {...}]</c> and <c>"prompts": [null]</c> are both things a person can type and a
    /// deserialiser will hand over intact. Every field of a row was already nullable; the ROW being
    /// null was not, and dereferencing it aborted the whole composition — so one mistyped line would
    /// have taken the four shipped roles down with it, which is exactly what "nothing here throws"
    /// exists to prevent. Found by codex on this story's code round, in three of its roles at once.
    /// </remarks>
    public sealed class ANullInsideTheList
    {

        [Fact]
        public void InsteadOfARow_IsDroppedAndNamed_AndTheRestStillCompose()
        {
            var catalog = RoleComposition.Compose([
                null!,
                new RoleEntry("Requirements", Stage: RoleStages.Result,
                    Prompts: [new PromptEntry("req-general")]),
            ]);

            catalog.ById("Requirements").Should().NotBeNull("one bad row does not take the others with it");
            catalog.Dropped.Should().ContainSingle().Which.Should().Contain("empty row");
        }
    }
}
