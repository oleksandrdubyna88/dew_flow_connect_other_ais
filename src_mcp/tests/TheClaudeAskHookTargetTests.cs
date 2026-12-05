using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The installer's AskUserQuestion hook (epoch 4 E1 s4 t1): ONE group in <c>hooks.PreToolUse</c>, spliced like the SessionStart handler, planned only when the capability record says
/// <c>measured</c>; a group that is not ours is byte for byte as it was; no version of the installed CLI decides anything (ledger entry 1.8).
/// </summary>
public sealed class TheClaudeAskHookTargetTests
{
    private static readonly string[] OurGroupLines = ["--ask-hook"];

    private static SetupDependencies WithRecord(InstallWorld world, AskHookCapability? record) => world.Deps() with { AskHook = record };

    private static IReadOnlyList<JsonNode> OurGroups(string settings) =>
        [.. (JsonNode.Parse(settings)?["hooks"]?["PreToolUse"] as JsonArray ?? []).Where(group => ClaudeHookFixtures.Handlers(group).Any(ClaudeHookFixtures.IsOurAskHandler))!];

    [Fact]
    public async Task OnAFreshHome_OneGroupOfTheContractsShapeIsWritten_NextToTheSessionStartHandler()
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("add");
        output.Target("claude", "ask-hook").GetProperty("via").GetString().Should().Contain("hooks.PreToolUse");
        var settings = JsonNode.Parse(world.ClaudeSettingsText)!;
        settings["hooks"]!.AsObject().Select(one => one.Key).Should().BeEquivalentTo("SessionStart", "PreToolUse");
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

    [Fact]
    public void TheSpliceCodeIsShared_NotCopied()
    {
        typeof(ClaudeAskHook).BaseType.Should().Be(typeof(ClaudeSettingsHook));
        typeof(ClaudeHook).BaseType.Should().Be(typeof(ClaudeSettingsHook));

        var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Install", "ClaudeAskHook.cs"));
        source.Should().NotContain("JsonSplice").And.NotContain("FileEdit", "the splice and the write are the base class's");
        source.Split('\n').Length.Should().BeLessThan(80, "a target that only names its event, matcher, arguments and timeout");
    }

    [Fact]
    public async Task WithTheRecordMeasured_TheTargetIsPlanned_AndWritten()
    {
        using var world = InstallWorld.Create(codex: false);
        var record = new AskHookCapability(AskHookCapability.Measured, ["auto"], ", ");

        var (code, output, err) = await world.RunAsync(WithRecord(world, record), "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("add");
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1);
    }

