using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The installer's AskUserQuestion hook (epoch 4 E1 s4 t1): ONE group in <c>hooks.PreToolUse</c>, spliced by the shared settings.json code, planned only when the capability record says
/// <c>measured</c>; a group that is not ours is byte for byte as it was; no version of the installed CLI decides anything (ledger entry 1.8).
/// </summary>
public sealed class TheClaudeAskHookTargetTests
{
    private static readonly string[] OurGroupLines = ["--ask-hook"];

    [Fact]
    public async Task OnAFreshHome_OneGroupOfTheContractsShapeIsWritten_AndNoRetiredSessionStartHook()
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("add");
        output.Target("claude", "ask-hook").GetProperty("via").GetString().Should().Contain("hooks.PreToolUse");
        var settings = JsonNode.Parse(world.ClaudeSettingsText)!;
        settings["hooks"]!.AsObject().Select(one => one.Key).Should().Equal(["PreToolUse"], "the retired roles hook (SessionStart) is never written");
        var groups = settings["hooks"]!["PreToolUse"]!.AsArray();
        groups.Should().HaveCount(1, "one own group");
        groups[0]!.AsObject().Select(one => one.Key).Should().Equal("matcher", "hooks");
        groups[0]!["matcher"]!.GetValue<string>().Should().Be("AskUserQuestion");
        var handler = ClaudeHookFixtures.Handlers(groups[0]).Single();
        handler["type"]!.GetValue<string>().Should().Be("command");
        handler["command"]!.GetValue<string>().Should().Be(world.Binary);
        handler["args"]!.AsArray().Select(arg => arg!.GetValue<string>()).Should().Equal(OurGroupLines);
        handler["timeout"]!.GetValue<int>().Should().Be(120);
        File.ReadAllText(Path.Combine(world.BackupFolders.Single(), "manifest.json")).Should().Contain("\"kind\": \"ask-hook\"", "the hook is a line of the manifest, so it can be restored and removed");
    }

    /// <summary>
    /// Everything of ours that Claude Code or Codex starts names the data folder of the run (issue #1206): a handler and a mod option an older coai wrote without one are brought up to date, follow a folder that moves and lose it
    /// when it is reset, and nothing else of the person's file changes.
    /// </summary>
    [Fact]
    public async Task TheHookAndTheBand_FollowTheDataFolderOfTheRun_AndThePersonsOwnHooksStay()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        await Install(world);
        var asBefore = world.ClaudeSettingsText;
        AskArgs(world).Should().Equal(OurGroupLines);

        await Install(world, "/data/one", "side-a");
        AskArgs(world).Should().Equal("--ask-hook", "--data-dir", "/data/one", "--data-side", "side-a");
        BandFolder(world).Should().Be(OperatingSystem.IsWindows() ? (null, null) : ("/data/one", "side-a"));

        await Install(world, "/data/two");
        AskArgs(world).Should().Equal("--ask-hook", "--data-dir", "/data/two");
        BandFolder(world).Should().Be(OperatingSystem.IsWindows() ? (null, null) : ("/data/two", null));

        await Install(world);
        JsonNode.DeepEquals(JsonNode.Parse(world.ClaudeSettingsText), JsonNode.Parse(asBefore)).Should().BeTrue("with no folder the file says what an install without one writes");
        foreach (var line in (string[])["\"NOTE\": \"é<1e5>\"", "\"ratio\": 1e5", """{ "matcher": "Agent|Task", "hooks": [ { "type": "command", "command": "/home/p/.claude/hooks/guard.mjs", "args": ["--strict"] } ] }"""])
        {
            world.ClaudeSettingsText.Should().Contain(line, "the person's own keys and hooks stay byte for byte");
        }

        await Install(world, "/data/one", "side-a");
        (await world.RunAsync("--remove")).Code.Should().Be(0);
        world.ClaudeSettingsText.Should().NotContain("/data/one").And.NotContain("coai-band");
    }

    [Fact]
    public async Task ANewMcpEntryNamesTheDataFolder_AnExistingOneKeepsItsOwn_AndARunByHandFollowsTheServerInUse()
    {
        using var world = InstallWorld.Create();
        var inUse = Path.GetFullPath("/data/in-use");
        world.Put(world.ClaudeJson, new JsonObject
        {
            ["mcpServers"] = new JsonObject
            {
                ["coai"] = new JsonObject
                {
                    ["type"] = "stdio",
                    ["command"] = world.Binary,
                    ["args"] = new JsonArray(),
                    ["env"] = new JsonObject { ["COAI_DATA_DIR"] = inUse, ["COAI_DATA_SIDE"] = "side-a" },
                },
            },
        }.ToJsonString());

        await Install(world);

        JsonNode.Parse(world.ClaudeJsonText)!["mcpServers"]!["coai"]!["env"]!["COAI_DATA_DIR"]!.GetValue<string>().Should().Be(inUse);
        AskArgs(world).Should().Equal("--ask-hook", "--data-dir", "/data/in-use", "--data-side", "side-a");
        var codex = ((ConfigRead.Found)CodexMcp.ReadFile(world.CodexTomlText)).Entry!;
        codex.Env.Should().Equal(new Dictionary<string, string> { ["COAI_DATA_DIR"] = inUse, ["COAI_DATA_SIDE"] = "side-a" });

        using var fresh = InstallWorld.Create(codex: false);
        await Install(fresh, "/data/chosen");
        JsonNode.Parse(fresh.ClaudeJsonText)!["mcpServers"]!["coai"]!["env"]!["COAI_DATA_DIR"]!.GetValue<string>().Should().Be(Path.GetFullPath("/data/chosen"));
    }

    private static async Task Install(InstallWorld world, string? folder = null, string? side = null)
    {
        (world.DataDir, world.DataSide) = (folder is null ? null : Path.GetFullPath(folder), side);
        var (code, _, err) = await world.RunAsync("--binary", world.Binary);
        code.Should().Be(0, err);
    }

    /// <summary>The arguments of our one handler, a folder as this test wrote it (on Windows a full path gets the drive).</summary>
    private static IEnumerable<string> AskArgs(InstallWorld world) =>
        JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.AsArray().SelectMany(group => ClaudeHookFixtures.Handlers(group))
            .Select(handler => handler!["args"]!.AsArray().Select(arg => arg!.GetValue<string>()).ToList()).Single(args => args[0] == "--ask-hook").Select(AsWritten);

    private static string AsWritten(string arg) => arg.IndexOf("data", StringComparison.Ordinal) is 3 && OperatingSystem.IsWindows() ? arg[2..].Replace('\\', '/') : arg;

    private static (string? Folder, string? Side) BandFolder(InstallWorld world)
    {
        var options = JsonNode.Parse(world.ClaudeSettingsText)!["pluginConfigs"]?["coai-band"]?["options"];

        return (options?["dataDir"]?.GetValue<string>(), options?["dataSide"]?.GetValue<string>());
    }
}
