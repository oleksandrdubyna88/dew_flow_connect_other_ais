using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Roles;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1163 (owner, 2026-12-29): coai no longer tells the main AI which models to hand work to. An older coai wrote that order into Claude's settings.json (a SessionStart hook) and into Codex's AGENTS.md
/// (a marker block). The update — the install run the extension makes once per activation — must take both away and leave every other line of the person's files as it was; a second run changes nothing.
/// A hook left behind in a file nobody updates still calls <c>--roles --format claude-hook</c> at every session start: it must succeed and print nothing, or Claude shows a hook error or reads the text.
/// </summary>
public sealed class AnUpdateTakesTheRolesInstructionsAwayTests
{
    private const string OldLine = "At the start of every task, call the coai MCP tool `roles` and follow its table: which model each role runs (the first of a role's list, the others in order if it fails), the complexity bands and the work method.";

    private const string PersonsRules = "# My rules\n\nAlways answer in English.\n- é <1e5>\n";

    private const string PersonsLater = "\n## Later\nkeep me\n";

    /// <summary>The person's settings: another tool's hooks and keys, plus OUR old handler in a group that also holds a handler of another tool.</summary>
    private static string SettingsWithOurOldHook(InstallWorld world)
    {
        var root = JsonNode.Parse(ClaudeHookFixtures.Lived)!.AsObject();
        root["hooks"]!["SessionStart"]!.AsArray().Add(JsonNode.Parse($$"""
            { "hooks": [
              { "type": "command", "command": "{{world.BinaryJson}}", "args": ["--roles", "--format", "claude-hook"], "timeout": 10 },
              { "type": "command", "command": "node", "args": ["/x/keep.mjs"] }
            ] }
            """));

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>What the person's settings must be after the update: the same, with only our handler gone from its group.</summary>
    private static string Expected()
    {
        var root = JsonNode.Parse(ClaudeHookFixtures.Lived)!.AsObject();
        root["hooks"]!["SessionStart"]!.AsArray().Add(JsonNode.Parse("""{ "hooks": [ { "type": "command", "command": "node", "args": ["/x/keep.mjs"] } ] }"""));

        return root.ToJsonString();
    }

    [Fact]
    public async Task TheUpdate_RemovesOurHookAndBlock_AndKeepsEveryOtherLine_ThenChangesNothing()
    {
        using var world = InstallWorld.Create();
        world.Put(world.ClaudeSettings, SettingsWithOurOldHook(world));
        world.Put(world.CodexAgents, $"{PersonsRules}\n<!-- coai:roles:start -->\n{OldLine}\n<!-- coai:roles:end -->\n{PersonsLater}");

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "hook").Should().Be("remove");
        output.Action("codex", "instructions").Should().Be("remove");
        ClaudeHookFixtures.OurHandlers(world.ClaudeSettingsText).Should().BeEmpty("the old roles hook is gone");
        ClaudeHookFixtures.WithoutOurs(world.ClaudeSettingsText).ToJsonString().Should().Be(Expected(), "the other tool's handler in our group, its groups, keys and values are as they were");
        world.ClaudeSettingsText.Should().Contain("é<1e5>", "a non-ASCII letter and a < are not turned into escapes").And.Contain("1e5", "a number is not respelled");
        File.ReadAllText(world.CodexAgents).Should().Be($"{PersonsRules}{PersonsLater}", "only the marker block and the blank line before it went");

        var (again, second, secondErr) = await world.RunAsync("--binary", world.Binary);

        again.Should().Be(0, secondErr);
        second.Action("claude", "hook").Should().Be("none");
        second.Action("codex", "instructions").Should().Be("none");
        File.ReadAllText(world.CodexAgents).Should().Be($"{PersonsRules}{PersonsLater}");
    }

    [Fact]
    public void TheRetiredHookFormat_SucceedsAndSaysNothing_WhileJsonStillAnswersTheTable()
    {
        var env = (Func<string, string?>)(name => name == "COAI_DATA_DIR" ? Path.Combine(Path.GetTempPath(), "coai-roles-none-" + Guid.NewGuid().ToString("N")) : null);
        var hook = new StringWriter();
        var notes = new List<string>();

        RolesMode.Run(["--format", "claude-hook"], env, hook, notes.Add).Should().Be(0);
        hook.ToString().Should().BeEmpty("any stdout of a SessionStart hook is added to Claude's context");

        var json = new StringWriter();
        RolesMode.Run(["--format", "json"], env, json, notes.Add).Should().Be(0);
        JsonDocument.Parse(json.ToString()).RootElement.GetProperty("roles").GetProperty("coder").GetProperty("models").EnumerateArray()
            .Select(model => model.GetProperty("model").GetString()).Should().StartWith(["sonnet", "opus"]);
    }
}
