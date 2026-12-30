using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CoaiMcp.Install;

/// <summary>
/// What the Claude mod keeps in Claude's <c>settings.json</c> (E3 s3), and how it is read and spliced: the road B of
/// <c>v2/epoch-4/e3-claude-mod/RESULTS_s1_install_road.md</c> — our folder is ONE entry of <c>env.CLAUDE_CODE_PLUGIN_DIRS</c> (a list in one string, joined by the platform's delimiter),
/// and the full path of <c>coai-mcp</c> is the mod option <c>pluginConfigs["coai-band"].options.coaiPath</c> (Claude Code reads a mod's options ONLY from <c>options</c> — E3S-1; an older install wrote the key
/// one level up, where nothing reads it, and the next run moves it).
/// </summary>
/// <remarks>
/// <para>Every change is a SPLICE into the text (<see cref="JsonSplice"/>), so the bytes the installer did not mean to touch stay as their owner wrote them. The other entries of the list are kept
/// byte for byte, escapes and all (E3S-11): our entry is inserted before the closing quote of the value as it stands, or cut out of the raw text of the value together with one delimiter.</para>
/// <para><b>A value in the process environment is replaced</b> by the value of this block (measured: the settings value wins). So when the block has no value yet and the shell has one when the installer runs
/// (<see cref="InstallHost.ShellPluginDirs"/>), the shell's entries are written first and ours after them (E3S-8a): nothing the person listed is lost. A value the block already holds is never merged with the shell's.</para>
/// <para><b>A key the mod reads that appears twice in its object is refused</b> (<c>env</c>, <c>CLAUDE_CODE_PLUGIN_DIRS</c>, <c>pluginConfigs</c>, <c>coai-band</c>, <c>options</c>, <c>coaiPath</c>): Claude Code's JSON reader keeps the
/// LAST of two equal keys and the splice would edit the first, so a read-back of the first would report a registration Claude does not see. A file that is blank but for a byte order mark is blank.</para>
/// </remarks>
internal static class ClaudeModSettings
{
    internal const string Name = "coai-band";

    internal const string DirsVariable = "CLAUDE_CODE_PLUGIN_DIRS";

    internal const string PathKey = "coaiPath";

    /// <summary>The options that name the data folder the person chose and its side: absent when there is none, and the band then has the environment of the session, as before (issue #1206).</summary>
    internal const string DirectoryKey = "dataDir";

    internal const string SideKey = "dataSide";

    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>The byte order mark as a decoded character: <c>Encoding.UTF8.GetString</c> keeps it at the start of the text.</summary>
    private const char ByteOrderMark = (char)0xFEFF;

