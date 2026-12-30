using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Install;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Tests;

/// <summary>
/// A scratch machine for the installer's scenarios: a temp folder that is HOME, USERPROFILE, CLAUDE_CONFIG_DIR and CODEX_HOME at once (the four a vendor child is started with),
/// a PATH folder holding wrapper files named <c>claude</c> and <c>codex</c> that start the suite's FakeCli as the vendor's MCP verbs, and a <c>coai-mcp</c> file to register.
/// </summary>
/// <remarks>
/// <para><b>It cannot reach the real home.</b> The installer reads its environment from the INJECTED function, and a vendor child's four variables come from the same place
/// (<see cref="InstallHost.VendorEnvironment"/>), so nothing here depends on the test process's own HOME. <see cref="Paths"/> lists every file the installer could name, and
/// <c>TheTestsNeverReachTheRealHomeTests</c> fails if one is outside this folder or under the real home.</para>
/// <para>The subject is the REAL installer over REAL files, and the vendors are the only doubles — the collaborators a scenario cannot have (a signed-in Claude Code on a CI runner).</para>
/// </remarks>
internal sealed class InstallWorld : IDisposable
{
    private static long _tick;

    private readonly TempDir _root = TempDir.For("coai-install-");
    private readonly Dictionary<Client, string> _steering = [];
    private readonly bool _claude;
    private readonly bool _codex;

