using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The coai mod beside agent-models, in both install orders, on the road of s1 (v2 epoch 4, E3 s3 t2). The road these tests run is B: <c>env.CLAUDE_CODE_PLUGIN_DIRS</c> in <c>settings.json</c>
/// (<c>RESULTS_s1_install_road.md</c>, runs B1 and B2). Every test uses a scratch home: the world is a temp folder, and the Windows case is text only.
/// </summary>
/// <remarks>
/// <para>The vendor's <c>claude plugin marketplace add</c> + <c>claude plugin install agent-models@dew-flow-mods</c> is not run (no real CLI, no network). It is stood in for by what the measure found it writes into
/// <c>settings.json</c>: <c>enabledPlugins["agent-models@dew-flow-mods"] = true</c> and <c>extraKnownMarketplaces["dew-flow-mods"]</c>, with every other key kept where it was.</para>
/// </remarks>
public sealed class TheClaudeModKeepsOtherModsTests
{
    /// <summary>The road these tests run (s1 t1): the variable road, not a marketplace entry.</summary>
    private const string Road = "B: env.CLAUDE_CODE_PLUGIN_DIRS";

    private const string AgentModelsKey = "agent-models@dew-flow-mods";

    /// <summary>What the vendor install writes for agent-models, as the measure saw it (B2).</summary>
    private const string AgentModelsSettings = """
        {
          "enabledPlugins": { "agent-models@dew-flow-mods": true },
          "extraKnownMarketplaces": { "dew-flow-mods": { "source": { "source": "github", "repo": "owner/dew_flow_mods" } } }
        }
        """;

    private static JsonNode Settings(InstallWorld world) => JsonNode.Parse(world.ClaudeSettingsText)!;

    private static void BothAreRegistered(InstallWorld world)
    {
        var settings = Settings(world);
        settings["enabledPlugins"]![AgentModelsKey]!.GetValue<bool>().Should().BeTrue($"agent-models stays enabled ({Road})");
        settings["extraKnownMarketplaces"]!["dew-flow-mods"]!["source"]!["repo"]!.GetValue<string>().Should().Be("owner/dew_flow_mods");
        settings["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Split(world.Host().PluginDirsDelimiter).Should().Contain(world.ModDir(), $"coai is registered ({Road})");
        settings["pluginConfigs"]!["coai-band"]!["options"]!["coaiPath"]!.GetValue<string>().Should().Be(world.Binary);
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AgentModelsFirst_ThenCoai_BothAreRegistered_OnTheVariableRoad()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, AgentModelsSettings);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        BothAreRegistered(world);
        var enabled = world.ClaudeSettingsText.IndexOf("\"enabledPlugins\": { \"agent-models@dew-flow-mods\": true }", StringComparison.Ordinal);
        enabled.Should().BeGreaterThan(-1, "the lines of the other mod are as its installer wrote them, byte for byte");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task CoaiFirst_ThenAStandInOfTheAgentModelsInstall_BothAreRegistered_AndASecondCoaiRunChangesNothing()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        // The vendor install rewrites settings.json and keeps the env block as it was (B1): the stand-in adds the two keys beside ours.
        var ours = Settings(world).AsObject();
        var enabled = JsonNode.Parse("""{ "agent-models@dew-flow-mods": true }""");
        var markets = JsonNode.Parse("""{ "dew-flow-mods": { "source": { "source": "github", "repo": "owner/dew_flow_mods" } } }""");
        ours["enabledPlugins"] = enabled;
        ours["extraKnownMarketplaces"] = markets;
        world.Put(world.ClaudeSettings, ours.ToJsonString());

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "mod").Should().Be("none", "ours is still registered after the other mod's install");
        BothAreRegistered(world);
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AnEntryThatWasInTheList_StaysByteForByte_WhateverItLooksLike()
    {
        using var world = InstallWorld.Create(codex: false);
        const string Weird = "~/dev mods/my mod:/abs/ok";
        world.Put(world.ClaudeSettings, $$"""{ "env": { "CLAUDE_CODE_PLUGIN_DIRS": "{{Weird}}" } }""");

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var value = Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>();
        value.Should().StartWith(Weird + world.Host().PluginDirsDelimiter);
        value.Should().EndWith(world.ModDir());
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("/a/b", "/a/b|")]
    [InlineData("/a/b|", "/a/b|")]
    public void TheAppendUsesTheDelimiter_WithNoEmptyEntryLeftBehind(string existing, string prefix)
    {
        var host = InstallHost.From(name => name == "HOME" ? "/home/scratch" : null, isWindows: false);
        var delimiter = host.PluginDirsDelimiter.ToString();
        var original = Encoding.UTF8.GetBytes($$"""{ "env": { "CLAUDE_CODE_PLUGIN_DIRS": "{{existing.Replace("|", delimiter)}}" } }""");

        var written = Encoding.UTF8.GetString(ClaudeModSettings.Register(original, host, "/home/scratch/coai-mcp"));

        var value = JsonNode.Parse(written)!["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>();
        value.Should().Be(prefix.Replace("|", delimiter) + host.ClaudeModDir);
    }

    [Fact]
    public void TheWindowsCase_UsesTheWindowsDelimiter_AndAPathWithASpace()
    {
        var env = new Dictionary<string, string?> { ["USERPROFILE"] = @"C:\Users\Test User", ["HOME"] = null };
        var host = InstallHost.From(name => env.GetValueOrDefault(name), isWindows: true);
        host.PluginDirsDelimiter.Should().Be(';');
        host.ClaudeModDir.Should().Be(@"C:\Users\Test User\.claude\mods\coai-band");
        const string Other = @"C:\mods\other mod";
        var original = Encoding.UTF8.GetBytes("{ \"env\": { \"CLAUDE_CODE_PLUGIN_DIRS\": \"" + Other.Replace("\\", "\\\\") + "\" } }");
        const string Coai = @"C:\Program Files\coai\coai-mcp.exe";

        var registered = ClaudeModSettings.Register(original, host, Coai);

        var node = JsonNode.Parse(Encoding.UTF8.GetString(registered))!;
        node["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(Other + ";" + host.ClaudeModDir);
        node["pluginConfigs"]!["coai-band"]!["options"]!["coaiPath"]!.GetValue<string>().Should().Be(Coai);
        ClaudeModSettings.Read(Encoding.UTF8.GetString(registered), host).Should().Be(new ClaudeModSettings.State(true, Coai));

        var removed = JsonNode.Parse(Encoding.UTF8.GetString(ClaudeModSettings.Unregister(registered, host)))!;
        removed["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(Other, "the other entry stays, with the same delimiter rules");
        removed["pluginConfigs"].Should().BeNull();
    }

    [Fact]
    public void ARegisterThenAnUnregister_OfAFileWithOtherKeysAndOddSpacing_ReturnsTheBytesItStartedWith()
    {
        var host = InstallHost.From(name => name == "HOME" ? "/home/scratch" : null, isWindows: false);
        var original = Encoding.UTF8.GetBytes("{\r\n\t\"model\":   \"opus\" ,\r\n\t\"hooks\": {\"SessionStart\":[]}\r\n}\r\n");

        var back = ClaudeModSettings.Unregister(ClaudeModSettings.Register(original, host, "/x/coai-mcp"), host);

        Encoding.UTF8.GetString(back).Should().Be(Encoding.UTF8.GetString(original));
    }
}
