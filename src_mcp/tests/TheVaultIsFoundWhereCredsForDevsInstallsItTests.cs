using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// §9.10 of the "feature review" plan: the vault is read where CredsForDevs actually installs its CLI.
/// </summary>
/// <remarks>
/// <para>Found by S0.5's probe on 2026-09-26: the CredsForDevs extension downloads <c>creds.exe</c>
/// into its own global storage (<c>…\Code\User\globalStorage\remsoftdev.creds-for-devs\bin</c>), and
/// the folder it puts on PATH holds only <c>creds-mcp.exe</c>. So a server VS Code launched ran
/// <c>creds</c> from PATH, met nothing, and answered "the `creds` CLI is not installed" — and no
/// <c>api</c> vendor ever got a key.</para>
/// <para>Every test here names its fallback explicitly and runs the FAKE CLI there: a test that let
/// the vault discover this machine's real install would read the person's real vault.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheVaultIsFoundWhereCredsForDevsInstallsItTests : IDisposable
{
    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public TheVaultIsFoundWhereCredsForDevsInstallsItTests()
    {
        FakeCliSteering.Reset();
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"grok": "sk-live"}""");
        // A current creds CLI: its --help names the stdin marker, so it is given the key.
        Environment.SetEnvironmentVariable("FAKECLI_HELP_STDOUT", "creds config -  (" + KeyVault.StdinMarker + ")");
    }

    public void Dispose()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_EXIT", "FAKECLI_STDERR", "FAKECLI_HELP_STDOUT"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public async Task A_creds_missing_from_PATH_is_read_from_the_extensions_own_folder()
    {
        var vault = new KeyVault(new ProcessLauncher(), "creds-binary-that-is-not-on-path", [FakeCliExe]);

        var keys = await vault.ReadFromConfigurationAsync(VaultConfiguration.Holding("cfg-live-abc"), TestContext.Current.CancellationToken);

        keys.Unavailability.Should().BeEmpty("the CLI the extension installed answers when PATH has none");
        keys.Keys["grok"].Should().Be("sk-live");
    }

    [Fact]
    public void Windows_looks_under_APPDATA_for_each_VS_Code_build()
    {
        var places = CredsCli.InstalledByTheExtension(
            name => name == "APPDATA" ? @"C:\Users\me\AppData\Roaming" : null, CredsCli.HostOs.Windows);

        places.Should().Contain(Path.Combine(
            @"C:\Users\me\AppData\Roaming", "Code", "User", "globalStorage", "remsoftdev.creds-for-devs", "bin", "creds.exe"));
        places.Should().Contain(p => p.Contains("Code - Insiders", StringComparison.Ordinal));
        places.Should().OnlyContain(p => p.EndsWith("creds.exe", StringComparison.Ordinal));
    }
}
