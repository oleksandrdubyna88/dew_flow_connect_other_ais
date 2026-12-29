using System.Text.Json;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --host-facts</c> (E1.S2, S-N14; DN10 of <c>todo/PLAN_kimi_and_vibe_on_native_linux.md</c>): one JSON line on stdout — host kind, the kernel banner and whether it was read, each runtime's admission answer,
/// the keyring-session facts as recorded facts — read-only, exit 0, before any transport. It is the product's own reading, to be set beside the facts script's raw one.
/// </summary>
[Collection("console-out")]
public sealed class HostFactsModeTests : IDisposable
{

    private readonly string _data = TempDir.For("coai-host-facts-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    public HostFactsModeTests()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _data);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dirWas);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", _sideWas);
        Directory.Delete(_data, recursive: true);
    }

    private static readonly KeyringSessionFacts NoKeyring = new(false, false, [], KeyringSessionFacts.Read);

    private static HostFactsReport Report(HostKind kind, BannerReading banner, WslGeneration generation, KeyringSessionFacts? keyring = null) =>
        HostFactsReport.Of("coai-mcp 9.9.9", kind, banner, generation, keyring ?? NoKeyring);

    private static async Task<(string Out, int Code)> RunAsync() => await Stdout.OfAsync(() => Program.RunAsync(["--host-facts"]));

    private static JsonElement Parsed(string line) => JsonDocument.Parse(line).RootElement.Clone();
}
