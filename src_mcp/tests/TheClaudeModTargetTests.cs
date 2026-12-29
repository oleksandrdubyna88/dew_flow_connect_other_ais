using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Claude mod as an install target (v2 epoch 4, E3 s3 t1): the mod's files are carried in the binary, written to <c>&lt;claude dir&gt;/mods/coai-band</c> and registered by the road B of the measure
/// (<c>env.CLAUDE_CODE_PLUGIN_DIRS</c> holds our folder; <c>pluginConfigs["coai-band"].options.coaiPath</c> holds the full path of <c>coai-mcp</c>). The subject is the real installer over real files in a scratch home;
/// the vendor CLIs are the only doubles.
/// </summary>
public sealed class TheClaudeModTargetTests
{
    private const string Mod = "mod";

    private static JsonNode Settings(InstallWorld world) => JsonNode.Parse(world.ClaudeSettingsText)!;

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ARemoveRun_TakesOutOurEntryAndOurFolderOnly()
    {
        using var world = InstallWorld.Create(codex: false);
        const string Other = "/opt/other-mod";
        world.Put(world.ClaudeSettings, $$"""
            {
              "theme": "dark",
              "env": { "EDITOR": "vim", "CLAUDE_CODE_PLUGIN_DIRS": "{{Other}}" },
              "pluginConfigs": { "other-mod": { "key": "v" } }
            }
            """);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.CreateDirectory(Path.Combine(world.ModsDir(), "someone-elses-mod"));
        File.WriteAllText(Path.Combine(world.ModsDir(), "someone-elses-mod", "keep.txt"), "keep");
        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(Other + world.Host().PluginDirsDelimiter + world.ModDir());

        var (code, output, err) = await world.RunAsync("--remove");

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("remove");
        Directory.Exists(world.ModDir()).Should().BeFalse();
        File.ReadAllText(Path.Combine(world.ModsDir(), "someone-elses-mod", "keep.txt")).Should().Be("keep");
        var settings = Settings(world);
        settings["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(Other, "the entry that was there stays");
        settings["env"]!["EDITOR"]!.GetValue<string>().Should().Be("vim");
        settings["pluginConfigs"]!["other-mod"]!["key"]!.GetValue<string>().Should().Be("v");
        settings["pluginConfigs"]!.AsObject().ContainsKey("coai-band").Should().BeFalse();
    }

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("{\"env\": []}")]
    [InlineData("{\"env\": {\"CLAUDE_CODE_PLUGIN_DIRS\": 5}}")]
    [InlineData("{\"pluginConfigs\": \"x\"}")]
    [InlineData("{\"pluginConfigs\": {\"coai-band\": []}}")]
    [InlineData("{ not json")]
    public async Task ASettingsFileThatIsNotTheShapeTheModNeeds_IsRefused_BeforeAnythingIsWritten(string settings)
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, settings);

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse");
        output.Target("claude", Mod).GetProperty("reason").GetString().Should().Contain("settings.json");
        (world.ClaudeSettingsText == settings || ClaudeHookFixtures.WithoutOurHooks(world.ClaudeSettingsText).ToJsonString() == System.Text.Json.Nodes.JsonNode.Parse(settings)!.ToJsonString())
            .Should().BeTrue("the file is as it was, but for the hook group the hook target may add to a file that is an object; a mod key would be a write the refusal let through");
        Directory.Exists(world.ModsDir()).Should().BeFalse("no folder was made");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact]
    public async Task AModsFolderThatIsALinkToAnotherPlace_IsRefused_BeforeAnythingIsWritten()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // a link needs a privilege there; the check is the same LinkTarget read
        }

        using var world = InstallWorld.Create(codex: false);
        var elsewhere = Path.Combine(world.Root, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        Directory.CreateDirectory(Path.GetDirectoryName(world.ModsDir())!);
        Directory.CreateSymbolicLink(world.ModsDir(), elsewhere);

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse");
        output.Target("claude", Mod).GetProperty("reason").GetString().Should().Contain("link");
        Directory.GetFileSystemEntries(elsewhere).Should().BeEmpty("nothing was written through the link");
        world.ClaudeSettingsText.Should().NotContain("coai-band");
    }
}
