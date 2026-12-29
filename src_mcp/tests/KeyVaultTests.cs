using Xunit;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;

namespace CoaiMcp.Tests;

[Collection("fakecli-env")]
public sealed class KeyVaultProcessTests : IDisposable
{
    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public KeyVaultProcessTests()
    {
        FakeCliSteering.Reset();
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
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
}

/// <summary>
/// A layered configuration that holds only the vault's config key — what the vault tests hand
/// <see cref="KeyVault.ReadFromConfigurationAsync"/>, the one public read.
/// </summary>
internal static class VaultConfiguration
{
    public static Func<string, string?> Holding(string? configKey) =>
        name => name == KeyVault.KeyVariable ? configKey : null;
}