    [Theory]
    [InlineData("failed")]
    [InlineData("missing")]
    public async Task WithTheRecordNotMeasured_TheTargetIsSkippedWithTheReason_AndNothingIsWritten(string status)
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, err) = await world.RunAsync(WithRecord(world, AskHookCapability.Off(status)), "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, "a skipped target is not a refusal: " + err);
        output.Action("claude", "ask-hook").Should().Be("none");
        var reason = output.Target("claude", "ask-hook").GetProperty("reason").GetString()!;
        reason.Should().StartWith("skipped:").And.Contain("claude.askHook").And.Contain(status).And.Contain("17.5");
        output.Action("claude", "hook").Should().Be("add", "the SessionStart handler is not held back by the other target");
        world.ClaudeSettingsText.Should().NotContain("PreToolUse").And.NotContain("AskUserQuestion").And.NotContain("--ask-hook");
    }

    [Fact]
    public void WithNoRecordAtAll_TheTargetIsSkipped()
    {
        using var world = InstallWorld.Create(codex: false);
        var plan = ClientPlan.Plan(
            new ClaudeAskHook(),
            InstallHost.From(name => world.Env.GetValueOrDefault(name), OperatingSystem.IsWindows()),
            new ClaudeAskHook().Read(null),
            new PlanInputs(Wanted.Install, world.Binary, true, OperatingSystem.IsWindows(), File.Exists),
            null);

        plan.Action.Should().Be(PlanAction.None);
        plan.Reason.Should().StartWith("skipped:").And.Contain("missing");
    }

    [Fact]
    public void TheRecordOfTheBinary_IsMeasured_SoTheDefaultRunWritesTheGroup()
    {
        AskHookSpikeFacts.Capability.IsMeasured.Should().BeTrue("story 1 measured it (shared/install-clients.json)");
        ClaudeAskHook.SkipReason(AskHookSpikeFacts.Capability).Should().BeEmpty();
    }

    [Fact]
    public async Task AGroupOfPreToolUseThatIsNotOurs_IsByteForByteAsItWas_AndOursComesFirst()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        var after = world.ClaudeSettingsText;
        var groups = JsonNode.Parse(after)!["hooks"]!["PreToolUse"]!.AsArray();
        groups.Should().HaveCount(2);
        groups[0]!["matcher"]!.GetValue<string>().Should().Be("AskUserQuestion", "a new first item, as the SessionStart handler is");
        groups[1]!["matcher"]!.GetValue<string>().Should().Be("Agent|Task");
        const string Foreign = """      { "matcher": "Agent|Task", "hooks": [ { "type": "command", "command": "/home/p/.claude/hooks/guard.mjs", "args": ["--strict"] } ] }""";
        after.Should().Contain(Foreign, "the guard's line is byte for byte as the person wrote it");
        ClaudeHookFixtures.AddedLines(ClaudeHookFixtures.Lived, ClaudeHookFixtures.WithoutMod(world)).Should().NotBeEmpty("a diff of added lines only, and it throws if a line of the original is lost");
        ClaudeHookFixtures.WithoutOurs(after).ToJsonString().Should().Be(JsonNode.Parse(ClaudeHookFixtures.Lived)!.ToJsonString());
    }

    [Fact]
    public async Task AGuardWithTheSameMatcherThatIsNotOurs_IsNotTouched_AndANewGroupIsAdded()
    {
        using var world = InstallWorld.Create(codex: false);
        const string Own = """
            {
              "hooks": {
                "PreToolUse": [
                  { "matcher": "AskUserQuestion", "hooks": [ { "type": "command", "command": "/home/p/my-ask-guard", "args": ["--ask-hook"] } ] }
                ]
              }
            }
            """;
        world.Put(world.ClaudeSettings, Own);

        await world.RunAsync("--binary", world.Binary);

        var groups = JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.AsArray();
        groups.Should().HaveCount(2, "a command that is not coai-mcp is not ours, whatever its arguments");
        ClaudeHookFixtures.Handlers(groups[1]).Single()["command"]!.GetValue<string>().Should().Be("/home/p/my-ask-guard");
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1);
    }

    [Fact]
    public async Task ASecondRun_ChangesNothing()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var text = world.ClaudeSettingsText;
        var tree = world.HomeHash();

        var (code, output, _) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0);
        output.Action("claude", "ask-hook").Should().Be("none");
        world.ClaudeSettingsText.Should().Be(text);
        world.HomeHash().Should().Be(tree);
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1, "a run again never makes a second group");
    }

    [Fact]
    public async Task ANewBinaryPath_ReplacesTheCommandInPlace_AndTheGroupDoesNotMove()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var second = world.AnotherBinary("opt", "second");

        var (code, output, err) = await world.RunAsync("--binary", second);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("update");
        var groups = JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.AsArray();
        groups.Should().HaveCount(2);
        ClaudeHookFixtures.Handlers(groups[0]).Single()["command"]!.GetValue<string>().Should().Be(second);
        ClaudeHookFixtures.Handlers(groups[0]).Single()["timeout"]!.GetValue<int>().Should().Be(120);
        world.ClaudeSettingsText.Should().NotContain(world.BinaryJson, "the old path is gone from the file").And.Contain(InstallWorld.Escaped(second));
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1, "moved, not doubled");
    }

    [Fact]
    public async Task TheFileIsReadAgainBeforeTheRename_ASecondWritersChangeIsKept()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        var other = ClaudeHookFixtures.Lived.Replace("\"model\": \"opus\"", "\"model\": \"sonnet\"");
        var changed = false;
        var faults = new InstallFaults((_, _, _) => { }, (file, attempt) =>
        {
            if (!changed && file == world.ClaudeSettings)
            {
                changed = true;
                File.WriteAllText(file, other);
            }
        });

        var (code, output, err) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        changed.Should().BeTrue();
        world.ClaudeSettingsText.Should().Contain("\"model\": \"sonnet\"", "the other writer's change is not lost");
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1);
        output.Action("claude", "ask-hook").Should().Be("add");
    }

    [Fact]
    public async Task ARemoveRun_TakesOutOurGroupOnly_WhateverTheRecordSaysNow()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1);

        var (code, output, err) = await world.RunAsync(WithRecord(world, AskHookCapability.Off("failed")), "setup-clients", "--remove");

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("remove");
        OurGroups(world.ClaudeSettingsText).Should().BeEmpty();
        JsonNode.Parse(world.ClaudeSettingsText)!.ToJsonString().Should().Be(JsonNode.Parse(ClaudeHookFixtures.Lived)!.ToJsonString(), "the file is what it was before the install, as a document");
        world.ClaudeSettingsText.Should().Contain("\"matcher\": \"Agent|Task\"");
    }

    [Fact]
    public async Task ARemoveOnAFreshFile_LeavesNoEmptyContainers()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var (code, _, err) = await world.RunAsync("--remove");

        code.Should().Be(0, err);
        JsonNode.Parse(world.ClaudeSettingsText)!.AsObject().Should().BeEmpty("both of our groups, and the containers that held only them, are gone");
    }

    [Fact]
    public async Task NoVersionOfTheInstalledCliDecidesAnything()
    {
        using var low = InstallWorld.Create(codex: false);
        low.Steer(Client.Claude, version: "1.0.1");
        using var high = InstallWorld.Create(codex: false);
        high.Steer(Client.Claude, version: "99.0.0");

        var (_, lowOut, _) = await low.RunAsync("--binary", low.Binary);
        var (_, highOut, _) = await high.RunAsync("--binary", high.Binary);

        lowOut.Action("claude", "ask-hook").Should().Be("add");
        highOut.Action("claude", "ask-hook").Should().Be("add");
        ClaudeAskHookCodeWithoutComments().Should().NotContainEquivalentOf("version", "no version of the installed CLI is read by the target, the plan or the run of the ask hook (E1S-17)");
    }

    /// <summary>The code lines of the ask hook in the three files that plan it: the whole target file, and the lines of the planner and the run that name the ask hook or its record. Comments are left out.</summary>
    private static string ClaudeAskHookCodeWithoutComments()
    {
        var src = Path.Combine(RepoPaths.Root(), "src_mcp", "src");
        bool Code(string line) => !line.TrimStart().StartsWith("//", StringComparison.Ordinal);
        var target = File.ReadAllLines(Path.Combine(src, "Install", "ClaudeAskHook.cs")).Where(Code);
        var named = new[] { Path.Combine("Install", "ClientPlan.cs"), Path.Combine("Install", "SetupRun.cs"), Path.Combine("Hooks", "AskHookCapability.cs") }
            .SelectMany(file => File.ReadAllLines(Path.Combine(src, file)))
            .Where(line => Code(line) && (line.Contains("AskHook", StringComparison.Ordinal) || line.Contains("askHook", StringComparison.Ordinal)));
        var capability = File.ReadAllLines(Path.Combine(src, "Hooks", "AskHookCapability.cs")).Where(Code);

        return string.Join('\n', target.Concat(named).Concat(capability));
    }

    [Fact]
    public async Task AnInstallThenARemoveThenARestoreWithTheRecordFailed_DoesNotWriteOurGroupBack()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        (await world.RunAsync("--remove")).Code.Should().Be(0);
        world.ClaudeSettingsText.Should().NotContain("AskUserQuestion");

        var (code, output, err) = await world.RunAsync(WithRecord(world, AskHookCapability.Off("failed")), "setup-clients", "--restore", "latest");

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("none", "a restore would write our group back, and the record no longer says the hook is safe (E1S-13)");
        output.Target("claude", "ask-hook").GetProperty("reason").GetString().Should().StartWith("skipped:").And.Contain("failed");
        world.ClaudeSettingsText.Should().NotContain("AskUserQuestion").And.NotContain("--ask-hook");
    }

    [Fact]
    public async Task AnOldGroupInTheFile_WithTheRecordNowFailed_IsSaidToBeStillThere_AndRemoveIsNamed()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var before = world.ClaudeSettingsText;

        var (code, output, err) = await world.RunAsync(WithRecord(world, AskHookCapability.Off("failed")), "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("none");
        var reason = output.Target("claude", "ask-hook").GetProperty("reason").GetString()!;
        reason.Should().StartWith("skipped:").And.Contain("OUR GROUP IS STILL IN settings.json").And.Contain("--remove");
        OurGroups(world.ClaudeSettingsText).Should().HaveCount(1, "the minimum fix tells the person and changes nothing");
        world.ClaudeSettingsText.Should().Be(before);
    }

    [Fact]
    public async Task WithNoOldGroup_TheSkipReasonDoesNotSayAGroupIsInTheFile()
    {
        using var world = InstallWorld.Create(codex: false);

        var (_, output, _) = await world.RunAsync(WithRecord(world, AskHookCapability.Off("failed")), "setup-clients", "--binary", world.Binary);

        output.Target("claude", "ask-hook").GetProperty("reason").GetString().Should().NotContain("STILL IN");
    }

    [Fact]
    public void TheAskHookAlone_OnAFileWithNoHooks_WritesItsOwnEvent_NotSessionStart()
    {
        var target = new ClaudeAskHook();
        var binary = "/opt/coai/coai-mcp";
        var plan = new PlannedTarget(Client.Claude, target.Kind, "settings.json", PlanAction.Add, string.Empty, null, target.NewEntry(binary), [], string.Empty);

        var text = System.Text.Encoding.UTF8.GetString(target.Transform("""{"model":"opus"}"""u8.ToArray(), plan));

        var hooks = JsonNode.Parse(text)!["hooks"]!.AsObject();
        hooks.Select(one => one.Key).Should().Equal(["PreToolUse"], "the ask hook writes under its own event even when no other target made hooks first (E1S-15)");
        target.Read(text).Should().BeOfType<ConfigRead.Found>().Which.Entry.Should().NotBeNull("the read-back finds our group where it was written");
    }

    [Fact]
    public async Task AMalformedPreToolUse_RefusesTheAskHookAlone()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, """{ "hooks": { "PreToolUse": "oops" } }""");

        var (code, output, _) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(78);
        output.Action("claude", "ask-hook").Should().Be("refuse");
        output.Target("claude", "ask-hook").GetProperty("reason").GetString().Should().Contain("hooks.PreToolUse is not a list");
        output.Action("claude", "hook").Should().Be("add", "the SessionStart handler is another event: it is not held back");
        JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.GetValue<string>().Should().Be("oops", "the malformed event is as the person wrote it");
        world.ClaudeSettingsText.Should().NotContain("AskUserQuestion");
    }

    [Fact]
    public async Task ADryRun_WritesNothing_AndNamesTheGroup()
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, _) = await world.RunAsync("--binary", world.Binary, "--dry-run");

        code.Should().Be(0);
        output.Action("claude", "ask-hook").Should().Be("add");
        output.Target("claude", "ask-hook").GetProperty("after").GetProperty("args").EnumerateArray().Select(a => a.GetString()).Should().Equal(OurGroupLines);
        File.Exists(world.ClaudeSettings).Should().BeFalse();
    }
}
