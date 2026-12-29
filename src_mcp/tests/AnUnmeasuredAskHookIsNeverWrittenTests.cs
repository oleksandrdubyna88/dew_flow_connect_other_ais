using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A PreToolUse hook is written by the AskUserQuestion target ONLY, and only when the capability record says <c>measured</c> (epoch 4 E1 s4 t2, server.md section 17.5): with the capability failed or absent, two
/// install runs (the second one moving the binary) write no PreToolUse group and no AskUserQuestion hook, and a PreToolUse list that was there stays as it was.
/// </summary>
public sealed class AnUnmeasuredAskHookIsNeverWrittenTests
{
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

        // No settings.json at all is a right answer too: on Windows the mod target is skipped, so with no file before and no hook wanted nothing writes one.
        var settings = File.Exists(world.ClaudeSettings) ? File.ReadAllText(world.ClaudeSettings) : string.Empty;
        var preToolUse = settings.Trim().Length == 0 ? null : (JsonNode.Parse(settings)!["hooks"] as JsonObject)?["PreToolUse"]?.ToJsonString();
        preToolUse.Should().Be(before, "a guard that was there is as it was, and none was made");
        settings.Should().NotContain("AskUserQuestion");
    }
}
