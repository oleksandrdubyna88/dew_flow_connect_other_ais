using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CoaiMcp.Install;

/// <summary>
/// What the Claude mod keeps in Claude's <c>settings.json</c> (E3 s3), and how it is read and spliced: the road B of
/// <c>v2/epoch-4/e3-claude-mod/RESULTS_s1_install_road.md</c> — our folder is ONE entry of <c>env.CLAUDE_CODE_PLUGIN_DIRS</c> (a list in one string, joined by the platform's delimiter),
/// and the full path of <c>coai-mcp</c> is the mod config <c>pluginConfigs["coai-band"].coaiPath</c>.
/// </summary>
/// <remarks>
/// <para>Every change is a SPLICE into the text (<see cref="JsonSplice"/>), so the bytes the installer did not mean to touch stay as their owner wrote them. The other entries of the list are kept
/// byte for byte: a value is changed by appending <c>delimiter + our folder</c>, or by dropping our entry and joining the rest with the same delimiter.</para>
/// <para><b>A value in the process environment is replaced</b> by the value of this block (measured: the settings value wins), so a person who keeps <c>CLAUDE_CODE_PLUGIN_DIRS</c> in the shell loses
/// it for sessions that read this file. The README says so; the installer cannot see another process's environment.</para>
/// </remarks>
internal static class ClaudeModSettings
{
    internal const string Name = "coai-band";

    internal const string DirsVariable = "CLAUDE_CODE_PLUGIN_DIRS";

