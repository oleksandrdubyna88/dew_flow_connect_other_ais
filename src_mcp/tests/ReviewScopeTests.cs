using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A code round is never handed a bare diff.
/// </summary>
/// <remarks>
/// <para>A reviewer given only a diff can say whether the code is defensible; it cannot say
/// whether the code is what was ASKED for. Those are different questions, and the second is the
/// one a gate exists to answer — "this is well written" and "this is what the ticket wanted" come
/// apart constantly, and only the second catches a change that solved the wrong problem
/// beautifully.</para>
/// <para>Nothing enforced it: <c>review_code</c> took <c>planText</c> as an ordinary argument, and
/// an empty string was accepted in silence. The scope a plan round already agreed on was not even
/// kept — so the one place the intent was written down was thrown away between the two stages.</para>
/// </remarks>
public sealed class ReviewScopeTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-scope-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private PanelService Service() =>
        new(new PanelSettings { DataDir = _data }, VaultKeys.None("not configured for this test"), default, new ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);

    private const string Scope = """
        # SCOPE — the retry must not lose the reviewer's own words

        A reviewer that fails is recorded with `outcome` and nothing else, so the round summary
        says "unparseable" without the text that would not parse. Keep the raw answer beside the
        session and name the file in the refusal, so a person can read what was actually returned.
        """;

    [Fact]
    public async Task ACodeRound_WithEveryRoleSwitchedOff_IsRefused_NamingWhatToTick()
    {
        // Asked for on 2026-09-08 with the per-role checkboxes: unticking all four would otherwise
        // start a round with no reviewers in it, and a round nobody answered is counted UNRESOLVED —
        // so it would sit open for ever and the next call would be refused for the wrong reason.
        var allOff = new PanelConfig(
            PanelConfig.CodeRoleNames.ToDictionary(r => r, _ => new RoleGate(1, 5, Enabled: false)));
        var service = new PanelService(
            new PanelSettings { DataDir = _data, Rounds = allOff },
            VaultKeys.None("not configured for this test"), default, new ProcessLauncher(), Serilog.Core.Logger.None, Noticing.None);

        var answer = await service.ReviewCodeAsync("D:/nowhere", "main", "main~1", Scope);

        answer.Should().ContainEquivalentOf("switched off", "the refusal has to say what happened");
        answer.Should().ContainEquivalentOf("Architecture", "and name a box to tick");
        answer.Should().Contain("COAI_ENABLED_", "a Team server has no checkbox to look at");
        answer.Should().NotContain("worktree", "nothing should have been launched to discover this");
    }
}
