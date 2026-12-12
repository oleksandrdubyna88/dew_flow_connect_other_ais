namespace CoaiMcp.Install;

/// <summary>
/// Where each client keeps the files this installer reads or changes, on ONE side (Windows, or WSL/Linux/macOS) — read from an
/// environment that is INJECTED, never from the process's own, so a test names a scratch home and cannot reach the real one.
/// </summary>
/// <remarks>
/// <para>Each side writes only its own files (the contract of <c>v2/epoch-1/e3-server-cleanup-install/stories/s6-install/SPEC.md</c>): the paths here are
/// this side's, spelled with this side's separator, and a Windows path in a file on the WSL side is only ever READ (it is how an
/// old entry from the other side is recognised and updated).</para>
/// <para>The four variables a vendor child is started with (<c>HOME</c>, <c>USERPROFILE</c>, <c>CLAUDE_CONFIG_DIR</c>, <c>CODEX_HOME</c>) are
/// kept as they were given, so <see cref="VendorEnvironment"/> hands a child exactly the world this host describes — an unset one is
/// REMOVED from the child, never inherited from the real environment.</para>
/// </remarks>
internal sealed record InstallHost(
    bool IsWindows,
    string Home,
    string ClaudeConfigDir,
    string CodexHome,
    string LocalAppData,
    string PathVariable,
    IReadOnlyDictionary<string, string?> VendorEnvironment,
    bool InClaudeSession = false,
    string ShellPluginDirs = "")
{
    private char Separator => IsWindows ? '\\' : '/';

    /// <summary>Claude's user-scope MCP file: <c>${CLAUDE_CONFIG_DIR:-$HOME}/.claude.json</c>.</summary>
    internal string ClaudeJson => Join(ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : Home, ".claude.json");

    /// <summary>Claude's settings file: <c>${CLAUDE_CONFIG_DIR:-$HOME/.claude}/settings.json</c> (the hook's file; s7 writes it).</summary>
    internal string ClaudeSettings => Join(ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : Join(Home, ".claude"), "settings.json");

    /// <summary>Claude's config folder: <c>${CLAUDE_CONFIG_DIR:-$HOME/.claude}</c> — the only place the Claude mod is written (E3 s3).</summary>
    internal string ClaudeDir => ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : Join(Home, ".claude");

    /// <summary>The folder that holds the mods this installer owns: <c>&lt;claude dir&gt;/mods</c>. Refused when it is a link to another place.</summary>
    internal string ClaudeModsDir => Join(ClaudeDir, "mods");

    /// <summary>The folder of the coai band mod, the entry that <c>env.CLAUDE_CODE_PLUGIN_DIRS</c> names.</summary>
    internal string ClaudeModDir => Join(ClaudeModsDir, "coai-band");

    /// <summary>The delimiter of <c>CLAUDE_CODE_PLUGIN_DIRS</c> on this side: the platform's path-list separator (measured on Linux; Windows is by the vendor's rule, not run).</summary>
    internal char PluginDirsDelimiter => IsWindows ? ';' : ':';

    /// <summary>Why the folder of the mod cannot be written into the list <c>CLAUDE_CODE_PLUGIN_DIRS</c>: the list takes absolute paths, and a path that holds the list's own delimiter would be read as two entries. Empty when it can (E3S-8b).</summary>
    internal string ModDirRefusal
    {
        get
        {
            if (ClaudeDir.Contains(PluginDirsDelimiter))
            {
                return $"the Claude folder {ClaudeDir} holds the character '{PluginDirsDelimiter}', which separates the entries of CLAUDE_CODE_PLUGIN_DIRS, so the mod folder cannot be listed; nothing was changed";
            }

            var isAbsolute = IsWindows ? IsWindowsAbsolute(ClaudeDir) : ClaudeDir.StartsWith('/');

            return isAbsolute ? string.Empty : $"the Claude folder {ClaudeDir} is not an absolute path (CLAUDE_CONFIG_DIR must be one), so the mod folder cannot be listed; nothing was changed";
        }
    }

    /// <summary>
    /// A Windows path that names one folder whatever the current folder is: a drive letter, a colon and a separator (<c>C:\x</c>, <c>C:/x</c>), or a whole share root (<c>\\server\share</c>, a server and a share name). <c>C:config</c> is relative to the current folder
    /// of drive C, <c>\x</c> to the current drive, and <c>\\server</c> names no share: none of them is absolute.
    /// </summary>
    private static bool IsWindowsAbsolute(string path) => IsDriveRooted(path) || IsUncShareRoot(path);

    /// <summary>A drive letter, a colon and a separator: <c>C:\x</c> or <c>C:/x</c>.</summary>
    private static bool IsDriveRooted(string path) => path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1..3] is ":\\" or ":/";

    /// <summary>Two backslashes, a server name and a share name: <c>\\server\share</c>, with or without more after it.</summary>
    private static bool IsUncShareRoot(string path)
    {
        if (!path.StartsWith("\\\\", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = path[2..].Split('\\', '/');

        return parts.Length >= 2 && parts[0].Length > 0 && parts[1].Length > 0;
    }

    /// <summary>Codex's global instruction file: <c>${CODEX_HOME:-$HOME/.codex}/AGENTS.md</c> (measured on codex-cli 0.171.0).</summary>
    internal string CodexAgents => Join(CodexHome.Length > 0 ? CodexHome : Join(Home, ".codex"), "AGENTS.md");

    /// <summary>Codex's config: <c>${CODEX_HOME:-$HOME/.codex}/config.toml</c>.</summary>
    internal string CodexToml => Join(CodexHome.Length > 0 ? CodexHome : Join(Home, ".codex"), "config.toml");

    /// <summary>agy's MCP file as measured on Linux: <c>$HOME/.gemini/config/mcp_config.json</c>.</summary>
    internal string AgyJson => Join(Home, ".gemini", "config", "mcp_config.json");

    /// <summary>Where backups, manifests and the lock live: <c>%LOCALAPPDATA%\coai</c> or <c>~/.local/state/coai</c> — never the data folder.</summary>
    internal string StateDir => IsWindows ? Join(LocalAppData.Length > 0 ? LocalAppData : Join(Home, "AppData", "Local"), "coai") : Join(Home, ".local", "state", "coai");

    internal string BackupsDir => Join(StateDir, "install-backups");

    internal string LockFile => Join(StateDir, "install.lock");

    /// <summary>The user's own bin folder, where the CLIs' installers put them.</summary>
    internal string LocalBin => Join(Home, ".local", "bin");

    /// <summary>The home as this side spells it, trimmed of a trailing separator — empty when the side has none.</summary>
    internal bool HasHome => Home.Length > 0;

    internal string Join(params string[] parts) =>
        string.Join(Separator, parts.Select((part, index) => index == 0 ? part.TrimEnd(Separator) : part.Trim(Separator)));

    /// <summary>The host of <paramref name="env"/>. Pure: the platform is a parameter, so every side is a unit test on any one of them.</summary>
    internal static InstallHost From(Func<string, string?> env, bool isWindows)
    {
        string Value(string name) => env(name)?.Trim() ?? string.Empty;
        var home = isWindows ? Value("USERPROFILE") : Value("HOME");

        return new InstallHost(
            isWindows,
            home,
            Value("CLAUDE_CONFIG_DIR"),
            Value("CODEX_HOME"),
            Value("LOCALAPPDATA"),
            env(isWindows ? "Path" : "PATH") ?? env("PATH") ?? string.Empty,
            new Dictionary<string, string?>
            {
                ["HOME"] = NullIfEmpty(Value("HOME")),
                ["USERPROFILE"] = NullIfEmpty(Value("USERPROFILE")),
                ["CLAUDE_CONFIG_DIR"] = NullIfEmpty(Value("CLAUDE_CONFIG_DIR")),
                ["CODEX_HOME"] = NullIfEmpty(Value("CODEX_HOME")),
            },
            InSession(Value("CLAUDE_CODE_CHILD_SESSION")),
            env("CLAUDE_CODE_PLUGIN_DIRS") ?? string.Empty); // as the shell has it, never trimmed: an entry may end in a space, and the list is written back with every entry it held
    }

    /// <summary>Claude Code starts every process of a session with <c>CLAUDE_CODE_CHILD_SESSION</c> set, and its own commands that read a server definition from stdin refuse to run when it is (measured in claude 2.1.330's binary and run).</summary>
    private static bool InSession(string value) => value.Length > 0 && !value.Equals("0", StringComparison.Ordinal) && !value.Equals("false", StringComparison.OrdinalIgnoreCase);

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
