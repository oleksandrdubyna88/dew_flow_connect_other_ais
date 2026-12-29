using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Scenarios 1, 2 and 3 (hook halves) of the installer, v2 E3.S7 t2: a fresh HOME gets ONE handler of the contract's shape; a second run changes nothing; and another tool's hooks, keys and spellings
/// are as they were — the text diff is added lines only. A PreToolUse hook is written by the AskUserQuestion target ONLY (epoch 4 E1 s4 t2, server.md section 17.5): with the capability measured the only
/// PreToolUse group the installer makes is the AskUserQuestion group, and with it failed or absent none is written and the old assertion holds unchanged.
/// </summary>
public sealed class AClaudeHookIsAddedAsLinesTests
{

    [Theory]
    [InlineData(ClaudeHookFixtures.Lived, "a SessionStart list that already holds another tool's group")]
    [InlineData(ClaudeHookFixtures.LivedWithoutSessionStart, "hooks without a SessionStart")]
    [InlineData(ClaudeHookFixtures.LivedWithoutHooks, "no hooks at all")]
    public async Task AnotherToolsHooksAndKeys_AreAsTheyWere_AndTheDiffIsAddedLinesOnly(string fixture, string why)
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, fixture);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err + why);
        var after = world.ClaudeSettingsText;
        ClaudeHookFixtures.WithoutOurs(after).ToJsonString().Should().Be(JsonNode.Parse(fixture)!.ToJsonString(), $"deep-equal but for our group — {why}");
        var added = ClaudeHookFixtures.AddedLines(fixture, ClaudeHookFixtures.WithoutMod(world)); // the mod target of the same run changes its own two keys; this is about the hook
        added.Should().NotBeEmpty();
        string.Join('\n', added).Should().Contain(world.BinaryJson).And.Contain("--roles");
        after.Should().Contain(fixture.Contains("é<1e5>") ? "é<1e5>" : "model", "a non-ASCII letter and a < are not turned into escapes").And.Contain("\"ratio\": 1e5", "a number is not respelled");
        ClaudeHookFixtures.OurHandlers(after).Should().HaveCount(1);
    }

    [Theory]
    [InlineData(null, "failed")]
    [InlineData(ClaudeHookFixtures.Lived, "failed")]
    [InlineData(ClaudeHookFixtures.LivedWithoutHooks, "failed")]
    [InlineData(null, "missing")]
    [InlineData(ClaudeHookFixtures.Lived, "missing")]
    public async Task WithTheCapabilityFailedOrAbsent_NoPreToolUseOrAskUserQuestionHook_IsEverWritten(string? fixture, string status)
    {
        using var world = InstallWorld.Create();
        if (fixture is not null)
        {
            world.Put(world.ClaudeSettings, fixture);
        }

        var before = fixture is null ? null : JsonNode.Parse(fixture)!["hooks"]?["PreToolUse"]?.ToJsonString();
        var deps = world.Deps() with { AskHook = AskHookCapability.Off(status) };

        await world.RunAsync(deps, "setup-clients", "--binary", world.Binary);
        await world.RunAsync(deps, "setup-clients", "--binary", world.AnotherBinary("opt", "second"));

        var hooks = JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!.AsObject();
        hooks["PreToolUse"]?.ToJsonString().Should().Be(before, "a guard that was there is as it was, and none was made");
        world.ClaudeSettingsText.Should().NotContain("AskUserQuestion");
        hooks.Select(one => one.Key).Except(["PreToolUse"]).Should().Equal("SessionStart");
    }
}
