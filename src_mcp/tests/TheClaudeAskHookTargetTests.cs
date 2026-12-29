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
}
