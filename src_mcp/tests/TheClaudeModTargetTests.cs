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

    [Fact]
    public async Task AFirstInstall_WritesTheEmbeddedFiles_RegistersTheRoad_AndLeavesNoTraceOfTheSteps()
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("add");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the folder holds exactly the files the binary carries");
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "no temporary folder and no aside is left");
        File.Exists(world.Record()).Should().BeFalse("the install record is removed when the run ends well");
        var settings = Settings(world);
        settings["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(world.ModDir(), "the road of s1: the variable road");
        settings["pluginConfigs"]!["coai-band"]!["options"]!["coaiPath"]!.GetValue<string>().Should().Be(world.Binary);
    }

    [Fact]
    public void TheEmbeddedFiles_AreTheFilesTheModLoads_SoADriftBetweenTheFolderAndTheBinaryIsCaught()
    {
        var mod = Path.Combine(ProductionSources.RepositoryRoot(), "mods", "coai-band");
        var onDisk = new List<string> { ".claude-plugin/plugin.json", "types/index.d.ts" };
        onDisk.AddRange(Directory.GetFiles(Path.Combine(mod, "hooks")).Select(file => "hooks/" + Path.GetFileName(file)));

        ClaudeMod.EmbeddedFiles.Keys.Order(StringComparer.Ordinal).Should().Equal(onDisk.Order(StringComparer.Ordinal), "a new file under hooks/ must be embedded in CoaiMcp.csproj too");
        foreach (var (relative, bytes) in ClaudeMod.EmbeddedFiles)
        {
            File.ReadAllBytes(Path.Combine(mod, relative.Replace('/', Path.DirectorySeparatorChar))).Should().Equal(bytes, relative);
        }

        var modules = JsonDocument.Parse(File.ReadAllText(Path.Combine(mod, "hooks", "hooks.json"))).RootElement.GetProperty("modules").EnumerateArray().Select(one => one.GetString()!);
        modules.Should().OnlyContain(module => ClaudeMod.EmbeddedFiles.ContainsKey("hooks/" + module.TrimStart('.', '/')), "the module the plugin names is carried");
    }

    [Fact]
    public async Task AnUpgrade_OverAFolderThatHoldsFiles_ReplacesItWhole_NoAsideNoTemporaryFolder()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        ModWorld.TreeHash(world.ModDir()).Should().NotBe(ModWorld.EmbeddedHash(), "positive control: the old folder differs");

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("update", "the files are old, though the path is the same");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        Directory.Exists(Path.Combine(world.ModDir(), "old-sub")).Should().BeFalse();
        world.ModsFolderNames().Should().Equal("coai-band");
    }

    [Fact]
    public async Task ASecondRun_ChangesNothing()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var before = world.HomeHash();

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("none");
        world.HomeHash().Should().Be(before);
    }

    [Fact]
    public async Task ANewBinary_ReplacesThePathInTheModConfig_AndTheFiles()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var another = world.AnotherBinary("opt", "coai2");

        var (code, output, err) = await world.RunAsync("--binary", another);

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("update");
        Settings(world)["pluginConfigs"]!["coai-band"]!["options"]!["coaiPath"]!.GetValue<string>().Should().Be(another);
        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(world.ModDir(), "the list still holds our folder once");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
    }

    [Fact]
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

    [Fact]
    public async Task ARemoveRun_OnAFreshInstall_LeavesNoModsFolderAndNoKeys()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        (await world.RunAsync("--remove")).Code.Should().Be(0);

        Directory.Exists(world.ModsDir()).Should().BeFalse();
        var settings = Settings(world);
        settings["env"].Should().BeNull();
        settings["pluginConfigs"].Should().BeNull();
    }

    [Theory]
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

    [Fact]
    public async Task AModFolderThatIsALink_IsRefusedToo()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var world = InstallWorld.Create(codex: false);
        var elsewhere = Path.Combine(world.Root, "elsewhere2");
        Directory.CreateDirectory(elsewhere);
        Directory.CreateDirectory(world.ModsDir());
        Directory.CreateSymbolicLink(world.ModDir(), elsewhere);

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse");
        Directory.GetFileSystemEntries(elsewhere).Should().BeEmpty();
    }

    [Fact]
    public async Task TheOtherTargetsOfTheSameRun_AreNotHeldBackByTheMod()
    {
        using var world = InstallWorld.Create(codex: false);

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", "mcp").Should().Be("add");
        output.Action("claude", "hook").Should().Be("add");
        output.Action("claude", Mod).Should().Be("add");
        JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["SessionStart"].Should().NotBeNull("the hook shares the file and is still there");
    }

    [Fact]
    public void TheTargetsOfClaude_AreTheMcpEntryTheHooksAndTheMod_InThatOrder()
    {
        InstallTargets.For(Client.Claude).Select(target => target.Kind).Should().Equal("mcp", "hook", "ask-hook", "mod");
    }

    [Theory]
    [InlineData("{\"env\": {}, \"env\": {}}", "env")]
    [InlineData("{\"env\": {\"CLAUDE_CODE_PLUGIN_DIRS\": \"/a\", \"CLAUDE_CODE_PLUGIN_DIRS\": \"/b\"}}", "env.CLAUDE_CODE_PLUGIN_DIRS")]
    [InlineData("{\"pluginConfigs\": {}, \"pluginConfigs\": {}}", "pluginConfigs")]
    [InlineData("{\"pluginConfigs\": {\"coai-band\": {}, \"coai-band\": {}}}", "pluginConfigs.coai-band")]
    [InlineData("{\"pluginConfigs\": {\"coai-band\": {\"options\": {\"coaiPath\": \"/a\", \"coaiPath\": \"/b\"}}}}", "pluginConfigs.coai-band.options.coaiPath")]
    public async Task ASettingsFileWithAKeyTheModReadsTwice_IsRefused_BecauseClaudeReadsTheLastAndTheInstallerWouldChangeTheFirst(string settings, string key)
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, settings);

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse");
        output.Target("claude", Mod).GetProperty("reason").GetString().Should().Contain($"{key} appears twice");
        world.ClaudeSettingsText.Should().NotContain(world.ModDir(), "the mod folder was never listed");
        Directory.Exists(world.ModsDir()).Should().BeFalse("no folder was made");
    }

    [Fact]
    public async Task ASettingsFileThatHoldsOnlyAByteOrderMarkAndWhiteSpace_IsTakenAsBlank_AndKeepsItsMark()
    {
        using var world = InstallWorld.Create(codex: false);
        Directory.CreateDirectory(Path.GetDirectoryName(world.ClaudeSettings)!);
        File.WriteAllBytes(world.ClaudeSettings, [0xEF, 0xBB, 0xBF, (byte)' ', (byte)'\n']);

        var (_, output, err) = await world.RunAsync("--binary", world.Binary);

        // Only the mod target is judged here: the two hook targets read the file with their own reader, which refuses such a file without a write (a follow-up in the E3 todo).
        output.Action("claude", Mod).Should().Be("add", "a file with nothing of ours gets the registration added");
        File.ReadAllBytes(world.ClaudeSettings).Take(3).Should().Equal(new byte[] { 0xEF, 0xBB, 0xBF }, "the mark the file had is kept");
        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be(world.ModDir(), err);
        Directory.Exists(world.ModDir()).Should().BeTrue(err);
    }

    [Fact]
    public async Task AShellListOfPluginFolders_IsKeptAsItIs_AnEntryThatEndsInASpaceIncluded()
    {
        using var world = InstallWorld.Create(codex: false);
        world.ShellPluginDirs = "/opt/mods/with-space ";

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/opt/mods/with-space :{world.ModDir()}", "the shell's entry is written back byte for byte, then ours");
    }

    [Fact]
    public void OnNativeWindows_TheModIsSkipped_AndSaysWhy_AndARestorePutsNothingThere()
    {
        var host = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", _ => null }, isWindows: true);
        const string Binary = @"C:\Users\p\AppData\Local\coai\coai-mcp.exe";

        var plan = ClientPlan.Plan(new ClaudeMod(host), host, ConfigRead.None, new PlanInputs(Wanted.Install, Binary, BinaryExplicit: true, IsWindows: true, _ => true), interrupted: null);
        var restore = ClientPlan.Restore(new ClaudeMod(host), host, ConfigRead.None, new McpEntry(Binary, [], new Dictionary<string, string>()), after: null);

        plan.Action.Should().Be(PlanAction.None);
        plan.Reason.Should().Be(ClaudeMod.WindowsSkip, "SPEC decision 3: native Windows is not run, and is said as not run");
        restore.Action.Should().Be(PlanAction.None);
        restore.Reason.Should().Be(ClaudeMod.WindowsSkip);
    }

    [Fact]
    public async Task ARestore_OfAnInstallThatReplacedOldFiles_WritesBackTheEarlierPath_WithTheCurrentFiles()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        var next = world.AnotherBinary("opt", "coai2");
        (await world.RunAsync("--binary", next)).Code.Should().Be(0, "positive control: the install over the old files went through, and its backup holds the entry it found (with the files mark)");

        var (code, output, err) = await world.RunAsync("--restore", "latest");

        code.Should().Be(0, err);
        output.Action("claude", Mod).Should().Be("restore");
        Settings(world)["pluginConfigs"]!["coai-band"]!["options"]!["coaiPath"]!.GetValue<string>().Should().Be(world.Binary, "the path the backup saved is registered again");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the files are the current ones; a restore never writes old files back");
    }
}
