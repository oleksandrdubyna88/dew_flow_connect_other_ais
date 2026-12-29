using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation launch carries the row's vault key exactly when the row authenticates with one — an api row, or a
/// codex row on somebody else's endpoint (research/PLAN_one_model_catalog.md, epic 2, story 3).
/// </summary>
/// <remarks>
/// A claude or plain codex consultant keeps its CLI's own sign-in, as it always has: handing it a key from the vault
/// would quietly move it from the person's subscription to per-token billing.
/// </remarks>
public sealed class AConsultantIsHandedItsRowsKeyTests
{
    private static readonly VaultKeys Vault = new(
        new Dictionary<string, string> { ["openrouter"] = "sk-or", ["qwen"] = "sk-qw", ["claude"] = "sk-ant", ["codex"] = "sk-oa" }, string.Empty);

    private static string KeyFor(ProviderSettings row) =>
        ConsultantTurnInputs.Settings(row, row.Model, TimeSpan.FromMinutes(5), new PanelSettings { DataDir = "D:/data" }, Vault).ApiKey;

    [Theory]
    [InlineData("claude", "claude")]
    [InlineData("codex", "codex")]
    public void ACliOnItsOwnService_KeepsItsSignIn(string id, string runtime)
    {
        KeyFor(new ProviderSettings(id) { Runtime = runtime }).Should().BeEmpty("a vault key would move it onto per-token billing");
    }
}
