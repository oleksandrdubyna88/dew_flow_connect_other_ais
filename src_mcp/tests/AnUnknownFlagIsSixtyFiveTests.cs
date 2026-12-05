using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Scenario 21: an unknown flag is 65 (never 64) — and no run asks a client's <c>mcp get</c> or <c>list</c>. The only PreToolUse hook any run writes is the ONE AskUserQuestion group, and only when the capability record says <c>measured</c> (epoch 4 E1 s4 t2, server.md section 17.5).<</summary>
public sealed class AnUnknownFlagIsSixtyFiveTests
{
    [Theory]
    [InlineData("--nope")]
    [InlineData("--only", "claudx")]
    [InlineData("--only")]
    [InlineData("--binary", "relative/coai-mcp")]
    [InlineData("--remove", "--restore", "latest")]
    [InlineData("--dry-run", "--dry-run")]
    public async Task AWrongRequest_IsAKnownModeRefusingItsArguments_65(params string[] args)
    {
        using var world = InstallWorld.Create();

        var (code, output, err) = await world.RunAsync(args);

        code.Should().Be(65);
        err.Should().NotBeEmpty();
        output.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Undefined);
        world.Calls.Should().BeEmpty();
        Directory.GetFiles(world.Home, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    [Fact]
    public async Task TheLegalClientsAreNamed_WhenOneIsNot()
    {
        using var world = InstallWorld.Create();

        var (_, _, err) = await world.RunAsync("--only", "claudx");

        err.Should().Contain("claude, codex, agy");
    }

    [Fact]
    public async Task AfterEveryKindOfRun_TheOnlyPreToolUseGroupIsTheAskUserQuestionGroup_AndNoClientIsAskedMcpGetOrList()
    {
        using var world = InstallWorld.Create();
        InstallOutput.WithOldEntries(world);
        foreach (var args in new[] { new[] { "--binary", world.Binary }, ["--binary", world.Binary], ["--restore", "latest"], ["--remove"] })
        {
            await world.RunAsync(args);
            AssertOnlyOurGroupInPreToolUse(world);
        }

        world.Calls.Should().NotContain(line => line.Contains(" mcp get ") || line.Contains(" mcp list "), "those start the server for a health check — the files are read instead");
        world.Calls.Should().Contain(line => line.Contains(" mcp "), "positive control: the runs did run commands");
    }

    [Fact]
    public async Task WithTheCapabilityFailedOrAbsent_AfterEveryKindOfRun_NoPreToolUseHookExists()
    {
        foreach (var status in new[] { AskHookCapability.Failed, AskHookCapability.Missing })
        {
            using var world = InstallWorld.Create();
            InstallOutput.WithOldEntries(world);
            var deps = world.Deps() with { AskHook = AskHookCapability.Off(status) };
            foreach (var args in new[] { new[] { "--binary", world.Binary }, ["--binary", world.Binary], ["--restore", "latest"], ["--remove"] })
            {
                await world.RunAsync(deps, "setup-clients", args);
            }

            foreach (var file in Directory.GetFiles(world.Home, "*", SearchOption.AllDirectories))
            {
                File.ReadAllText(file).Should().NotContain("PreToolUse").And.NotContain("AskUserQuestion", status);
            }
        }
    }

    /// <summary>Claude's settings file holds at most the one group of ours in PreToolUse (matcher AskUserQuestion, args --ask-hook), and no event but SessionStart and PreToolUse; no other file of the home folder (but the backups, which keep copies of it) names either.</summary>
    private static void AssertOnlyOurGroupInPreToolUse(InstallWorld world)
    {
        var settings = world.ClaudeSettingsText.Length == 0 ? null : JsonNode.Parse(world.ClaudeSettingsText);
        if (settings?["hooks"] is JsonObject hooks)
        {
            hooks.Select(one => one.Key).Except(["SessionStart", "PreToolUse"]).Should().BeEmpty("no other event was touched");
            foreach (var group in hooks["PreToolUse"] as JsonArray ?? [])
            {
                group!["matcher"]!.GetValue<string>().Should().Be("AskUserQuestion");
                ClaudeHookFixtures.Handlers(group).Should().ContainSingle().Which["args"]![0]!.GetValue<string>().Should().Be("--ask-hook");
            }
        }

        foreach (var file in Directory.GetFiles(world.Home, "*", SearchOption.AllDirectories).Where(file => file != world.ClaudeSettings && !file.StartsWith(world.BackupsDir, StringComparison.Ordinal)))
        {
            File.ReadAllText(file).Should().NotContain("PreToolUse").And.NotContain("AskUserQuestion");
        }
    }
}
