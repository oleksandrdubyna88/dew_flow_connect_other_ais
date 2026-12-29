using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The built-in catalog is the seed file, and nothing else.
/// </summary>
/// <remarks>
/// <para>The roles used to be an enum, five constants and a 26-row array in this half, and a
/// hand-typed mirror of the same rows in the extension, held level by a test that regexed this
/// half's C# source. Now both halves load <c>shared/builtin-roles.json</c> — this half embeds it,
/// the extension generates from it — and each half asserts its own LOADER against the file. A row
/// edited in the seed is a row both programs see; a loader that drops or reorders one goes red here,
/// in the words of the field it lost.</para>
/// <para>Read from disk the way <see cref="TeamServerUrlVectorTests"/> reads its vectors: from the
/// test binary up to the repository root, so the comparison is against the checked-in file and not
/// against the copy the build embedded a moment ago.</para>
/// </remarks>
public sealed class BuiltinRoleCatalogTests
{
    // Named for the FILE rather than for the seed types the core declares: those are visible here
    // through InternalsVisibleTo, and two `SeedRole`s in one file is a question nobody should have
    // to answer while reading an assertion.
    private sealed record FilePrompt(string Id, string Label, string Purpose);

    private sealed record FileRole(string Id, string Name, string Stage, bool ProgrammingTask, IReadOnlyList<FilePrompt> Prompts);

    private static readonly IReadOnlyList<FileRole> Seed = Load();

