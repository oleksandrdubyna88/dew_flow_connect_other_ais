using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The security rule of the key pool (<c>ProcessEnvironment.IsPoolKey</c>, the one list): no <c>COAI_CLAUDE_*</c> variable reaches ANY child — not on the POSIX roads (<c>ProcessLauncher</c>), not on a <c>systemd-run</c> unit
/// (<c>SystemdEnvironment</c>) and not on Windows, where <c>CreateProcess</c> is given an environment block of its own (<c>WindowsDetach.EnvironmentBlock</c>). The block builder is pure, so the Windows road is proved here.
/// </summary>
public sealed class ADetachedEnvironmentNeverCarriesTheKeyPoolTests
{
    private static DetachSpec Spec(IReadOnlyDictionary<string, string>? environment) =>
        new("coai-mcp.exe", ["--backup"], "C:\\data", "coai-backup-x", 256, environment);

    private static readonly Dictionary<string, string> Caller = new()
    {
        ["Path"] = "C:\\bin",
        ["COAI_CLAUDE_KEY_work"] = "sk-secret-1",
        ["coai_claude_account_work"] = "me@example.com",
        ["COAI_CLAUDE_KEYS_FILE"] = "V:\\keys.env",
        ["COAI_DATA_DIR"] = "C:\\data",
    };

    [Fact]
    public void TheWindowsBlockOfASpecWithAnEnvironmentHasNoKeyPoolVariable_OfTheCallerOrOfTheSpec()
    {
        var spec = Spec(new Dictionary<string, string> { ["COAI_BACKUP_DIR"] = "V:\\b", ["COAI_CLAUDE_KEY_other"] = "sk-secret-2" });

        var block = WindowsDetach.EnvironmentBlock(spec, Caller);

        block.Should().Be("COAI_BACKUP_DIR=V:\\b\0COAI_DATA_DIR=C:\\data\0Path=C:\\bin\0\0");
        block.Should().NotContain("sk-secret").And.NotContain("COAI_CLAUDE_", "a name of the pool, in any letter case, and the spec's own too");
    }

    [Fact]
    public void TheWindowsBlockOfASpecWithNoEnvironmentIsStillBuilt_WhenTheCallerHasAKeyPoolVariable()
    {
        var block = WindowsDetach.EnvironmentBlock(Spec(null), Caller);

        block.Should().Be("COAI_DATA_DIR=C:\\data\0Path=C:\\bin\0\0", "inheriting the caller's own environment would hand the key over");
    }
}
