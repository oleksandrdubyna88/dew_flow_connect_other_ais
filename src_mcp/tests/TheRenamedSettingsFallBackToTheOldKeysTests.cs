using System.Diagnostics;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>COAI_CONS_*</c> and <c>COAI_CONSASK_*</c> are the names of what v1 called <c>COAI_CONSULT_*</c> and <c>COAI_QCONSULT_*</c>
/// (v2 E3.S3 t2). The server reads the new name; an unset new key falls back to the old one; when both are set the new one wins.
/// </summary>
[Collection("fakecli-env")] // the server child inherits our env; keep FAKECLI_* quiet around it
public sealed class TheRenamedSettingsFallBackToTheOldKeysTests
{
    private static Func<string, string?> Env(params (string Name, string Value)[] rows) =>
        name => rows.FirstOrDefault(row => row.Name == name) is { Name.Length: > 0 } found ? found.Value : null;

    private static PanelSettings From(params (string Name, string Value)[] rows) => PanelSettings.FromEnvironment(Env(rows));

    [Fact]
    public void TheOldKeys_AnswerWhileTheNewOnesAreUnset()
    {
        var settings = From(("COAI_CONSULT_TURNS", "2"), ("COAI_CONSULT_CALLS_PER_SESSION", "6"), ("COAI_CONSULT_IDLE_MINUTES", "20"), ("COAI_CONSULT_ENABLED", "0"));

        settings.ConsultTurns.Should().Be(2);
        settings.ConsultCallsPerSession.Should().Be(6);
        settings.ConsultIdle.Should().Be(TimeSpan.FromMinutes(20));
        settings.ConsultEnabled.Should().BeFalse();
    }
}
