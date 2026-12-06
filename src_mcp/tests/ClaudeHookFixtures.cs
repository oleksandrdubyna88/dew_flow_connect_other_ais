using System.Text.Json.Nodes;

namespace CoaiMcp.Tests;

/// <summary>The settings.json of a person who has used Claude Code, and the readings every hook scenario makes of one.</summary>
internal static class ClaudeHookFixtures
{
    /// <summary>
    /// Another tool's hooks and keys the installer must leave exactly as they are: the <c>Agent|Task</c> guard, a SessionStart hook of the conventions, the agent-models plugin folder, permissions, an effort
    /// key, and the three spellings a re-serialising writer would change — a non-ASCII letter, a <c>&lt;</c>, and <c>1e5</c>.
    /// </summary>
    internal const string Lived = """
        {
          "model": "opus",
          "env": {
            "CLAUDE_CODE_PLUGIN_DIRS": "/home/p/.claude/mods/agent-models",
            "NOTE": "é<1e5>"
          },
          "permissions": { "allow": ["Bash(ls:*)"], "defaultMode": "acceptEdits" },
          "effortLevel": "high",
          "ratio": 1e5,
          "hooks": {
            "PreToolUse": [
              { "matcher": "Agent|Task", "hooks": [ { "type": "command", "command": "/home/p/.claude/hooks/guard.mjs", "args": ["--strict"] } ] }
            ],
            "SessionStart": [
              { "hooks": [ { "type": "command", "command": "node", "args": ["/home/p/.claude/hooks/ensure-user-guard.mjs"] } ] }
            ]
          }
        }
        """;

    /// <summary>The same keys with <c>hooks</c> but no <c>SessionStart</c>.</summary>
    internal const string LivedWithoutSessionStart = """
        {
          "model": "opus",
          "hooks": {
            "PreToolUse": [
              { "matcher": "Agent|Task", "hooks": [ { "type": "command", "command": "/home/p/.claude/hooks/guard.mjs" } ] }
            ]
          },
          "ratio": 1e5
        }
        """;

    /// <summary>Keys but no <c>hooks</c> at all.</summary>
    internal const string LivedWithoutHooks = """
        {
          "model": "opus",
          "env": {
            "NOTE": "é<1e5>"
          },
          "ratio": 1e5
        }
        """;

    /// <summary>The group of ours in a settings text, or none: the one whose handler starts a <c>coai-mcp</c> with <c>--roles</c>.</summary>
    internal static JsonNode? OurGroup(string settings) =>
        JsonNode.Parse(settings)?["hooks"]?["SessionStart"]?.AsArray().FirstOrDefault(group => Handlers(group).Any(IsOurs));

    /// <summary>A handler of ours in PreToolUse: a <c>coai-mcp</c> command whose first argument is <c>--ask-hook</c>.</summary>
    internal static bool IsOurAskHandler(JsonNode handler) =>
        handler["command"]?.GetValue<string>() is { } command
        && Path.GetFileName(command.Replace('\\', '/')) is "coai-mcp" or "coai-mcp.exe"
        && handler["args"]?[0]?.GetValue<string>() == "--ask-hook";

    internal static IEnumerable<JsonNode> Handlers(JsonNode? group) => group?["hooks"] is JsonArray list ? list.OfType<JsonNode>() : [];

    internal static bool IsOurs(JsonNode handler) =>
        handler["command"]?.GetValue<string>() is { } command
        && Path.GetFileName(command.Replace('\\', '/')) is "coai-mcp" or "coai-mcp.exe"
        && handler["args"]?[0]?.GetValue<string>() == "--roles";

    /// <summary>Every handler of ours anywhere under <c>hooks.SessionStart</c>.</summary>
    internal static IReadOnlyList<JsonNode> OurHandlers(string settings) =>
        [.. (JsonNode.Parse(settings)?["hooks"]?["SessionStart"] as JsonArray ?? []).SelectMany(Handlers).Where(IsOurs)];

    /// <summary>The settings text without the Claude mod's two keys (the list entry and the mod config), byte for byte: the later targets of the same run share the file, and these scenarios are about the hook.</summary>
    internal static string WithoutMod(InstallWorld world)
    {
        try
        {
            return System.Text.Encoding.UTF8.GetString(CoaiMcp.Install.ClaudeModSettings.Unregister(System.Text.Encoding.UTF8.GetBytes(world.ClaudeSettingsText), world.Host()));
        }
        catch (System.Text.Json.JsonException)
        {
            return world.ClaudeSettingsText; // the mod target refused this file too, so it wrote nothing
        }
    }

    private const string ClaudeModKey = "CLAUDE_CODE_PLUGIN_DIRS";

