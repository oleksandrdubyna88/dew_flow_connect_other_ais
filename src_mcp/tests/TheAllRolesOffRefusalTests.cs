using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The sentence a person reads when they have switched every code role off.
/// </summary>
/// <remarks>
/// It is the one message in the product that is only ever seen in a state where NOTHING is
/// configured to run, so it has to name what to switch back on — and it has to name it from the
/// catalog, because a person who added a role of their own is looking at a panel with five boxes.
/// The first version of that change asked the catalog for the roles of the stage, which filters to
/// the ACTIVE ones; in the only state this sentence appears in, none are, and it read "Tick at least
/// one of a role". Found on this story's code round.
/// </remarks>
public sealed class TheAllRolesOffRefusalTests
{
    private static PanelService Service(RoleCatalog catalog) =>
        new(new PanelSettings
        {
            DataDir = TempDir.For("coai-refusal-").Path,
            Rounds = new PanelConfig(
                    catalog.Roles.ToDictionary(r => r.Id, r => new RoleGate(1, 5, Enabled: false)))
            {
                Catalog = catalog,
            },
        },
            VaultKeys.None("no vault"), default,
            new Runners.Processes.ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);

    /// <summary>
    /// A session file must not carry the catalog it ran with.
    /// </summary>
    /// <remarks>
    /// `PanelConfig` is persisted inside `SessionState`, and it gained a `Catalog` when roles became
    /// data. If that rode along, every session file would carry twenty-five prompts and their prose —
    /// and, worse, a resumed session would be read back with the catalog it was OPENED with rather
    /// than the one configured now, so editing a role would not reach a session already open. The
    /// gates are the session's; the catalog is the server's.
    /// </remarks>
    /// <summary>
    /// A session read back runs against the catalog configured NOW, not the shipped default.
    /// </summary>
    /// <remarks>
    /// The catalog is not persisted (the test below says why), so a deserialized config carries the
    /// init default until the store reattaches the live one. It matters quietly: `PanelConfig.For(Stage)`
    /// asks the catalog which roles a stage HAS, so a session resumed after a restart would take its
    /// stage budget from the shipped roles alone and miss the rounds a person's own role was given.
    /// Raised by codex on this story's second code round.
    /// </remarks>
    [Fact]
    public void ASessionReadBack_RunsAgainstTheCatalogTheServerHasNow()
    {
        using var dir = TempDir.For("coai-resume-");
        var catalog = RoleComposition.Compose([
            new RoleEntry("Requirements", Name: "Requirements", Stage: RoleStages.Result,
                Prompts: [new PromptEntry("req-general")]),
        ]);

        // Written by a server that knew the role, read by one configured with the same catalog.
        new SessionStore(dir).Save(new PersistedSession(
            new SessionState("s1", "D:/repo", "main", new PanelConfig(
                catalog.Roles.ToDictionary(r => r.Id, _ => new RoleGate(3, 5)))),
            []));

        var loaded = new SessionStore(dir, catalog).Load("D:/repo", "main")!;

        loaded.State.Config.Catalog.ById("Requirements").Should().NotBeNull();
        loaded.State.Config.RolesForRound(Stage.CodeReview, round: 3).Should().Contain("Requirements",
            "a role a person defined keeps the rounds it was given across a restart");
    }
}
