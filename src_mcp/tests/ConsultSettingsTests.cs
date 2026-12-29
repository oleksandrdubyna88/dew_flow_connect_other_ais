using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The five consult settings as they arrive from the environment — which is also the file the panel
/// writes, since both go through one parser.
/// </summary>
/// <remarks>
/// <para>The defaults are pinned here because the PANEL ships its own copy of them and writes a key
/// only when it differs: a default that moves on one side alone makes a pristine install read one
/// number off the screen while another one runs. <c>consultDefaultsAgree.test.ts</c> is the other
/// half of that guarantee and reads these numbers out of the C#.</para>
/// </remarks>
public sealed class ConsultSettingsTests
{
    private static PanelSettings From(params (string Name, string Value)[] env) =>
        PanelSettings.FromEnvironment(name =>
            env.FirstOrDefault(row => row.Name == name) is { Name.Length: > 0 } found ? found.Value : null);

    [Fact]
    public void TheCapsAreRead_AndNonsenseFallsBackRatherThanReachingZero()
    {
        var configured = From(
            ("COAI_CONS_TURNS", "3"),
            ("COAI_CONS_CALLS_PER_SESSION", "4"),
            ("COAI_CONS_IDLE_MINUTES", "30"));

        configured.ConsultTurns.Should().Be(3);
        configured.ConsultCallsPerSession.Should().Be(4);
        configured.ConsultIdle.Should().Be(TimeSpan.FromMinutes(30));

        // A cap of zero is a feature that refuses every call while the panel shows it switched on,
        // which is the one state nothing on screen could explain.
        var silly = From(
            ("COAI_CONS_TURNS", "0"),
            ("COAI_CONS_CALLS_PER_SESSION", "-2"),
            ("COAI_CONS_IDLE_MINUTES", "half an hour"));

        silly.ConsultTurns.Should().Be(5);
        silly.ConsultCallsPerSession.Should().Be(100);
        silly.ConsultIdle.Should().Be(TimeSpan.FromMinutes(15));
    }

    /// <summary>
    /// A consultant DEFINITION on the wire reaches the settings whole, and the callers it does not
    /// name keep their shipped, legacy-shaped pair.
    /// </summary>
    [Fact]
    public void ADefinitionOnTheWire_ReachesTheSettingsWhole()
    {
        var settings = From(("COAI_CONSULTANTS",
            """{"codex":{"vendor":"claude","runtime":"claude","model":"claude-opus-4-1","baseUrl":"","executablePath":"/usr/local/bin/claude"}}"""));

        settings.Consultants[CallerIdentity.Codex]
            .Should().Equal(new ConsultantChoice("claude", "claude-opus-4-1", "claude", "", "/usr/local/bin/claude"));
        settings.Consultants[CallerIdentity.Claude].Should().Equal(ConsultantRouting.Shipped[CallerIdentity.Claude]);
        settings.ConsultantsUnreadable.Should().BeFalse();
    }
}
