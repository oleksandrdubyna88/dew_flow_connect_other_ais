using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The two guards story B2 added, at the edges its first draft got wrong.
/// </summary>
/// <remarks>
/// Both guards were written against the case they were designed for and passed it. What this class
/// holds is the cases beside it, every one raised on B2's own code round: a prompt file that exists
/// and says nothing, a SHIPPED role whose prompt a person edited, a role that fails both guards at
/// once, and one role refused as many times as it had lenses.
/// </remarks>
public sealed class TheRoundSaysWhatItCouldNotAskTests : IDisposable
{
    private const string TeamServer = "https://coai.example.com";

    private readonly string _dataDir = TempDir.For("coai-couldnotask-").Path;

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

    private string Prompts()
    {
        var path = Path.Combine(_dataDir, "prompts");
        Directory.CreateDirectory(path);

        return path;
    }

    private void Prompt(string id, string text) => File.WriteAllText(Path.Combine(Prompts(), $"{id}.md"), text);

    private static string Scratch()
    {
        var path = Path.Combine(TempDir.Root, $"coai-couldnotask-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        return path;
    }

    /// <summary>One custom result role with as many prompts as asked for.</summary>
    private static RoleCatalog With(params string[] promptIds) =>
        RoleComposition.Compose([
            new RoleEntry("Requirements", Name: "Requirements we wrote", Stage: RoleStages.Result,
                Prompts: [.. promptIds.Select(id => new PromptEntry(id, "General", "Whether the requirement is met."))]),
        ]);

    /// <summary>
    /// A custom role dealt to the one vendor that cannot run it must still be asked of one that can.
    /// </summary>
    /// <remarks>
    /// Dealing hands each question to ONE vendor. The exclusion was applied after the deal, in the
    /// leaf that builds a launch, so a custom role whose hand fell to the Team server was dropped
    /// from the round entirely — with a local vendor sitting there able to run it. The round then
    /// reported a vendor exclusion for a role that simply did not happen, which is the silent shrink
    /// this whole story is about. Walked over ten seeds because which vendor gets the hand is the
    /// seed's business, and one seed proves nothing either way. (gemini, story B2's second code
    /// round.)
    /// </remarks>
    [Fact]
    public void ACustomRoleDealtToATeamServer_GoesToAVendorThatCanRunIt()
    {
        Prompt("req-general", "Whether the requirement is met.");
        TeamServerAuth.WriteToken(TeamServerAuth.TokenPath(_dataDir, TeamServer), "a-token");

        var service = new PanelService(
            new PanelSettings
            {
                DataDir = _dataDir,
                CodeWorkspace = "none",
                Rounds = new PanelConfig(Roles: null) { Catalog = With("req-general") },
                Providers =
                [
                    new ProviderSettings("local") { Enabled = true, Runtime = "local", Model = "m" },
                    new ProviderSettings("company-codex")
                    {
                        Enabled = true, Runtime = "remote", Model = "m", RemoteVendor = "codex", BaseUrl = TeamServer,
                    },
                ],
            },
            VaultKeys.None("no vault"), default, new Runners.Processes.ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);

        foreach (var seed in Enumerable.Range(0, 10))
        {
            var work = service.Roster.BuildWork(
                ["Requirements"], Scratch(), "ctx", round: 1, stage: Stage.CodeReview, readsCheckout: true, seed: seed, codexTiers: CodexTiers.None);

            work.Reviewers.Should().ContainSingle($"seed {seed}: some vendor here can run this role")
                .Which.Invocation.Provider.Should().Be("local");
        }
    }

    private PanelService Service(RoleCatalog catalog, bool withTeamServer)
    {
        if (withTeamServer)
        {
            TeamServerAuth.WriteToken(TeamServerAuth.TokenPath(_dataDir, TeamServer), "a-token");
        }

        var settings = new PanelSettings
        {
            DataDir = _dataDir,
            CodeWorkspace = "none",
            Rounds = new PanelConfig(Roles: null) { Catalog = catalog },
            Providers = withTeamServer
                ?
                [
                    new ProviderSettings("company-codex")
                    {
                        Enabled = true, Runtime = "remote", Model = "m", RemoteVendor = "codex", BaseUrl = TeamServer,
                        // OPTED IN to documents, deliberately. A Team server nobody ticked serves no
                        // document round at all, so a document test against one would pass without
                        // ever reaching the question it is named for — whether the ROLE is carried.
                        // Consent is tested where consent lives; this file tests what happens after
                        // it has been given. (CodeRabbit, plan 5's pull request.)
                        Documents = DocumentReviews.Yes,
                    },
                ]
                : [new ProviderSettings("local") { Enabled = true, Runtime = "local", Model = "m" }],
        };

        return new PanelService(settings, VaultKeys.None("no vault"), default,
            new Runners.Processes.ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);
    }

    /// <summary>
    /// A SHIPPED role whose prompt somebody edited is still a shipped role.
    /// </summary>
    /// <remarks>
    /// The Team-server guard asked whether the PROMPT was built in, and a prompt stops being built
    /// in the moment a person overrides its text — which the prompt store exists to let them do. So
    /// editing the architecture prompt silently dropped Architecture from every Team-server vendor,
    /// for the reason "it is a role this Team server does not know" about a role it has shipped
    /// since the first release. The question is about the ROLE's provenance, and only the catalog
    /// answers it. (gemini, twice on this story's code round.)
    /// </remarks>
    [Fact]
    public void AShippedRoleWhosePromptWasEdited_StillGoesToTheTeamServer()
    {
        Prompt("architecture", "Review the architecture, but in our words.");

        var work = Service(With("req-general"), withTeamServer: true)
            .Roster.BuildWork([RoleCatalog.ArchitectureRole], Scratch(), "ctx", round: 1, stage: Stage.CodeReview, readsCheckout: true, codexTiers: CodexTiers.None);

        work.Excluded.Should().BeEmpty("the role is one of the five that server was compiled with");
        work.Reviewers.Should().ContainSingle().Which.Invocation.Role.Should().Be(RoleCatalog.ArchitectureRole);
    }
}