    /// <summary>
    /// The delimiter of a <c>CLAUDE_CODE_PLUGIN_DIRS</c> value as the installer wrote it. A Windows list is cut at <c>;</c>, and a Windows path starts with a drive letter and a colon (<c>C:\...</c>), so a cut at
    /// <c>:</c> would split the drive from its path and leave <c>C</c> behind. A list that holds a <c>;</c>, or starts with a drive letter, is a Windows list; any other is cut at <c>:</c>.
    /// </summary>
    internal static char ListDelimiter(string list) =>
        list.Contains(';') || System.Text.RegularExpressions.Regex.IsMatch(list, @"^[A-Za-z]:[\\/]") ? ';' : ':';

    /// <summary>The settings with the mod's keys and our handlers' groups (SessionStart and AskUserQuestion) taken out, and the containers that held only them — what the file was before the install, as a document.</summary>
    internal static JsonNode WithoutOurs(string settings) => WithoutOurHooks(WithoutModKeys(JsonNode.Parse(settings)!.AsObject()));

    /// <summary>
    /// The settings with only our handlers' groups taken out — the mod's keys stay. What a file must equal when the MOD target refused it: the hook targets may still add their groups, but a mod key there would be a write the
    /// refusal let through.
    /// </summary>
    internal static JsonNode WithoutOurHooks(string settings) => WithoutOurHooks(JsonNode.Parse(settings)!.AsObject());

    private static JsonObject WithoutModKeys(JsonObject root) => WithoutModConfig(WithoutModDirsEntry(root));

    /// <summary>Our entry taken out of <c>env.CLAUDE_CODE_PLUGIN_DIRS</c>; the variable, then <c>env</c>, go when nothing else is left in them.</summary>
    private static JsonObject WithoutModDirsEntry(JsonObject root)
    {
        if (root["env"] is not JsonObject env || env[ClaudeModKey] is not JsonValue dirs || !dirs.TryGetValue<string>(out var list))
        {
            return root;
        }

        var delimiter = ListDelimiter(list);
        var rest = list.Split(delimiter).Where(entry => !IsOurDirsEntry(entry)).ToArray();
        if (rest.Length > 0)
        {
            env[ClaudeModKey] = string.Join(delimiter, rest);

            return root;
        }

        env.Remove(ClaudeModKey);

        return env.Count == 0 ? Without(root, "env") : root;
    }

    private static bool IsOurDirsEntry(string entry) =>
        entry.EndsWith("/mods/coai-band", StringComparison.Ordinal) || entry.EndsWith("\\mods\\coai-band", StringComparison.Ordinal);

    /// <summary><c>pluginConfigs["coai-band"]</c> taken out; <c>pluginConfigs</c> goes when nothing else is left in it.</summary>
    private static JsonObject WithoutModConfig(JsonObject root)
    {
        if (root["pluginConfigs"] is not JsonObject configs)
        {
            return root;
        }

        if (configs["coai-band"] is JsonObject)
        {
            configs.Remove("coai-band");
        }

        return configs.Count == 0 ? Without(root, "pluginConfigs") : root;
    }

    private static JsonObject Without(JsonObject root, string key)
    {
        root.Remove(key);

        return root;
    }

    private static JsonObject WithoutOurHooks(JsonObject root)
    {
        if (root["hooks"] is JsonObject hooks)
        {
            TakeOut(hooks, "SessionStart", IsOurs);
            TakeOut(hooks, "PreToolUse", IsOurAskHandler);

            if (hooks.Count == 0)
            {
                root.Remove("hooks");
            }
        }

        return root;
    }

    private static void TakeOut(JsonObject hooks, string eventName, Func<JsonNode, bool> isOurs)
    {
        if (hooks[eventName] is not JsonArray groups)
        {
            return;
        }

        foreach (var group in groups.Where(group => Handlers(group).Any(isOurs)).ToList())
        {
            groups.Remove(group);
        }

        if (groups.Count == 0)
        {
            hooks.Remove(eventName);
        }
    }

    /// <summary>
    /// "The text diff is added lines only": every line of <paramref name="before"/> is still in <paramref name="after"/>, in the same order, and nothing between them was changed. Returns the lines that are new.
    /// </summary>
    internal static IReadOnlyList<string> AddedLines(string before, string after)
    {
        var old = before.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        var now = after.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        var added = new List<string>();
        var at = 0;
        foreach (var line in now)
        {
            if (at < old.Length && line == old[at])
            {
                at++;
            }
            else
            {
                added.Add(line);
            }
        }

        return at == old.Length ? added : throw new InvalidOperationException($"a line of the original is missing or changed: '{old[at]}'");
    }
}
