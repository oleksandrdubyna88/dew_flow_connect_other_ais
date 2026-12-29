using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// `COAI_ROLES` — a person's own roles, arriving through the channel every other setting uses.
/// </summary>
/// <remarks>
/// This is the story where the feature becomes reachable: the catalog was data from A1, composition
/// was a rule from A2, the round asked it from B1, and until now nothing put a person's rows into
/// it. The panel writes the key (story C1); a hand-written `settings.json` or a pasted `mcpServers`
/// block writes it today, which is how `COAI_VENDORS` was driven before the panel knew vendors.
/// </remarks>
public sealed class TheSettingsCarryTheRolesTests : IDisposable
{
    private readonly string _dataDir = TempDir.For("coai-roles-settings-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dataDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private const string OneCustomRole = """
        [{"id":"Requirements","name":"Requirements we wrote","stage":"result",
          "prompts":[{"id":"req-general","label":"General","purpose":"Whether the requirement is met."}]}]
        """;

    private static PanelSettings From(string? roles, Func<string, string?>? more = null) =>
        PanelSettings.FromEnvironment(name => name == "COAI_ROLES" ? roles : more?.Invoke(name));

    [Fact]
    public void ARoleAPersonWrote_IsInTheCatalogTheRoundReads()
    {
        var settings = From(OneCustomRole);

        settings.Rounds.Catalog.ById("Requirements")!.Name.Should().Be("Requirements we wrote");
        settings.Rounds.RolesForRound(Stage.CodeReview, round: 1).Should().Contain("Requirements");
        settings.Unrecognised.Should().BeEmpty();
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"id\":\"Requirements\"}")]
    [InlineData("[")]
    // Truncated after a row that had begun to look complete — the shape that would tell whether a
    // parser keeps a prefix. It must not: half a configuration is worse than none, because the half
    // that survived looks deliberate. (codex, this story's plan round.)
    [InlineData("[{\"id\":\"Requirements\",\"stage\":\"result\"}")]
    public void MalformedJson_IsNoCustomRolesRatherThanHalfOfThem(string json)
    {
        // The reflex COAI_VENDORS and COAI_PROMPTS_PER_ROUND have had since they shipped: a
        // configuration this build cannot read leaves the product running what it ships.
        var settings = From(json);

        settings.Rounds.Catalog.Roles.Should().BeEquivalentTo(RoleCatalog.Builtin.Roles, o => o.WithStrictOrdering());
        settings.Rounds.Catalog.Roles.Should().OnlyContain(r => r.BuiltIn, "no half of a role survives either");
    }

    /// <summary>
    /// A role a person added but never wrote the prompt for.
    /// </summary>
    /// <remarks>
    /// It is the one failure only a CUSTOM role can have: a shipped prompt's text is embedded in the
    /// binary. The round must run without it and SAY so — a reviewer that silently does not run is a
    /// round that reviewed less than it reported, which is the defect
    /// the "a skipped role reaches the ai" plan was written for.
    /// </remarks>
    [Fact]
    public void ARoleWhosePromptHasNoText_IsNamedAsNotAsked_AndTheRoundStillRuns()
    {
        var settings = new PanelSettings
        {
            DataDir = _dataDir,
            CodeWorkspace = "none",
            Rounds = Composed("Requirements"),
            Providers = [new ProviderSettings("local") { Enabled = true, Runtime = "local", Model = "m" }],
        };
        var service = new PanelService(settings, VaultKeys.None("no vault"), default,
            new Runners.Processes.ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);

        var work = service.Roster.BuildWork(
            [RoleCatalog.ArchitectureRole, "Requirements"], Scratch(), "ctx", round: 1, stage: Stage.CodeReview, readsCheckout: true, codexTiers: CodexTiers.None);

        work.Reviewers.Should().ContainSingle()
            .Which.Invocation.Role.Should().Be(RoleCatalog.ArchitectureRole, "the shipped role still runs");
        work.NotAsked.Should().ContainSingle().Which.Should().Match<SkippedRole>(
            s => s.Role == "Requirements" && s.Reason.Contains("req-general") && s.Reason.Contains("no text"));
    }

    private string Prompts()
    {
        var path = Path.Combine(_dataDir, "prompts");
        Directory.CreateDirectory(path);

        return path;
    }

    private static PanelConfig Composed(string id)
    {
        var catalog = RoleComposition.Compose([
            // A display name deliberately unlike the id: what a person reads must be the name they
            // chose, and an id doubling as a name would hide a sentence that quoted the wrong one.
            new RoleEntry(id, Name: $"{id} we wrote", Stage: RoleStages.Result,
                Prompts: [new PromptEntry("req-general", "General", "Whether the requirement is met.")]),
        ]);

        return new PanelConfig(Roles: null) { Catalog = catalog };
    }

    private static string Scratch()
    {
        var path = Path.Combine(TempDir.Root, $"coai-rolesettings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        return path;
    }
}