    private static readonly JsonWriterOptions PrettyOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Indented = true, IndentSize = 2, NewLine = "\n" };

    private const string OptionsKey = "options";

    /// <summary>What the settings hold of ours: whether our folder is in the list, the path the mod option names (none when it names none), the path of an OLDER install's key one level above <c>options</c> (none when absent), and the data folder the mod options name (none when they name none).</summary>
    internal sealed record State(bool InDirs, string? ConfigPath, string? LegacyPath = null, DataFolder? Folder = null);

    /// <summary>The state in <paramref name="text"/> (a missing or blank file holds none of it).</summary>
    /// <exception cref="JsonException">The text is not a JSON object, or a key the mod uses holds a value of the wrong type — nothing may be written then.</exception>
    internal static State Read(string? text, InstallHost host)
    {
        if (IsBlank(text))
        {
            return new State(false, null, null);
        }

        var root = Parse(Encoding.UTF8.GetBytes(text));
        var dirs = DirsValue(root);

        var (path, legacy) = ConfigPathOf(root);

        return new State(
            dirs is not null && Entries(dirs.Text!, host).Any(entry => IsOurFolder(entry, host)),
            path,
            legacy,
            FolderOf(root));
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

    /// <summary>The member <paramref name="name"/> of <paramref name="parent"/>, or none. Two members of that name refuse the file: Claude Code reads the last, the splice would edit the first.</summary>
    /// <exception cref="JsonException">The name appears more than once.</exception>
    private static JsonSpan? Single(JsonSpan? parent, string name, string where)
    {
        if (parent is null)
        {
            return null;
        }

        if (parent.Members.Count(member => member.Name == name) > 1)
        {
            throw new JsonException($"{where} appears twice; Claude Code reads the last one and the installer would change the first, so remove one of them");
        }

        return parent.Get(name);
    }

    private static JsonSpan? DirsValue(JsonSpan root)
    {
        var env = Single(root, "env", "env");
        if (env is not null && !env.IsObject)
        {
            throw new JsonException("env is not an object");
        }

        var value = Single(env, DirsVariable, $"env.{DirsVariable}");
        if (value is not null && !value.IsString)
        {
            throw new JsonException($"env.{DirsVariable} is not a string");
        }

        return value;
    }

    /// <summary>The option's path, and the older key's path. A key the mod uses with a value of the wrong type refuses the file.</summary>
    private static (string? Path, string? Legacy) ConfigPathOf(JsonSpan root)
    {
        var configs = Single(root, "pluginConfigs", "pluginConfigs");
        if (configs is not null && !configs.IsObject)
        {
            throw new JsonException("pluginConfigs is not an object");
        }

        var mod = Single(configs, Name, $"pluginConfigs.{Name}");
        if (mod is not null && !mod.IsObject)
        {
            throw new JsonException($"pluginConfigs.{Name} is not an object");
        }

        var options = Single(mod, OptionsKey, $"pluginConfigs.{Name}.{OptionsKey}");
        if (options is not null && !options.IsObject)
        {
            throw new JsonException($"pluginConfigs.{Name}.{OptionsKey} is not an object");
        }

        var path = Option(options, PathKey);
        _ = Option(options, DirectoryKey);
        _ = Option(options, SideKey);

        var legacy = Single(mod, PathKey, $"pluginConfigs.{Name}.{PathKey}");

        return (path?.Text, legacy is { IsString: true } ? legacy.Text : null);
    }

    /// <summary>One option of the mod: a string, or none.</summary>
    /// <exception cref="JsonException">The key holds a value of another type, or appears twice.</exception>
    private static JsonSpan? Option(JsonSpan? options, string key)
    {
        var value = Single(options, key, $"pluginConfigs.{Name}.{OptionsKey}.{key}");
        if (value is not null && !value.IsString)
        {
            throw new JsonException($"pluginConfigs.{Name}.{OptionsKey}.{key} is not a string");
        }

        return value;
    }

    /// <summary>The data folder the options name, or none. The shape was checked with the path.</summary>
    private static DataFolder? FolderOf(JsonSpan root)
    {
        var options = root.Get("pluginConfigs")?.Get(Name)?.Get(OptionsKey);

        return DataFolder.Of(name => options?.Get(name == DataFolder.DirectoryKey ? DirectoryKey : SideKey)?.Text);
    }

    /// <summary>The entries of a list value, split at the delimiter, every one as written (an empty one too).</summary>
    private static string[] Entries(string value, InstallHost host) => value.Split(host.PluginDirsDelimiter);

    private static bool IsOurFolder(string entry, InstallHost host) =>
        entry.Equals(host.ClaudeModDir, host.IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // ---------- the change: register ----------

    /// <summary>The value the list gets when it has none: ours alone, or — when the shell lists folders — the shell's entries and ours after them (E3S-8a).</summary>
    private static string InitialList(InstallHost host)
    {
        var shell = host.ShellPluginDirs;
        if (shell.Length == 0)
        {
            return host.ClaudeModDir;
        }

        if (Entries(shell, host).Any(entry => IsOurFolder(entry, host)))
        {
            return shell;
        }

        return shell.EndsWith(host.PluginDirsDelimiter) ? shell + host.ClaudeModDir : shell + host.PluginDirsDelimiter + host.ClaudeModDir;
    }

    private static JsonObject FreshOptions(string coaiPath) => new() { [OptionsKey] = new JsonObject { [PathKey] = coaiPath } };

    /// <summary>The two folder options as they must be: set, replaced, or taken out when the person has no folder of their own. Everything else in the options stays.</summary>
    private static byte[] RegisterFolder(byte[] text, DataFolder? folder)
    {
        text = SetOption(text, SideKey, folder?.Side ?? string.Empty);

        return SetOption(text, DirectoryKey, folder?.Directory ?? string.Empty);
    }

    private static byte[] SetOption(byte[] text, string key, string value)
    {
        var options = Parse(text).Get("pluginConfigs")!.Get(Name)!.Get(OptionsKey)!;
        var now = options.Get(key);
        if (value.Length == 0)
        {
            return now is null ? text : RemovePruning(text, ["pluginConfigs", Name, OptionsKey, key], pruneUp: false);
        }

        return now is null ? JsonSplice.InsertFirst(text, options, $"\"{key}\": {JsonSplice.StringLiteral(value)}")
            : now.Text == value ? text
            : JsonSplice.Replace(text, now, JsonSplice.StringLiteral(value));
    }

    /// <summary><paramref name="original"/> with our folder in the list and <paramref name="coaiPath"/> and the data folder in the mod options — nothing else touched. A missing file becomes a new one that holds only these keys.</summary>
    /// <exception cref="JsonException">The file is not the shape the mod needs.</exception>
    internal static byte[] Register(byte[]? original, InstallHost host, string coaiPath, DataFolder? folder)
    {
        var hasBom = original is not null && original.AsSpan().StartsWith(Bom);
        if (IsBlank(original))
        {
            var fresh = new JsonObject
            {
                ["env"] = new JsonObject { [DirsVariable] = InitialList(host) },
                ["pluginConfigs"] = new JsonObject { [Name] = FreshOptions(coaiPath) },
            };

            var written = RegisterFolder(Encoding.UTF8.GetBytes(Written(fresh) + "\n"), folder);

            return hasBom ? [.. Bom, .. written] : written;
        }

        var text = hasBom ? original![Bom.Length..] : original!;
        text = RegisterDirs(text, host);
        text = RegisterFolder(RegisterConfig(text, coaiPath), folder);

        return hasBom ? [.. Bom, .. text] : text;
    }

    private static byte[] RegisterDirs(byte[] text, InstallHost host)
    {
        var root = Parse(text);
        var env = root.Get("env");
        var value = DirsValue(root);
        if (env is null)
        {
            return JsonSplice.InsertFirst(text, root, $"\"env\": {Written(new JsonObject { [DirsVariable] = InitialList(host) })}");
        }

        if (value is null)
        {
            return JsonSplice.InsertFirst(text, env, $"\"{DirsVariable}\": {JsonSplice.StringLiteral(InitialList(host))}");
        }

        var old = value.Text!;
        if (Entries(old, host).Any(entry => IsOurFolder(entry, host)))
        {
            return text;
        }

        if (old.Length == 0)
        {
            return JsonSplice.Replace(text, value, JsonSplice.StringLiteral(host.ClaudeModDir));
        }

        // E3S-11: the value is NOT written again. Our entry goes in before the closing quote, so every byte of the others stays as its owner wrote it.
        var ours = RawInner(host.ClaudeModDir);
        var insert = old.EndsWith(host.PluginDirsDelimiter) ? ours : host.PluginDirsDelimiter + ours;

        return JsonSplice.Splice(text, value.End - 1, value.End - 1, insert);
    }

    /// <summary>The text a string literal of <paramref name="value"/> holds between its quotes, written the way this installer writes strings.</summary>
    private static string RawInner(string value)
    {
        var literal = JsonSplice.StringLiteral(value);

        return literal[1..^1];
    }

    private static byte[] RegisterConfig(byte[] text, string coaiPath)
    {
        var root = Parse(text);
        _ = ConfigPathOf(root); // the shape check
        var configs = root.Get("pluginConfigs");
        if (configs is null)
        {
            return JsonSplice.InsertFirst(text, root, $"\"pluginConfigs\": {Written(new JsonObject { [Name] = FreshOptions(coaiPath) })}");
        }

        var mod = configs.Get(Name);
        if (mod is null)
        {
            return JsonSplice.InsertFirst(text, configs, $"\"{Name}\": {Written(FreshOptions(coaiPath))}");
        }

        // An older install wrote the path one level above `options`, where Claude Code reads nothing: it moves.
        if (mod.Get(PathKey) is { IsString: true })
        {
            text = RemovePruning(text, ["pluginConfigs", Name, PathKey], pruneUp: false);
            root = Parse(text);
            mod = root.Get("pluginConfigs")!.Get(Name)!;
        }

        var options = mod.Get(OptionsKey);
        if (options is null)
        {
            return JsonSplice.InsertFirst(text, mod, $"\"{OptionsKey}\": {Written(new JsonObject { [PathKey] = coaiPath })}");
        }

        var path = options.Get(PathKey);
        if (path is null)
        {
            return JsonSplice.InsertFirst(text, options, $"\"{PathKey}\": {JsonSplice.StringLiteral(coaiPath)}");
        }

        return path.Text!.Equals(coaiPath, StringComparison.Ordinal) ? text : JsonSplice.Replace(text, path, JsonSplice.StringLiteral(coaiPath));
    }

    /// <summary>A missing file, or one that holds only JSON white space (space, tab, CR, LF) after one byte order mark or none. The one test of "blank" for the text and for the bytes.</summary>
    private static bool IsBlank([System.Diagnostics.CodeAnalysis.NotNullWhen(false)] string? text) =>
        text is null || text.AsSpan(text.StartsWith(ByteOrderMark) ? 1 : 0).IndexOfAnyExcept(" \t\r\n") < 0;

    private static bool IsBlank(byte[]? bytes) => bytes is null || IsBlank(Encoding.UTF8.GetString(bytes));

    // ---------- the change: unregister ----------

    /// <summary><paramref name="original"/> without our folder in the list and without our mod option. The other entries of the list stay as written; a list that held only ours, and a config block that held only ours, go too.</summary>
    /// <exception cref="JsonException">The file is not the shape the mod needs.</exception>
    internal static byte[] Unregister(byte[]? original, InstallHost host)
    {
        if (original is null || IsBlank(original))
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
            return CutOurEntry(text, value, entries, rest, host);
        }

        return RemovePruning(text, ["env", DirsVariable], pruneUp: true);
    }

    /// <summary>
    /// The value without our entry, the others as their owner wrote them: when the raw text of the value splits at the delimiter into as many parts as the decoded one and each of our parts is exactly what this installer writes,
    /// the raw parts that are not ours are joined again. Otherwise (an escape in a delimiter, an entry spelled another way) the value is written whole, as the decoded entries say.
    /// </summary>
    private static byte[] CutOurEntry(byte[] text, JsonSpan value, string[] entries, string[] rest, InstallHost host)
    {
        var inner = Encoding.UTF8.GetString(text, value.Start + 1, value.End - value.Start - 2);
        var raw = inner.Split(host.PluginDirsDelimiter);
        var ours = RawInner(host.ClaudeModDir);
        if (raw.Length == entries.Length && Enumerable.Range(0, raw.Length).All(at => !IsOurFolder(entries[at], host) || raw[at] == ours))
        {
            var kept = raw.Where((_, at) => !IsOurFolder(entries[at], host));

            return JsonSplice.Splice(text, value.Start + 1, value.End - 1, string.Join(host.PluginDirsDelimiter, kept));
        }

        return JsonSplice.Replace(text, value, JsonSplice.StringLiteral(string.Join(host.PluginDirsDelimiter, rest)));
    }

    private static byte[] UnregisterConfig(byte[] text)
    {
        var root = Parse(text);
        _ = ConfigPathOf(root); // the shape check
        var configs = root.Get("pluginConfigs");
        var mod = configs?.Get(Name);
        if (mod is null)
        {
            return text;
        }

        if (mod.Get(PathKey) is { IsString: true })
        {
            text = RemovePruning(text, ["pluginConfigs", Name, PathKey], pruneUp: true);
        }

        foreach (var key in new[] { DirectoryKey, SideKey })
        {
            text = RemovePruning(text, ["pluginConfigs", Name, OptionsKey, key], pruneUp: true);
        }

        return RemovePruning(text, ["pluginConfigs", Name, OptionsKey, PathKey], pruneUp: true);
    }

    /// <summary>
    /// Takes the member at <paramref name="path"/> out of the text and, when <paramref name="pruneUp"/>, every object above it that was left with no member (never the root). A path that is not there changes nothing.
    /// </summary>
    private static byte[] RemovePruning(byte[] text, string[] path, bool pruneUp)
    {
        for (var depth = path.Length; depth > 0; depth--)
        {
            var root = Parse(text);
            var parent = root;
            for (var step = 0; step < depth - 1 && parent is not null; step++)
            {
                parent = parent.Get(path[step]);
            }

            var child = parent is { IsObject: true } ? parent.Members.FindIndex(member => member.Name == path[depth - 1]) : -1;
            if (child < 0 || (depth < path.Length && parent!.Members[child].Value is not { IsObject: true, Members.Count: 0 }))
            {
                return text;
            }

            text = JsonSplice.Remove(text, parent!, child);
            if (!pruneUp)
            {
                return text;
            }
        }

        return text;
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
