namespace CoaiMcp.Install;

/// <summary>
/// The data folder a person chose, as everything the installer writes names it: the directory and the side of ONE source, never a directory of one and a side of another (issue #1206).
/// </summary>
/// <remarks>
/// <para><b>Why the installer writes it.</b> Claude Code starts a hook and a mod's program with its own environment, not with the <c>env</c> of the MCP entry. Without the folder on their command line they read the default
/// folder, where the person's settings and consask rows are not.</para>
/// <para>A folder and a side name are not secret: they are the two names <see cref="CodexMcp.NonSecretEnv"/> lets on a command line.</para>
/// </remarks>
internal sealed record DataFolder(string Directory, string Side)
{
    internal const string DirectoryKey = "COAI_DATA_DIR";

    internal const string SideKey = "COAI_DATA_SIDE";

    internal const string DirectoryFlag = "--data-dir";

    internal const string SideFlag = "--data-side";

    /// <summary>The folder <paramref name="env"/> names, or none: a side with no directory names nothing (the rule of <c>PanelSettings</c>).</summary>
    internal static DataFolder? Of(Func<string, string?> env) =>
        env(DirectoryKey)?.Trim() is { Length: > 0 } directory ? new DataFolder(directory, env(SideKey)?.Trim() ?? string.Empty) : null;

    /// <summary>
    /// The folder of one installer run: the run's own environment (the extension passes the folder chosen in its settings), else the environment of the <c>coai</c> entry in Claude's user file (a run by hand
    /// follows the server the person really uses), else none. A relative directory of the run is made absolute. One in the entry names no folder at all: it means another place in every project Claude Code is started in, and
    /// written into a hook of every project it would let a repository bring its own settings.
    /// </summary>
    internal static DataFolder? Chosen(Func<string, string?> env, ConfigRead claudeEntry) =>
        Around(env) is { } given ? given
        : claudeEntry is ConfigRead.Found { Entry: { IsOurs: true } entry } && Of(name => entry.Env.GetValueOrDefault(name)) is { } used && Path.IsPathFullyQualified(used.Directory) ? used
        : null;

    /// <summary>The flag of a one-shot mode that is started from outside this side (issue #1217) and must read the folder that Claude Code's server uses here.</summary>
    internal const string ClaudeFlag = "--claude-folder";

    /// <summary>
    /// The folder that the server of Claude Code really gets here: the one its <c>coai</c> entry names, then the one of the environment, which a server without a folder in its entry inherits, else none (the default one). Not
    /// <see cref="Chosen"/>, where the run's own environment wins: that is the installer being told a folder. Or why the folder cannot be known: an unreadable user file and a relative folder are refusals here, never the
    /// default folder, because an empty list of the wrong folder reads as "nothing waits". <c>HasEntry</c> says whether Claude Code has a <c>coai</c> entry at all.
    /// </summary>
    internal static (DataFolder? Folder, string Refusal, bool HasEntry) OfClaude(Func<string, string?> env, InstallHost host)
    {
        ConfigRead entry;
        try
        {
            entry = ClaudeMcp.ReadFile(File.ReadAllText(host.ClaudeJson));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            entry = ClaudeMcp.ReadFile(null); // no Claude Code here; asked by reading, because File.Exists also says no to a file that access is denied to
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"Claude Code's user file {host.ClaudeJson} could not be read, so the data folder is not known.", false);
        }

        if (entry is ConfigRead.Unreadable)
        {
            return (null, $"Claude Code's user file {host.ClaudeJson} is not readable JSON, so the data folder is not known.", false);
        }

        if (entry is not ConfigRead.Found { Entry: { IsOurs: true } own })
        {
            return (Around(env), string.Empty, false);
        }

        return Of(name => own.Env.GetValueOrDefault(name)) switch
        {
            null => (Around(env), string.Empty, true),
            { } named when Path.IsPathFullyQualified(named.Directory) => (named, string.Empty, true),
            { } named => (null, $"the coai entry in {host.ClaudeJson} names the relative data folder '{named.Directory}', which is another place in every project; write a full path there.", true),
        };
    }

    private static DataFolder? Around(Func<string, string?> env) => Of(env) is { } given ? given with { Directory = Path.GetFullPath(given.Directory) } : null;

    /// <summary>
    /// Makes the folder of <see cref="OfClaude"/> the data folder of this process. A refusal says why it cannot be read: it is not known, or the named one is not there (a drive that is not connected must not read as an
    /// empty folder).
    /// </summary>
    internal static (bool HasEntry, string Refusal) EnterClaude(Func<string, string?> env)
    {
        var (folder, refusal, hasEntry) = OfClaude(env, InstallHost.From(env, OperatingSystem.IsWindows()));
        folder?.IntoThisProcess();

        return (hasEntry, refusal.Length > 0 ? refusal : Server.PanelSettings.NamedRootMissing(env, File.GetAttributes));
    }

    /// <summary>The folder a command line names after its mode word, or none. A flag that another flag or nothing follows has no value, and an unknown word is passed over.</summary>
    internal static DataFolder? FromArgs(IReadOnlyList<string> args) =>
        Of(name => ValueOf(args, name == DirectoryKey ? DirectoryFlag : SideFlag));

    private static string? ValueOf(IReadOnlyList<string> args, string flag)
    {
        for (var at = 1; at < args.Count - 1; at++)
        {
            if (args[at] == flag)
            {
                return args[at + 1].StartsWith("--", StringComparison.Ordinal) ? null : args[at + 1];
            }
        }

        return null;
    }

    /// <summary>The arguments that name it: what <see cref="FromArgs"/> reads back.</summary>
    internal IReadOnlyList<string> Args => Side.Length > 0 ? [DirectoryFlag, Directory, SideFlag, Side] : [DirectoryFlag, Directory];

    /// <summary><paramref name="args"/> as the installer's output shows them: a value of the two flags is a value of the environment by another road, and the output never prints one.</summary>
    internal static IReadOnlyList<string> Unnamed(IReadOnlyList<string> args) =>
        [.. args.Select((arg, at) => at > 0 && args[at - 1] is DirectoryFlag or SideFlag ? "…" : arg)];

    /// <summary>The environment of an MCP entry that names it.</summary>
    internal IReadOnlyDictionary<string, string> Env => Side.Length > 0
        ? new Dictionary<string, string>(StringComparer.Ordinal) { [DirectoryKey] = Directory, [SideKey] = Side }
        : new Dictionary<string, string>(StringComparer.Ordinal) { [DirectoryKey] = Directory };

    /// <summary>
    /// Makes it the data folder of THIS process, so its settings, notices and vault, and the <c>coai-mcp</c> modes it starts for its rows, all read one folder, as under the MCP server. An inherited side goes when this
    /// folder has none.
    /// </summary>
    internal void IntoThisProcess()
    {
        Environment.SetEnvironmentVariable(DirectoryKey, Directory);
        Environment.SetEnvironmentVariable(SideKey, Side.Length > 0 ? Side : null);
    }
}
