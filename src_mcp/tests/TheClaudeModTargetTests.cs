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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    private static InstallHost LinuxHost() => InstallHost.From(name => name switch { "HOME" => "/home/p", _ => null }, isWindows: false);

    private static McpEntry ModEntry(string command, params string[] marks) => new(command, marks, new Dictionary<string, string>());

    [Fact]
    public void AModEntryWithNoPath_IsNeverTakenForAnotherCoaiMcp_EvenWhenAFileNamedCoaiMcpIsInTheCurrentFolder()
    {
        var host = LinuxHost();
        var found = new ConfigRead.Found(ModEntry("coai-mcp", "stopped-run", "registration", "config"), []);
        var inputs = new PlanInputs(Wanted.Install, "/opt/coai/coai-mcp", BinaryExplicit: false, IsWindows: false, _ => true);

        var plan = ClientPlan.Plan(new ClaudeMod(host), host, found, inputs, interrupted: null);

        plan.Action.Should().Be(PlanAction.Update, "an entry with no coai-mcp path names no binary; the placeholder is not a path to look up in the current folder");
        plan.After!.Command.Should().Be("/opt/coai/coai-mcp");
    }

    [Fact]
    public void ARestoreToAStateWithNoRegistrationAndNoPath_IsARemoval()
    {
        var host = LinuxHost();
        var installed = ModEntry("/opt/b/coai-mcp");

        var plan = ClientPlan.Restore(new ClaudeMod(host), host, new ConfigRead.Found(installed, []), ModEntry("coai-mcp", "stopped-run", "registration", "config"), installed);

        plan.Action.Should().Be(PlanAction.Restore);
        plan.After.Should().BeNull("before the install nothing of the mod was listed, so the restore takes it out");
    }

    [Fact]
    public void ARestoreToAStateWhereTheModWasConfiguredButNotListed_NeverTurnsTheModOn()
    {
        var host = LinuxHost();
        var installed = ModEntry("/opt/b/coai-mcp");

        var plan = ClientPlan.Restore(new ClaudeMod(host), host, new ConfigRead.Found(installed, []), ModEntry("/opt/a/coai-mcp", "registration"), installed);

        plan.Action.Should().Be(PlanAction.Restore);
        plan.After.Should().BeNull("the person had the mod turned off (not in CLAUDE_CODE_PLUGIN_DIRS); a restore does not turn it on, it takes ours out");
    }

    [Fact]
    public void ARestoreToALegacyPath_WritesThatPathBack()
    {
        var host = LinuxHost();
        var installed = ModEntry("/opt/b/coai-mcp");

        var plan = ClientPlan.Restore(new ClaudeMod(host), host, new ConfigRead.Found(installed, []), ModEntry("/opt/a/coai-mcp", "legacy-config", "config"), installed);

        plan.Action.Should().Be(PlanAction.Restore);
        plan.After!.Command.Should().Be("/opt/a/coai-mcp", "a legacy coaiPath is a path");
        plan.After.Args.Should().BeEmpty("the marks describe the disk then, never the entry to write");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ASettingsFileWithAnEscapedLoneSurrogateAnywhere_IsRefusedByTheMod_AndTheRunDoesNotCrash()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "{\"note\": \"\\ud800\"}\n"); // the JSON escape, as text

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse");
        output.Target("claude", Mod).GetProperty("reason").GetString().Should().Contain("not valid text");
        Directory.Exists(world.ModsDir()).Should().BeFalse("no folder was made");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ASettingsFileOfOnlyANonBreakingSpace_IsNotBlank_ItIsRefusedAsNotJson()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "\u00a0\n");

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Action("claude", Mod).Should().Be("refuse", "JSON white space is space, tab, CR and LF only; the plan and the write use one test of blank");
        world.ClaudeSettingsText.Should().Be("\u00a0\n");
    }

    [Fact]
    public void ARestoreToAStateWithAnEmptyOlderKey_WritesNoPlaceholder_ItSaysThereIsNoPath()
    {
        var host = LinuxHost();
        var installed = ModEntry("/opt/b/coai-mcp");

        var plan = ClientPlan.Restore(new ClaudeMod(host), host, new ConfigRead.Found(installed, []), ModEntry("coai-mcp", "legacy-config", "config"), installed);

        plan.Action.Should().Be(PlanAction.None);
        plan.Reason.Should().Be(ClaudeMod.NoPathToRestore, "an older key that is empty names no path; the placeholder is never written as one");
    }

    [Fact]
    public void ARestoreAfterAStoppedRun_ComparesTheRegistration_NotTheMarksOfTheRun()
    {
        var host = LinuxHost();

        var plan = ClientPlan.Restore(new ClaudeMod(host), host, new ConfigRead.Found(ModEntry("/opt/b/coai-mcp", "stopped-run", "files"), []), ModEntry("/opt/a/coai-mcp"), ModEntry("/opt/b/coai-mcp"));

        plan.Action.Should().Be(PlanAction.Restore, "the file still holds what the install wrote; a stopped run and old files are not a later change of the registration");
        plan.After!.Command.Should().Be("/opt/a/coai-mcp");
    }

    [Fact]
    public void AStoppedRunBesideAnotherLiveCoaiMcp_IsPutRight_AndThatOtherOneStaysRegistered()
    {
        var host = LinuxHost();
        var found = new ConfigRead.Found(ModEntry("/opt/a/coai-mcp", "stopped-run"), []);
        var inputs = new PlanInputs(Wanted.Install, "/opt/b/coai-mcp", BinaryExplicit: false, IsWindows: false, _ => true);

        var plan = ClientPlan.Plan(new ClaudeMod(host), host, found, inputs, interrupted: null);

        plan.Action.Should().Be(PlanAction.Update, "the apply must run, or its recovery never puts the stopped run right");
        plan.After!.Command.Should().Be("/opt/a/coai-mcp", "the other live coai-mcp stays registered; only --binary moves it");
    }
}