    internal const string PathKey = "coaiPath";

    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    private static readonly JsonWriterOptions PrettyOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Indented = true, IndentSize = 2, NewLine = "\n" };

    /// <summary>What the settings hold of ours: whether our folder is in the list, and the path the mod config names (none when it names none).</summary>
    internal sealed record State(bool InDirs, string? ConfigPath);

    /// <summary>The state in <paramref name="text"/> (a missing or blank file holds none of it).</summary>
    /// <exception cref="JsonException">The text is not a JSON object, or a key the mod uses holds a value of the wrong type — nothing may be written then.</exception>
    internal static State Read(string? text, InstallHost host)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new State(false, null);
        }

        var root = Parse(Encoding.UTF8.GetBytes(text));
        var dirs = DirsValue(root);

        return new State(
            dirs is not null && Entries(dirs.Text!, host).Any(entry => IsOurFolder(entry, host)),
            ConfigPathOf(root));
    }

    private static JsonSpan Parse(byte[] bytes)
    {
        var text = bytes.AsSpan().StartsWith(Bom) ? bytes[Bom.Length..] : bytes;
        var root = JsonSpan.Parse(text);
        if (!root.IsObject)
        {
            throw new JsonException("the file is not a JSON object");
        }

        return root;
    }

    private static JsonSpan? DirsValue(JsonSpan root)
    {
        var env = root.Get("env");
        if (env is not null && !env.IsObject)
        {
            throw new JsonException("env is not an object");
        }

        var value = env?.Get(DirsVariable);
        if (value is not null && !value.IsString)
        {
            throw new JsonException($"env.{DirsVariable} is not a string");
        }

        return value;
    }

    private static string? ConfigPathOf(JsonSpan root)
    {
        var configs = root.Get("pluginConfigs");
        if (configs is not null && !configs.IsObject)
        {
            throw new JsonException("pluginConfigs is not an object");
        }

        var mod = configs?.Get(Name);
        if (mod is not null && !mod.IsObject)
        {
            throw new JsonException($"pluginConfigs.{Name} is not an object");
        }

        var path = mod?.Get(PathKey);
        if (path is not null && !path.IsString)
        {
            throw new JsonException($"pluginConfigs.{Name}.{PathKey} is not a string");
        }

        return path?.Text;
    }

    /// <summary>The entries of a list value, split at the delimiter, every one as written (an empty one too).</summary>
    private static string[] Entries(string value, InstallHost host) => value.Split(host.PluginDirsDelimiter);

    private static bool IsOurFolder(string entry, InstallHost host) =>
        entry.Equals(host.ClaudeModDir, host.IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // ---------- the change: register ----------

    /// <summary><paramref name="original"/> with our folder in the list and <paramref name="coaiPath"/> in the mod config — nothing else touched. A missing file becomes a new one that holds only these two keys.</summary>
    /// <exception cref="JsonException">The file is not the shape the mod needs.</exception>
    internal static byte[] Register(byte[]? original, InstallHost host, string coaiPath)
    {
        if (original is null || original.All(@byte => @byte is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n'))
        {
            var fresh = new JsonObject
            {
                ["env"] = new JsonObject { [DirsVariable] = host.ClaudeModDir },
                ["pluginConfigs"] = new JsonObject { [Name] = new JsonObject { [PathKey] = coaiPath } },
            };

            return Encoding.UTF8.GetBytes(Written(fresh) + "\n");
        }

        var hasBom = original.AsSpan().StartsWith(Bom);
        var text = hasBom ? original[Bom.Length..] : original;
        text = RegisterDirs(text, host);
        text = RegisterConfig(text, coaiPath);

        return hasBom ? [.. Bom, .. text] : text;
    }

    private static byte[] RegisterDirs(byte[] text, InstallHost host)
    {
        var root = Parse(text);
        var env = root.Get("env");
        var value = DirsValue(root);
        if (env is null)
        {
            return JsonSplice.InsertFirst(text, root, $"\"env\": {Written(new JsonObject { [DirsVariable] = host.ClaudeModDir })}");
        }

        if (value is null)
        {
            return JsonSplice.InsertFirst(text, env, $"\"{DirsVariable}\": {JsonSplice.StringLiteral(host.ClaudeModDir)}");
        }

        var old = value.Text!;
        if (Entries(old, host).Any(entry => IsOurFolder(entry, host)))
        {
            return text;
        }

        var joined = old.Length == 0 ? host.ClaudeModDir : old.EndsWith(host.PluginDirsDelimiter) ? old + host.ClaudeModDir : old + host.PluginDirsDelimiter + host.ClaudeModDir;

        return JsonSplice.Replace(text, value, JsonSplice.StringLiteral(joined));
    }

    private static byte[] RegisterConfig(byte[] text, string coaiPath)
    {
        var root = Parse(text);
        var configs = root.Get("pluginConfigs");
        _ = ConfigPathOf(root); // the shape check
        var literal = JsonSplice.StringLiteral(coaiPath);
        if (configs is null)
        {
            return JsonSplice.InsertFirst(text, root, $"\"pluginConfigs\": {Written(new JsonObject { [Name] = new JsonObject { [PathKey] = coaiPath } })}");
        }

        var mod = configs.Get(Name);
        if (mod is null)
        {
            return JsonSplice.InsertFirst(text, configs, $"\"{Name}\": {Written(new JsonObject { [PathKey] = coaiPath })}");
        }

        var path = mod.Get(PathKey);
        if (path is null)
        {
            return JsonSplice.InsertFirst(text, mod, $"\"{PathKey}\": {literal}");
        }

        return path.Text!.Equals(coaiPath, StringComparison.Ordinal) ? text : JsonSplice.Replace(text, path, literal);
    }

    // ---------- the change: unregister ----------

    /// <summary><paramref name="original"/> without our folder in the list and without our mod config. The other entries of the list stay as written; a list that held only ours, and a config block that held only ours, go too.</summary>
    /// <exception cref="JsonException">The file is not the shape the mod needs.</exception>
    internal static byte[] Unregister(byte[]? original, InstallHost host)
    {
        if (original is null || original.All(@byte => @byte is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n'))
        {
            return original ?? [];
        }

        var hasBom = original.AsSpan().StartsWith(Bom);
        var text = hasBom ? original[Bom.Length..] : original;
        text = UnregisterDirs(text, host);
        text = UnregisterConfig(text);

        return hasBom ? [.. Bom, .. text] : text;
    }

    private static byte[] UnregisterDirs(byte[] text, InstallHost host)
    {
        var root = Parse(text);
        var env = root.Get("env");
        var value = DirsValue(root);
        if (env is null || value is null)
        {
            return text;
        }

        var entries = Entries(value.Text!, host);
        if (!entries.Any(entry => IsOurFolder(entry, host)))
        {
            return text;
        }

        var rest = entries.Where(entry => !IsOurFolder(entry, host)).ToArray();
        if (rest.Any(entry => entry.Length > 0))
        {
            return JsonSplice.Replace(text, value, JsonSplice.StringLiteral(string.Join(host.PluginDirsDelimiter, rest)));
        }

        text = JsonSplice.Remove(text, env, env.Members.FindIndex(member => member.Name == DirsVariable));
        root = Parse(text);
        env = root.Get("env");

        return env is { Members.Count: 0 } ? JsonSplice.Remove(text, root, root.Members.FindIndex(member => member.Name == "env")) : text;
    }

    private static byte[] UnregisterConfig(byte[] text)
    {
        var root = Parse(text);
        _ = ConfigPathOf(root); // the shape check
        var configs = root.Get("pluginConfigs");
        if (configs?.Get(Name) is null)
        {
            return text;
        }

        text = JsonSplice.Remove(text, configs, configs.Members.FindIndex(member => member.Name == Name));
        root = Parse(text);
        configs = root.Get("pluginConfigs");

        return configs is { Members.Count: 0 } ? JsonSplice.Remove(text, root, root.Members.FindIndex(member => member.Name == "pluginConfigs")) : text;
    }

    private static string Written(JsonNode node)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, PrettyOptions))
        {
            node.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
