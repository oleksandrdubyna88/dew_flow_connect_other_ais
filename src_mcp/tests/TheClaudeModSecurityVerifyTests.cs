using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The findings of the security verify of E3 (<c>briefs/RESULTS_ep4_e3_security_verify.md</c>) that live in the installer: E3S-1 (the option key Claude Code reads), E3S-3 (the undo of the settings), E3S-4 (the same
/// path that is not current), E3S-6 (the record before each move), E3S-7 (only a folder we made), E3S-8 (the shell's list and the Claude folder) and E3S-11 (raw bytes of the other entries). Each test is red without its fix.
/// </summary>
public sealed class TheClaudeModSecurityVerifyTests
{
    private sealed class Killed : Exception;

    private static JsonNode Settings(InstallWorld world) => JsonNode.Parse(world.ClaudeSettingsText)!;

    private static InstallFaults At(string step, Action beforeThrow, Func<Exception> thrown) => new((cli, kind, state) =>
    {
        if (cli == Client.Claude && kind == ClaudeMod.KindWord && state == step)
        {
            beforeThrow();

            throw thrown();
        }
    });

    // ---------- E3S-1 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S1_ThePathIsWrittenWhereClaudeCodeReadsAModsOptions_PluginConfigsNameOptionsCoaiPath_AndNowhereElse()
    {
        using var world = InstallWorld.Create(codex: false);

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var mod = Settings(world)["pluginConfigs"]!["coai-band"]!.AsObject();
        mod.Select(one => one.Key).Should().Equal("options");
        mod["options"]!.AsObject().Select(one => one.Key).Should().Equal("coaiPath");
        mod["options"]!["coaiPath"]!.GetValue<string>().Should().Be(world.Binary);
        ClaudeModSettings.Read(world.ClaudeSettingsText, world.Host()).Should().Be(new ClaudeModSettings.State(true, world.Binary));
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S1_AnOlderInstallsKeyOneLevelUp_IsMovedIntoOptions_AndEveryOtherKeyStays()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var older = Settings(world).AsObject();
        var oldBlock = new JsonObject { ["coaiPath"] = "/old/place/coai-mcp", ["keep"] = 1, ["options"] = new JsonObject { ["other"] = "x" } };
        older["pluginConfigs"] = new JsonObject { ["z-mod"] = new JsonObject { ["a"] = 1 }, ["coai-band"] = oldBlock };
        world.Put(world.ClaudeSettings, older.ToJsonString());

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "mod").Should().Be("update", "the key of the older install is not where Claude Code reads it");
        var mod = Settings(world)["pluginConfigs"]!["coai-band"]!.AsObject();
        mod.ContainsKey("coaiPath").Should().BeFalse("the key one level up is gone");
        mod["keep"]!.GetValue<int>().Should().Be(1);
        mod["options"]!["other"]!.GetValue<string>().Should().Be("x", "the other options stay");
        mod["options"]!["coaiPath"]!.GetValue<string>().Should().Be(world.Binary);
        Settings(world)["pluginConfigs"]!["z-mod"]!["a"]!.GetValue<int>().Should().Be(1);
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S1_ARemove_TakesOnlyOurOption_AndKeepsTheOtherOptionsOfTheBlock()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var ours = Settings(world).AsObject();
        ours["pluginConfigs"]!["coai-band"]!["options"]!["other"] = "x";
        world.Put(world.ClaudeSettings, ours.ToJsonString());

        (await world.RunAsync("--remove")).Code.Should().Be(0);

        var options = Settings(world)["pluginConfigs"]!["coai-band"]!["options"]!.AsObject();
        options.Select(one => one.Key).Should().Equal("other");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S1_ARemoveOfAFreshInstall_LeavesNoPluginConfigsAndNoOptionsBehind()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Settings(world)["pluginConfigs"]?["coai-band"].Should().NotBeNull("positive control: the install wrote the block the remove must take away");

        (await world.RunAsync("--remove")).Code.Should().Be(0);

        Settings(world).AsObject().ContainsKey("pluginConfigs").Should().BeFalse();
    }

    // ---------- E3S-4 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S4_TheSamePathThatIsNotCurrent_IsUpdated_WithoutBinary()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);

        var (code, output, err) = await world.RunAsync();

        code.Should().Be(0, err);
        output.Action("claude", "mod").Should().Be("update", "the band's own fault text tells the person to run exactly this");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S4_AStoppedRunOfTheSamePath_IsFinishedByAPlainRun()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideMoved, () => { }, () => new Killed())), "setup-clients");
        await dead.Should().ThrowAsync<Killed>("positive control: a plain run does the update, so there is something to stop");
        File.Exists(world.Record()).Should().BeTrue();

        var (code, _, err) = await world.RunAsync();

        code.Should().Be(0, err);
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
    }

    // ---------- E3S-3 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S3_AFileAnotherProgramWroteAfterOurWrite_IsNotOverwrittenByTheUndo()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "{ \"model\": \"opus\" }");
        const string Foreign = "{ \"model\": \"written by another program\" }";
        var faults = At(ClaudeMod.Steps.RegistrationWritten, () => File.WriteAllText(world.ClaudeSettings, Foreign), () => new IOException("injected"));

        var (code, _, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", world.Binary);

        code.Should().NotBe(0);
        world.ClaudeSettingsText.Should().Be(Foreign, "the other program's newer write is not undone with bytes read before it");
        world.ModsFolderNames().Should().BeEmpty("the folders are put back all the same");
    }

    [Fact]
    public async Task E3S3_ASettingsFileWithAPrivateMode_KeepsItAfterAnyFailedStep()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // a mode is a Unix thing; the writer's own rule is tested where it can be seen
        }

        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "{ \"model\": \"opus\", \"env\": { \"ANTHROPIC_API_KEY\": \"not-a-real-key\" } }");
        File.SetUnixFileMode(world.ClaudeSettings, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        var faults = At(ClaudeMod.Steps.RegistrationWritten, () => { }, () => new IOException("injected"));

        var (code, _, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", world.Binary);

        code.Should().NotBe(0);
        File.GetUnixFileMode(world.ClaudeSettings).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead, "the mode is the one the file had; an undo must not widen it");
        ClaudeModSettings.Read(world.ClaudeSettingsText, world.Host()).InDirs.Should().BeFalse("the registration is undone");
    }

    [Fact]
    public void E3S3_TheUndoWritesOnlyWhileTheFileHoldsWhatWeWrote_KeepsTheMode_AndNeverMakesOrDeletesAFile()
    {
        using var folder = TempDir.For("coai-putback-");
        var file = Path.Combine(folder.Path, "settings.json");

        FileEdit.PutBackIfUnchanged(file, [1], [2]).Should().BeFalse("a file that is not there is never made");
        File.Exists(file).Should().BeFalse();

        File.WriteAllBytes(file, [1, 2, 3]);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        }

        FileEdit.PutBackIfUnchanged(file, [9, 9], [7]).Should().BeFalse("the file is not what we wrote");
        File.ReadAllBytes(file).Should().Equal(1, 2, 3);

        FileEdit.PutBackIfUnchanged(file, [1, 2, 3], [4, 5, 6]).Should().BeTrue();
        File.ReadAllBytes(file).Should().Equal(4, 5, 6);
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(file).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        }
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S3_AFailedStepLeavesTheSettingsBytesAsTheyWere_ByteForByte()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "{\r\n\t\"model\":   \"opus\" ,\r\n\t\"ratio\": 1e5\r\n}\r\n");
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        var next = world.AnotherBinary("opt", "coai2");
        byte[]? beforeTheRegistration = null;
        var faults = new InstallFaults((cli, kind, state) =>
        {
            // The hook target of the same run changes the file too (its command follows the binary); what the mod must give back is what it found.
            if (cli == Client.Claude && kind == ClaudeMod.KindWord && state == ClaudeMod.Steps.FolderRenamed)
            {
                beforeTheRegistration = File.ReadAllBytes(world.ClaudeSettings);
            }

            if (cli == Client.Claude && kind == ClaudeMod.KindWord && state == ClaudeMod.Steps.RegistrationWritten)
            {
                throw new IOException("injected");
            }
        });

        (await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next)).Code.Should().NotBe(0);

        beforeTheRegistration.Should().NotBeNull();
        File.ReadAllBytes(world.ClaudeSettings).Should().Equal(beforeTheRegistration, "the raw bytes, not the decoded values");
    }

    // ---------- E3S-6 ----------

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    [InlineData(ClaudeMod.Steps.AsideMovedUnrecorded)]
    [InlineData(ClaudeMod.Steps.FolderRenamedUnrecorded)]
    public async Task E3S6_AStopBetweenAMoveAndTheRecord_LeavesNothingForEver(string window)
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        var next = world.AnotherBinary("opt", "coai2");
        var dead = async () => await world.RunAsync(world.Deps(faults: At(window, () => { }, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        world.ModsFolderNames().Should().Contain(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal), "positive control: the old folder is aside in the window");
        File.ReadAllText(world.Record()).Should().NotContain("\"aside-moved\"", "positive control: the record has not caught up with the disk");

        var (code, _, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "no aside and no temporary folder is left for ever");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        File.Exists(world.Record()).Should().BeFalse();
    }

    // ---------- E3S-7 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S7_AModFolderThatIsNotOurs_IsNeverReplacedMovedOrDeleted()
    {
        using var world = InstallWorld.Create(codex: false);
        Directory.CreateDirectory(world.ModDir());
        File.WriteAllText(Path.Combine(world.ModDir(), "mine.txt"), "the person's own mod");

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Result("claude").Should().Be("refused");
        output.Target("claude", "mod").GetProperty("reason").GetString().Should().Contain("did not make it");
        File.ReadAllText(Path.Combine(world.ModDir(), "mine.txt")).Should().Be("the person's own mod");
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
        ClaudeModSettings.Read(world.ClaudeSettingsText, world.Host()).InDirs.Should().BeFalse("nothing was registered");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S7_ARemoveDoesNotDeleteAFolderWithoutOurMarker_AndLeavesTheRegistrationAsItWas()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        File.Delete(Path.Combine(world.ModDir(), ClaudeMod.MarkerName));
        File.WriteAllText(Path.Combine(world.ModDir(), "mine.txt"), "added by the person");

        var (_, output, _) = await world.RunAsync("--remove");

        output.Result("claude").Should().Be("refused");
        File.ReadAllText(Path.Combine(world.ModDir(), "mine.txt")).Should().Be("added by the person");
        ClaudeModSettings.Read(world.ClaudeSettingsText, world.Host()).Should().Be(new ClaudeModSettings.State(true, world.Binary), "the mod's registration is as it was (the hook and the MCP entry of the same run are removed)");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S7_TheMarkerIsInOurFolder_AndARemoveTakesTheFolderAway()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        ClaudeMod.IsOurs(world.ModDir()).Should().BeTrue();

        (await world.RunAsync("--remove")).Code.Should().Be(0);

        Directory.Exists(world.ModDir()).Should().BeFalse();
    }

    // ---------- E3S-8 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S8a_AListOfFoldersInTheShell_IsWrittenBeforeOurs_SoItIsNotLostWhenTheBlockReplacesIt()
    {
        using var world = InstallWorld.Create(codex: false);
        var delimiter = world.Host().PluginDirsDelimiter;
        world.ShellPluginDirs = $"/shell/one{delimiter}/shell/two";

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/shell/one{delimiter}/shell/two{delimiter}{world.ModDir()}");
        (await world.RunAsync("--remove")).Code.Should().Be(0);
        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/shell/one{delimiter}/shell/two", "the entries the person listed stay");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S8a_AValueTheBlockAlreadyHolds_IsNeverMergedWithTheShells()
    {
        using var world = InstallWorld.Create(codex: false);
        var delimiter = world.Host().PluginDirsDelimiter;
        world.ShellPluginDirs = "/from/the/shell";
        world.Put(world.ClaudeSettings, "{ \"env\": { \"CLAUDE_CODE_PLUGIN_DIRS\": \"/in/the/block\" } }");

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/in/the/block{delimiter}{world.ModDir()}");
    }

    [Theory]
    [InlineData("relative/claude-dir", false)]
    [InlineData("claude-dir", false)]
    [InlineData("/home/p/with:colon/claude", false)]
    [InlineData("/home/p/claude dir", true)]
    [InlineData("/home/p/claude", true)]
    public void E3S8b_TheClaudeFolderMustBeAbsoluteAndHoldNoDelimiter_AtPlanTime(string claudeDir, bool isAllowed)
    {
        var host = InstallHost.From(name => name switch { "HOME" => "/home/p", "CLAUDE_CONFIG_DIR" => claudeDir, _ => null }, isWindows: false);

        (host.ModDirRefusal.Length == 0).Should().Be(isAllowed, host.ModDirRefusal);
        var read = new ClaudeMod(host).Read(null, host);
        (read is ConfigRead.Unreadable).Should().Be(!isAllowed, "the plan reads the host first, so it refuses before any lock or backup");
    }

    [Fact]
    public void E3S8b_OnWindowsTheDelimiterIsASemicolon_AndADriveOrShareIsAbsolute()
    {
        var withSemicolon = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"C:\a;b\claude", _ => null }, isWindows: true);
        var drive = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"D:\config\claude", _ => null }, isWindows: true);
        var share = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"\\server\share\claude", _ => null }, isWindows: true);
        var relative = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"config\claude", _ => null }, isWindows: true);
        var driveRelative = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"C:config\claude", _ => null }, isWindows: true);
        var rootOfCurrentDrive = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"\config\claude", _ => null }, isWindows: true);
        var serverOnly = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => @"\\server", _ => null }, isWindows: true);
        var forwardSlash = InstallHost.From(name => name switch { "USERPROFILE" => @"C:\Users\p", "CLAUDE_CONFIG_DIR" => "D:/config/claude", _ => null }, isWindows: true);

        withSemicolon.ModDirRefusal.Should().Contain(";");
        drive.ModDirRefusal.Should().BeEmpty("a colon after the drive letter is not the delimiter on Windows");
        share.ModDirRefusal.Should().BeEmpty();
        relative.ModDirRefusal.Should().Contain("absolute");
        driveRelative.ModDirRefusal.Should().Contain("absolute", "C:config is relative to the current folder of drive C");
        rootOfCurrentDrive.ModDirRefusal.Should().Contain("absolute", "a path from the root of the current drive depends on that drive");
        serverOnly.ModDirRefusal.Should().Contain("absolute", "a server with no share is not a whole UNC root");
        forwardSlash.ModDirRefusal.Should().BeEmpty("a drive letter, a colon and a forward slash is absolute too");
    }

    // ---------- E3S-11 ----------

    [Fact]
    public void E3S11_TheOtherEntriesOfTheList_KeepTheirRawBytes_ThroughARegisterAndAnUnregister()
    {
        var host = InstallHost.From(name => name == "HOME" ? "/home/scratch" : null, isWindows: false);
        var original = Encoding.UTF8.GetBytes("{ \"env\": { \"CLAUDE_CODE_PLUGIN_DIRS\": \"/a\\u002fb:/caf\\u00e9\\/x\" } }");

        var registered = ClaudeModSettings.Register(original, host, "/home/scratch/coai-mcp");
        var text = Encoding.UTF8.GetString(registered);

        text.Should().Contain("\"/a\\u002fb:/caf\\u00e9\\/x:/home/scratch/.claude/mods/coai-band\"", "the escapes of the other entries are as their owner wrote them");

        var unregistered = Encoding.UTF8.GetString(ClaudeModSettings.Unregister(registered, host));

        unregistered.Should().Contain("\"/a\\u002fb:/caf\\u00e9\\/x\"", "and the way back leaves the value as its owner wrote it");
    }

    [Fact]
    public void E3S11_AnEntryThatIsSpelledAnotherWay_FallsBackToTheDecodedValue_AndOthersStayEqual()
    {
        var host = InstallHost.From(name => name == "HOME" ? "/home/scratch" : null, isWindows: false);
        var original = Encoding.UTF8.GetBytes("{ \"env\": { \"CLAUDE_CODE_PLUGIN_DIRS\": \"/a:\\u002fhome\\u002fscratch/.claude/mods/coai-band:/b\" } }");

        var unregistered = ClaudeModSettings.Unregister(original, host);

        JsonNode.Parse(Encoding.UTF8.GetString(unregistered))!["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be("/a:/b");
    }
}
