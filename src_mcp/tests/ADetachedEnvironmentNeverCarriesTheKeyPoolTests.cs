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

    [Fact]
    public void TheWindowsBlockOfASpecWithNoEnvironmentIsNone_WhenThereIsNothingToTakeOut()
    {
        WindowsDetach.EnvironmentBlock(Spec(null), new Dictionary<string, string> { ["Path"] = "C:\\bin" }).Should().BeNull();
    }

    [Theory]
    [InlineData("COAI_CLAUDE_KEY_x", true)]
    [InlineData("COAI_CLAUDE_ACCOUNT_x", true)]
    [InlineData("COAI_CLAUDE_KEYS_FILE", true)]
    [InlineData("coai_claude_key_x", true)]
    [InlineData("COAI_CLAUDE", false)]
    [InlineData("COAI_DATA_DIR", false)]
    [InlineData("CLAUDE_CODE_OAUTH_TOKEN", false)]
    public void TheOneListOfTheKeyPoolNames(string name, bool pool) => ProcessEnvironment.IsPoolKey(name).Should().Be(pool);

    private const string TheList = "src_mcp/runners/Processes/ProcessEnvironment.cs";

    private static readonly Regex LaunchSite = new(@"\bnew\s+ProcessStartInfo\b|\bProcess\s*\.\s*Start\s*\(|\bCreateProcessW?\s*\(");

    /// <summary>The scan of the rule of one road in: the family's prefix is spelled once, and every site of <c>src_mcp</c> that starts a process asks that list.</summary>
    [Fact]
    public void TheKeyPoolPrefixIsSpelledOnce_AndEverySiteThatStartsAProcessAsksIt()
    {
        var spellings = ProductionSources.FilesSpelling("\"COAI_CLAUDE_\"").Keys.ToList();
        var launches = ProductionSources.FilesMatching(LaunchSite).Keys
            .Where(file => file.StartsWith("src_mcp/", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();

        spellings.Should().Equal([TheList], "a second spelling of the family is a second list, and the two drift");
        launches.Should().Equal(["src_mcp/runners/Detach/WindowsDetach.cs", "src_mcp/runners/Processes/ProcessLauncher.cs"],
            "a new site that starts a process builds its environment on its own: it asks ProcessEnvironment.IsPoolKey and is added here, or it goes through ProcessLauncher");
        launches.Where(file => !ProductionSources.CodeOf(file).Contains("IsPoolKey", StringComparison.Ordinal)).Should().BeEmpty("each launch site takes the family out through the one list");
    }

    [Fact]
    public void TheScanStillFindsAKnownCase()
    {
        ProductionSources.JoinedWithText("var prefix = \"COAI_CLAUDE_\";").Should().Contain("\"COAI_CLAUDE_\"");
        LaunchSite.IsMatch(ProductionSources.Joined("var info = new\n   ProcessStartInfo(x);")).Should().BeTrue();
        LaunchSite.IsMatch(ProductionSources.Joined("CreateProcessW (a);")).Should().BeTrue();
        LaunchSite.IsMatch(ProductionSources.Joined("var started = Process.Start(\"tool\", \"arg\");")).Should().BeTrue("a direct Process.Start takes the caller's environment whole");
        LaunchSite.IsMatch(ProductionSources.Joined("var started = System.Diagnostics.Process\n    .Start (info);")).Should().BeTrue("the shape does not hide behind a line break or the namespace");
    }

    [Fact]
    public void ASystemdUnitIsNeverNamedAKeyPoolVariable()
    {
        var arguments = DetachedLauncher.SystemdRunArguments(Spec(new Dictionary<string, string> { ["COAI_CLAUDE_KEY_other"] = "x" }), [.. Caller.Keys]);

        arguments.Should().NotContain(argument => argument.Contains("COAI_CLAUDE_", StringComparison.OrdinalIgnoreCase));
        arguments.Should().Contain("--setenv=COAI_DATA_DIR");
    }
}
