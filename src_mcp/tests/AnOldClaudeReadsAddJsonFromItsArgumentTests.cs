using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// 2.0 release blocker (the owner's Windows hand check, 2026-11-24): claude 2.1.310's <c>mcp add-json</c> has no stdin ("&lt;name&gt; &lt;json&gt;" and nothing else; 2.1.331 adds "or - to read it from stdin"),
/// so the one road the installer knew — the JSON on stdin — rolled the target back four times with no reason anywhere. The installer now READS the capability (<c>claude mcp add-json --help</c>, bounded,
/// starts no server) before it writes: stdin when the CLI says so; the JSON as the argument when it does not and the entry holds no environment; a refusal, with a reason, when it does not and the entry
/// holds a value — because no value ever goes on argv. And every target that does not end done carries its reason, in the manifest and in the report.
/// </summary>
public sealed class AnOldClaudeReadsAddJsonFromItsArgumentTests
{
    private const string Sentinel = "sentinel-secret-7f3a9c";

    private const string OldVersion = "2.1.310";

    private static string StdinRefusal(string version) => $"claude {version} cannot read `mcp add-json` from stdin; update Claude Code (claude update)";

    private static JsonObject ManifestTarget(InstallWorld world, string cli = "claude", string kind = "mcp") =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(world.BackupFolders.Single(), "manifest.json")))!["targets"]!.AsArray()
            .Select(node => node!.AsObject()).Single(one => one["cli"]!.GetValue<string>() == cli && one["kind"]!.GetValue<string>() == kind);

    /// <summary>On Windows the world's claude stand-in is a <c>claude.cmd</c> shim, and the argument road is refused for a shim by design (the test below, and AClaudeEntryNeverReachesACommandLineItCannotTrustTests): what these scenarios assert is the POSIX road.</summary>
    private static void NoShim() => Assert.SkipWhen(OperatingSystem.IsWindows(), "the stand-in claude is a .cmd shim here, and the argument road is refused for a shim");

    private static IEnumerable<string> AddJsonCalls(InstallWorld world) =>
        world.Calls.Where(line => line.StartsWith("claude mcp add-json ", StringComparison.Ordinal) && !line.Contains(" --help | ", StringComparison.Ordinal));

    [Fact]
    public async Task AnOldHelp_AndNoEnvironment_WritesTheEntryThroughTheArgument()
    {
        NoShim();
        using var world = InstallWorld.Create(codex: false);
        world.Steer(Client.Claude, oldAddJson: true, version: OldVersion);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Result("claude").Should().Be("changed");
        InstallOutput.ClaudeEntry(world.ClaudeJsonText)!["command"]!.GetValue<string>().Should().Be(world.Binary);
        world.Calls.Should().Contain(line => line.StartsWith("claude mcp add-json --help | ", StringComparison.Ordinal), "the capability is READ before anything is written");
        var add = AddJsonCalls(world).Single();
        add.Should().Contain("add-json --scope user coai {").And.NotContain("coai - |", "the old CLI has no stdin form");
        world.Calls.Should().NotContain(line => line.StartsWith("claude mcp get") || line.StartsWith("claude mcp list"));
        ManifestTarget(world)["state"]!.GetValue<string>().Should().Be("verified");
    }

    [Fact]
    public async Task AnOldHelp_AndAnEnvironmentValue_IsRefusedWithTheReason_NothingIsRun_AndNoValueIsOnArgv()
    {
        NoShim();
        using var world = InstallWorld.Create(codex: false);
        world.Steer(Client.Claude, oldAddJson: true, version: OldVersion);
        var before = $$"""
            { "numStartups": 3, "mcpServers": { "coai": { "type": "stdio", "command": "/old/coai/versions/1.0.0/coai-mcp", "args": ["--x"], "env": { "COAI_DATA_DIR": "/data/coai", "COAI_API_TOKEN": "{{Sentinel}}" } } } }
            """;
        world.Put(world.ClaudeJson, before);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(78, err);
        output.Result("claude").Should().Be("refused");
        output.Target("claude", "mcp").GetProperty("reason").GetString().Should().Be(StdinRefusal(OldVersion));
        output.Client("claude").GetProperty("reason").GetString().Should().Contain(StdinRefusal(OldVersion));
        world.ClaudeJsonText.Should().Be(before, "a refused target leaves the file as it was");
        world.Calls.Should().NotContain(line => line.StartsWith("claude mcp remove", StringComparison.Ordinal), "the old entry is not removed when the new one cannot be added");
        AddJsonCalls(world).Should().BeEmpty();
        world.Calls.Should().NotContain(line => line.Contains(Sentinel) || line.Contains("/data/coai"), "no environment value is ever in argv");
        output.ToString().Should().NotContain(Sentinel);
        err.Should().NotContain(Sentinel);
        var line = ManifestTarget(world);
        line["state"]!.GetValue<string>().Should().Be("refused");
        line["reason"]!.GetValue<string>().Should().Be(StdinRefusal(OldVersion));
    }

    [Fact]
    public async Task ANewHelp_KeepsTheStdinRoad_EvenWithAnEnvironment()
    {
        using var world = InstallWorld.Create(codex: false);
        InstallOutput.WithOldEntries(world);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        var add = AddJsonCalls(world).Single();
        add.Should().Contain("add-json --scope user coai - |", "stdin supported: today's road, unchanged").And.NotContain("/data/coai");
        InstallOutput.ClaudeEntry(world.ClaudeJsonText)!["env"]!["COAI_DATA_DIR"]!.GetValue<string>().Should().Be("/data/coai");
    }

    [Fact]
    public async Task AFailingAdd_LeavesItsReasonInTheManifestAndTheReport_WithNoValueInIt()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Steer(Client.Claude, fail: "add-json", echo: true);
        world.Put(world.ClaudeJson, $$"""
            { "mcpServers": { "coai": { "type": "stdio", "command": "/old/coai/versions/1.0.0/coai-mcp", "args": ["--x"], "env": { "COAI_API_TOKEN": "{{Sentinel}}" } } } }
            """);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(74, err);
        var reported = output.Target("claude", "mcp").GetProperty("reason").GetString()!;
        reported.Should().Contain("`claude mcp add-json` exited 1").And.Contain("fake claude: add-json failed").And.NotContain(Sentinel);
        var line = ManifestTarget(world);
        line["state"]!.GetValue<string>().Should().BeOneOf("rolledBack", "failed");
        line["reason"]!.GetValue<string>().Should().Contain("`claude mcp add-json` exited 1").And.Contain("fake claude: add-json failed").And.NotContain(Sentinel);
        err.Should().NotContain(Sentinel).And.Contain("fake claude: add-json failed", "the same reason reaches the terminal of a person who ran the mode by hand");
    }
}