    private InstallWorld(bool claude, bool codex, bool claudeConfigDir, bool codexHome)
    {
        _claude = claude;
        _codex = codex;
        Home = _root.At("home");
        Bin = _root.At("bin");
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Bin);
        ClaudeConfigDir = claudeConfigDir ? _root.At("claude-dir") : string.Empty;
        CodexHome = codexHome ? _root.At("codex-dir") : string.Empty;
        Log = _root.At("calls.log");
        Binary = MakeBinary(_root.At("opt", "coai"));
        WriteWrappers();
    }

    /// <summary>A world with claude and codex installed, the defaults of the common scenario.</summary>
    internal static InstallWorld Create(bool claude = true, bool codex = true, bool claudeConfigDir = false, bool codexHome = false) =>
        new(claude, codex, claudeConfigDir, codexHome);

    internal string Home { get; }

    internal string Bin { get; }

    internal string ClaudeConfigDir { get; }

    internal string CodexHome { get; }

    internal string Log { get; }

    /// <summary>Whether this scratch machine is a Claude Code session — the variable the vendor itself reads to refuse a registration on stdin.</summary>
    internal bool ChildSession { get; set; }

    /// <summary>A value of <c>CLAUDE_CODE_PLUGIN_DIRS</c> in the (scratch) shell's environment, or none.</summary>
    internal string? ShellPluginDirs { get; set; }

    /// <summary>The data folder and the side the extension gives the run in its environment, or none.</summary>
    internal string? DataDir { get; set; }

    internal string? DataSide { get; set; }

    /// <summary>The <c>coai-mcp</c> the installer registers (<c>--binary</c>).</summary>
    internal string Binary { get; }

    /// <summary>The registered path as a TOML basic string spells it inside quotes: a backslash is doubled (a Windows path).</summary>
    internal string BinaryToml => Escaped(Binary);

    /// <summary>The registered path as a JSON string spells it inside quotes: a backslash is doubled (a Windows path).</summary>
    internal string BinaryJson => Escaped(Binary);

    /// <summary>A path as a TOML or JSON string spells it inside quotes — the two agree on the backslash, and a scratch path holds nothing else to escape.</summary>
    internal static string Escaped(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);

    /// <summary>The folder the world lives in — and the only one it may touch.</summary>
    internal string Root => _root.Path;

    internal string ClaudeJson => Path.Combine(ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : Home, ".claude.json");

    /// <summary>Claude's settings file (the hook's): <c>$CLAUDE_CONFIG_DIR/settings.json</c>, else <c>~/.claude/settings.json</c>.</summary>
    internal string ClaudeSettings => Path.Combine(ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : Path.Combine(Home, ".claude"), "settings.json");

    internal string ClaudeSettingsText => File.Exists(ClaudeSettings) ? File.ReadAllText(ClaudeSettings) : string.Empty;

    internal string CodexAgents => Path.Combine(CodexHome.Length > 0 ? CodexHome : Path.Combine(Home, ".codex"), "AGENTS.md");

    internal string CodexToml => Path.Combine(CodexHome.Length > 0 ? CodexHome : Path.Combine(Home, ".codex"), "config.toml");

    /// <summary>Where the installer keeps its state on THIS platform: <c>~/.local/state/coai</c>, or <c>%LOCALAPPDATA%\coai</c> on Windows — asked of the installer's own host, never spelled twice.</summary>
    internal string StateDir => InstallHost.From(name => Env.GetValueOrDefault(name), OperatingSystem.IsWindows()).StateDir;

    internal string BackupsDir => InstallHost.From(name => Env.GetValueOrDefault(name), OperatingSystem.IsWindows()).BackupsDir;

    /// <summary>The environment the installer is given: the four variables, a PATH of the wrappers' folder alone, and nothing of the real machine's.</summary>
    internal IReadOnlyDictionary<string, string?> Env => new Dictionary<string, string?>
    {
        ["HOME"] = Home,
        ["USERPROFILE"] = Home,
        ["CLAUDE_CONFIG_DIR"] = ClaudeConfigDir.Length > 0 ? ClaudeConfigDir : null,
        ["CODEX_HOME"] = CodexHome.Length > 0 ? CodexHome : null,
        ["PATH"] = Bin,
        ["LOCALAPPDATA"] = Path.Combine(Home, "AppData", "Local"),
        // The test process may itself run inside a Claude Code session; the installer must meet the world this scratch machine describes, not the one the suite was started in.
        ["CLAUDE_CODE_CHILD_SESSION"] = ChildSession ? "1" : null,
        ["CLAUDE_CODE_PLUGIN_DIRS"] = ShellPluginDirs,
        ["COAI_DATA_DIR"] = DataDir,
        ["COAI_DATA_SIDE"] = DataSide,
    };

    /// <summary>Every file the installer could name in this world — what the guard test checks against the real home.</summary>
    internal IReadOnlyList<string> Paths
    {
        get
        {
            var host = InstallHost.From(name => Env.GetValueOrDefault(name), OperatingSystem.IsWindows());

            return [host.ClaudeJson, host.ClaudeSettings, host.ClaudeModsDir, host.ClaudeModDir, host.CodexToml, host.CodexAgents, host.AgyJson, host.StateDir, host.BackupsDir, host.LockFile, host.LocalBin];
        }
    }

    private string MakeBinary(string folder)
    {
        Directory.CreateDirectory(folder);

        return StandIn(folder, "9.9.9");
    }

    /// <summary>Why a scenario that RUNS a stand-in <c>coai-mcp</c> (to ask it <c>--version</c>) is Linux and macOS only: here the stand-in is a shell file, and a Windows <c>.exe</c> cannot be one.</summary>
    internal const string NoRunnableStandIn = "the stand-in coai-mcp is a shell file, which Windows cannot run as an .exe";

    /// <summary>A second <c>coai-mcp</c> in another folder, named for the file the installer recognises as ours.</summary>
    internal string AnotherBinary(params string[] folder) => StandIn(MakeBinaryFolder(folder), "1.0.0");

    /// <summary>
    /// A <c>coai-mcp</c> the installer can RUN to ask its version: a copy of the suite's FakeCli under the product's name, with the text it answers to <c>--version</c> in a file beside it.
    /// It is a program rather than a shell file because a <c>coai-mcp.exe</c> that is a shell file cannot be started on Windows, and the installer asks every binary but its own for its version.
    /// FakeCli is an apphost: it finds its <c>FakeCli.dll</c> beside itself, and that loads the three project assemblies its <c>FakeCli.deps.json</c> names, so those are copied with it (about 4 MB).
    /// </summary>
    private static string StandIn(string folder, string version)
    {
        var path = Path.Combine(folder, OperatingSystem.IsWindows() ? "coai-mcp.exe" : "coai-mcp");
        File.Copy(FakeCliInvocations.Exe, path, overwrite: true);
        foreach (var companion in new[] { "FakeCli.dll", "FakeCli.runtimeconfig.json", "FakeCli.deps.json", "CoaiMcp.Core.dll", "CoaiMcp.Runners.dll", "CoaiMcp.ServiceDefaults.dll" })
        {
            File.Copy(Path.Combine(AppContext.BaseDirectory, companion), Path.Combine(folder, companion), overwrite: true);
        }

        File.WriteAllText(Path.Combine(folder, "coai-mcp.version"), $"coai-mcp {version}\n");
        Executable(path);

        return path;
    }

    private string MakeBinaryFolder(string[] folder)
    {
        var path = Path.Combine([_root.Path, .. folder]);
        Directory.CreateDirectory(path);

        return path;
    }

    private static void Executable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }
    }

    /// <summary>Steers one vendor stand-in: <c>fail: "add-json:1"</c> fails its first <c>add-json</c>; <c>hang</c> sleeps past the installer's timeout. Rewrites the wrapper.</summary>
    internal void Steer(Client cli, string fail = "", string hang = "", bool echo = false, bool oldAddJson = false, string version = "")
    {
        // oldAddJson: a claude whose `mcp add-json --help` says nothing of stdin (2.1.310, measured), and which reads a `-` as the JSON text; version: what `--version` answers.
        _steering[cli] = $"FAKECLI_MCP_FAIL='{fail}' FAKECLI_MCP_HANG='{hang}' FAKECLI_MCP_ECHO='{(echo ? "1" : "0")}' FAKECLI_CLAUDE_ADDJSON='{(oldAddJson ? "argv" : "stdin")}' FAKECLI_CLAUDE_VERSION='{version}'";
        WriteWrappers();
    }

    private void WriteWrappers()
    {
        foreach (var (installed, cli) in new[] { (_claude, Client.Claude), (_codex, Client.Codex) })
        {
            if (!installed)
            {
                continue;
            }

            var steering = _steering.GetValueOrDefault(cli, string.Empty);
            if (OperatingSystem.IsWindows())
            {
                var set = string.Concat(steering.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(one => $"set {one.Replace("'", string.Empty)}\r\n"));
                File.WriteAllText(Path.Combine(Bin, cli.Word() + ".cmd"), $"@echo off\r\nset FAKECLI_MCP_LOG={Log}\r\n{set}\"{FakeCliInvocations.Exe}\" vendor-mcp {cli.Word()} %*\r\n");
            }
            else
            {
                var path = Path.Combine(Bin, cli.Word());
                File.WriteAllText(path, $"#!/bin/sh\nFAKECLI_MCP_LOG='{Log}' {steering} exec '{FakeCliInvocations.Exe}' vendor-mcp {cli.Word()} \"$@\"\n");
                Executable(path);
            }
        }
    }

    internal SetupDependencies Deps(TimeSpan? vendorTimeout = null, InstallFaults? faults = null, string? self = null) => new(
        name => Env.GetValueOrDefault(name),
        OperatingSystem.IsWindows(),
        "linux",
        self ?? Binary,
        "9.9.9",
        new ProcessLauncher(),
        new TickingClock(),
        4242,
        vendorTimeout ?? TimeSpan.FromSeconds(30),
        faults ?? InstallFaults.None);

    /// <summary>Runs <c>--setup-clients</c> with <paramref name="args"/> against this world; the object printed, the exit code and what went to stderr.</summary>
    internal Task<(int Code, JsonElement Out, string Err)> RunAsync(params string[] args) => RunAsync(Deps(), "setup-clients", args);

    internal async Task<(int Code, JsonElement Out, string Err)> RunAsync(SetupDependencies deps, string mode, params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = await SetupClientsMode.RunAsync(mode, args, deps, output, errors.Add);
        var said = output.ToString();

        return (code, said.Length == 0 ? default : JsonDocument.Parse(said).RootElement.Clone(), string.Join('\n', errors));
    }

    /// <summary>The vendor stand-ins' calls, one line each — empty when nothing was run.</summary>
    internal IReadOnlyList<string> Calls => File.Exists(Log) ? File.ReadAllLines(Log) : [];

    internal string ClaudeJsonText => File.Exists(ClaudeJson) ? File.ReadAllText(ClaudeJson) : string.Empty;

    internal string CodexTomlText => File.Exists(CodexToml) ? File.ReadAllText(CodexToml) : string.Empty;

    internal IReadOnlyList<string> BackupFolders => Directory.Exists(BackupsDir) ? [.. Directory.GetDirectories(BackupsDir).Order(StringComparer.Ordinal)] : [];

    /// <summary>One hash over every file under the home folder — names and bytes — so "nothing changed" is a comparison, not a hope.</summary>
    internal string HomeHash()
    {
        var all = Directory.GetFiles(Home, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal);
        var text = string.Concat(all.Select(file => $"{Path.GetRelativePath(Home, file)}={(Path.GetFileName(file) == "install.lock" ? "lock" : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))};"));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>Writes a file of the world, making its folder.</summary>
    internal void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public void Dispose() => _root.Dispose();

    /// <summary>A clock that moves a millisecond per read, so two backups of one test never share a name.</summary>
    private sealed class TickingClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero).AddMilliseconds(Interlocked.Increment(ref _tick));
    }
}