    private static IReadOnlyList<FileRole> Load()
    {
        // tests/bin/<cfg>/net10.0 → the repository root, then the shared folder both sides read.
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "shared", "builtin-roles.json"));

        using var file = File.OpenRead(path);
        using var parsed = JsonDocument.Parse(file);

        return [.. parsed.RootElement.GetProperty("roles").EnumerateArray().Select(r => new FileRole(
            r.GetProperty("id").GetString() ?? "",
            r.GetProperty("name").GetString() ?? "",
            r.GetProperty("stage").GetString() ?? "",
            r.GetProperty("programmingTask").GetBoolean(),
            [.. r.GetProperty("prompts").EnumerateArray().Select(p => new FilePrompt(
                p.GetProperty("id").GetString() ?? "",
                p.GetProperty("label").GetString() ?? "",
                p.GetProperty("purpose").GetString() ?? ""))]))];
    }

    [Fact]
    public void TheCatalog_IsTodaysElevenRolesAndThirtyThreePrompts_InTodaysOrder()
    {
        // The characterization of what `PromptCatalog.All` and `PanelConfig.AllRoles` were the day
        // the catalog became data. Ids are permanent — settings keys, session files and the rounds
        // database are keyed by them — so a change here is a migration, not an edit.
        //
        // Spelled as LITERALS on purpose. Asserting them through `RoleCatalog.PlanRole` and its
        // siblings would pass for a rename that edited the seed and the constant together, which is
        // exactly the change that must not be green: every `COAI_ROUNDS_ARCHITECTURE` and every row
        // already in a coai.db still says the old word. (codex, A1's second code round.)
        RoleCatalog.Builtin.Roles.Select(r => r.Id).Should().Equal(
            "PlanCritique", "Conventions", "Architecture", "SecurityReliability", "UxDxPerformance",
            // Plan 4's two, APPENDED — the order is the order a round runs the roles and the order
            // the panel draws them, so inserting anywhere else would reshuffle five boxes a person
            // has learned the positions of.
            "DocumentReview", "DocumentSummary",
            // The feature stage's one, appended for the same reason (S2.1 of the feature-review plan).
            "FeatureReview",
            // The tests stage's one, appended for the same reason (issue #1136).
            "TestsReview",
            // The two gates' drawing reviewers, appended for the same reason (issue #1174).
            "ArchitectureVariants", "DesignVariants");

        // And the constants are those literals, so the rest of the file may keep reading them.
        (RoleCatalog.PlanRole, RoleCatalog.ConventionsRole, RoleCatalog.ArchitectureRole,
                RoleCatalog.SecurityRole, RoleCatalog.UxDxRole, RoleCatalog.ConventionsId)
            .Should().Be(("PlanCritique", "Conventions", "Architecture", "SecurityReliability",
                "UxDxPerformance", "conventions"));

        // Twenty-five, not twenty-six: four roles of six lenses and the conventions role's one.
        // The plan said twenty-six until this assertion was watched failing, which is the whole
        // point of pinning a number instead of a shape. Twenty-nine since plan 4: the document
        // role's three lenses and the summary role's one. Thirty since the feature stage: its one
        // role has one prompt, because a whole-feature review is one question until a lens earns
        // its place in a measurement. Thirty-one since the tests stage (issue #1136), for the same reason; thirty-three since the gates (issue #1174), one each.
        RoleCatalog.Builtin.Roles.Sum(r => r.Prompts.Count).Should().Be(33);
        RoleCatalog.Builtin.Roles.Select(r => r.Prompts.Count).Should().Equal(
            [6, 1, 6, 6, 6, 3, 1, 1, 1, 1, 1],
            "six choices per section, and the conventions role has one — the shape the operator asked for; "
            + "plan 4's document role has three lenses and its summary role one; the feature role one; the tests role one; each gate role one");

        // And each of the twenty-five by NAME. A prompt id is as permanent as a role id: it is the
        // file under `<dataDir>/prompts/`, the value stored in COAI_PROMPTS_PER_ROUND, and the
        // column in every rounds-database row already written. While `PromptCatalog` existed it was
        // the oracle for these; with it gone, both loaders read one seed and would agree with each
        // other about a typo. The embedded-text check catches a renamed id from the other side —
        // there would be no `<id>.md` — but it cannot say which id was meant. (codex, C2's plan round.)
        RoleCatalog.Builtin.Roles.SelectMany(r => r.Prompts).Select(p => p.Id).Should().Equal([
            "plan-critique", "plan-assumptions", "plan-human-path", "plan-data-loss", "plan-operability", "plan-scope-creep",
            "conventions",
            "architecture", "arch-boundaries", "arch-evolution", "arch-coupling", "arch-naming", "arch-testability",
            "security-reliability", "sec-memory-leaks", "sec-attack", "sec-blast-radius", "sec-concurrency", "sec-supply-chain",
            "uxdx-performance", "perf-scale", "dx-ergonomics", "perf-first-run", "perf-wasted-work", "ux-undo",
            "document-review", "document-decisions", "document-reader", "document-summary",
            "feature-review",
            "tests-review",
            "architecture-variants", "design-variants",
        ]);

        RoleCatalog.Builtin.ById(RoleCatalog.PlanRole)!.Stage.Should().Be(RoleStages.Plan);
        RoleCatalog.Builtin.ById(RoleCatalog.FeatureRole)!.Stage.Should().Be(RoleStages.Feature);
        RoleCatalog.Builtin.ById(RoleCatalog.TestsRole)!.Stage.Should().Be(RoleStages.Tests);
        RoleCatalog.Builtin.ById(RoleCatalog.ArchitectureGateRole)!.Stage.Should().Be(RoleStages.ArchitectureGate);
        RoleCatalog.Builtin.ById(RoleCatalog.DesignGateRole)!.Stage.Should().Be(RoleStages.DesignGate);
        RoleCatalog.Builtin.Roles.Where(r => r.Id is not (RoleCatalog.PlanRole or RoleCatalog.FeatureRole or RoleCatalog.TestsRole or RoleCatalog.ArchitectureGateRole or RoleCatalog.DesignGateRole))
            .Should().OnlyContain(r => r.Stage == RoleStages.Result,
                "every shipped role but the plan, feature, tests and gate ones belongs to the result stage");

        // And the BUCKET each shipped role is in, which is what a round is now selected by. Pinned
        // as a list rather than as a predicate, because the mistake this guards is a role changing
        // kind — which no predicate about "the document ones" could catch, since it would move with
        // the role it was describing.
        RoleCatalog.Builtin.Roles.Select(r => r.Bucket).Should().Equal([
            RoleBuckets.PlanCode,
            RoleBuckets.ResultCode, RoleBuckets.ResultCode, RoleBuckets.ResultCode, RoleBuckets.ResultCode,
            RoleBuckets.ResultDocument, RoleBuckets.ResultDocument,
            RoleBuckets.FeatureCode,
            RoleBuckets.TestsCode,
            RoleBuckets.ArchitectureGateCode, RoleBuckets.DesignGateCode,
        ]);
    }

    [Fact]
    public void EveryShippedPrompt_IsEmbeddedInTheBinary()
    {
        // The release asset carries exactly one file, and the first real run died on every
        // review_plan because the prompts were content files the release never packaged. The seed
        // is the list; the binary must carry a body for each entry on it.
        var embedded = typeof(RolePrompts).Assembly.GetManifestResourceNames();

        foreach (var prompt in RoleCatalog.Builtin.Roles.SelectMany(r => r.Prompts))
        {
            embedded.Should().Contain($"CoaiMcp.prompts.{prompt.Id}.md",
                $"the seed names '{prompt.Id}' and the binary must ship its text");
        }
    }

    [Fact]
    public void AnInactiveRole_IsInTheCatalog_AndInNoRound()
    {
        // `Active` is documented as "the role takes part at all; off is still in the catalog", and
        // a member that ignores it would schedule a reviewer the operator switched off. The panel's
        // own switch is a different key (`COAI_ENABLED_*` → `RoleGate.Enabled`); this one is the
        // catalog's, and the round must honour both. Raised by two reviewers on A1's code round.
        var off = RoleCatalog.Builtin.Roles.Single(r => r.Id == RoleCatalog.ArchitectureRole) with { Active = false };
        var catalog = RoleCatalog.From([.. RoleCatalog.Builtin.Roles.Select(r => r.Id == off.Id ? off : r)]);

        catalog.ById(RoleCatalog.ArchitectureRole).Should().NotBeNull("an inactive role is still catalogued");
        catalog.InBucket(RoleBuckets.ResultCode).Should().NotContain(RoleCatalog.ArchitectureRole)
            .And.Contain(RoleCatalog.ConventionsRole, "the roles left on are untouched");
    }
}
