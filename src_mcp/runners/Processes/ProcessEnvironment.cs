using System.Collections.Frozen;

namespace CoaiMcp.Runners.Processes;

/// <summary>
/// The names a confined launch copies from this process's environment into the child's — and
/// nothing else. Read by <see cref="ProcessLauncher"/> when
/// <see cref="ProcessRequest.InheritsEnvironment"/> is false.
/// </summary>
/// <remarks>
/// <para><b>What is in it, and why each name earned its place.</b> <c>PATH</c>, because the CLI is
/// found through it and starts its own children through it. The locale and terminal names, so the
/// child encodes and colours its output the way the parent's environment says to. The temporary
/// directory in the three spellings the platforms use. The proxy and certificate names in every
/// spelling the tools read, because a box behind a corporate proxy reaches its vendor through them,
/// and a reviewer that cannot reach its vendor is a review that never happens. <c>XDG_RUNTIME_DIR</c>
/// for the sockets and caches a Linux tool keeps there.</para>
/// <para><b><c>HOME</c> is not optional on Unix</b>, and the first draft of this list did not have it
/// (gemini, plan round of 2026-09-10, Blocking — the best finding of the round). It carried the
/// Windows profile names and none of the Unix ones, so a confined launch on Linux would have started
/// every CLI with no <c>HOME</c>; every vendor CLI here is a Node program, and a Node runtime with no
/// <c>HOME</c> fails in initialisation, before it reads a prompt. On the Team server the omission was
/// masked — the server sets <c>HOME</c> per slot on the request, and the request's variables are
/// applied last — which is exactly why it deserved to be caught in a plan rather than a deployment:
/// the masking is a property of one caller, and the launcher's contract is for all of them.
/// <c>USER</c>, <c>LOGNAME</c> and <c>SHELL</c> travel with it: a program that asks who it is running
/// as should get an answer rather than a crash.</para>
/// <para>Windows needs a set of its own to create a process at all: <c>SystemRoot</c>,
/// <c>SystemDrive</c> and <c>windir</c> for the loader; <c>ComSpec</c> and <c>PATHEXT</c> for the
/// npm <c>.cmd</c> shims every vendor CLI is on this platform; the profile and program directories,
/// which is where those shims and their caches live; and the processor names, which the runtimes
/// size their thread pools by.</para>
/// </remarks>
public static class ProcessEnvironment
{
    /// <summary>
    /// How two variable names are compared — and it follows the platform rather than a preference,
    /// because the operating system does: Windows resolves <c>Path</c> and <c>PATH</c> to one
    /// variable, Linux keeps them apart. A list compared the other way would either pass a Windows
    /// <c>Path</c> nothing or let a Linux <c>path</c> through as <c>PATH</c>.
    /// </summary>
    public static StringComparer NameComparer { get; } = ComparerFor(OperatingSystem.IsWindows());

    /// <summary>The comparer <paramref name="isWindows"/> calls for, whatever machine is asking.</summary>
    public static StringComparer ComparerFor(bool isWindows) =>
        isWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    /// The variable that makes Windows leave the current folder out when a program is looked up by its name. Every child gets it on
    /// Windows (issue #1201): cmd.exe runs the npm <c>.cmd</c> shims, looks in the current folder before <c>PATH</c>, and a child's
    /// working folder can hold the files of a project or of a reviewed branch. The extension sets the same for its agent chat.
    /// </summary>
    public const string NoCurrentFolderSearch = "NoDefaultCurrentDirectoryInExePath";

    /// <summary>The prefix of every variable of the claude key pool's sources (<c>COAI_CLAUDE_KEY_*</c>, <c>COAI_CLAUDE_ACCOUNT_*</c>, <c>COAI_CLAUDE_KEYS_FILE</c>).</summary>
    public const string PoolKeyPrefix = "COAI_CLAUDE_";

    /// <summary>
    /// Whether <paramref name="name"/> belongs to the key pool's sources — in any letter case, as the pool reads them. No such variable reaches ANY child, whatever the road that starts it: the one list that <c>ProcessLauncher</c>, the <c>systemd-run</c> road and
    /// the Windows environment block all ask (the product audit's rule of one road in).
    /// </summary>
    public static bool IsPoolKey(string name) => name.StartsWith(PoolKeyPrefix, StringComparison.OrdinalIgnoreCase);

    private static readonly string[] Everywhere =
    [
        "PATH", "LANG", "LC_ALL", "LC_CTYPE", "TERM", "TZ", "TMPDIR", "TMP", "TEMP", "NO_COLOR",
        "HTTP_PROXY", "HTTPS_PROXY", "NO_PROXY", "http_proxy", "https_proxy", "no_proxy",
        "SSL_CERT_FILE", "SSL_CERT_DIR", "NODE_EXTRA_CA_CERTS", "XDG_RUNTIME_DIR",
    ];

    private static readonly string[] UnixOnly = ["HOME", "USER", "LOGNAME", "SHELL"];

    private static readonly string[] WindowsOnly =
    [
        "SystemRoot", "SystemDrive", "ComSpec", "PATHEXT", "windir",
        "USERPROFILE", "APPDATA", "LOCALAPPDATA", "ProgramData", "ProgramFiles", "ProgramFiles(x86)",
        "NUMBER_OF_PROCESSORS", "PROCESSOR_ARCHITECTURE",
    ];

    /// <summary>The allowlist for THIS platform, compared by <see cref="NameComparer"/>.</summary>
    public static IReadOnlySet<string> Passthrough { get; } = ForPlatform(OperatingSystem.IsWindows());

    /// <summary>
    /// The MINIMAL list a question consultant's child starts from (the "question consultant" plan, §4,
    /// S2c): what the benchmark's probe children were started with on 2026-10-01, every CLI starting
    /// and answering on it — no proxy, no certificate, no locale, nothing of this product's own.
    /// </summary>
    /// <remarks>
    /// Windows only, as measured: the loader's names, the npm shims' <c>ComSpec</c>/<c>PATHEXT</c>, the
    /// profile and program directories, the processor names, <c>OS</c>. The benchmark had no Linux
    /// subject, so the Unix half is NOT a measurement — it is this launcher's own measured requirement
    /// (<c>HOME</c>, or every Node CLI fails in initialisation) plus the locale and temporary-directory
    /// names; recorded as a deviation in the plan's S1 block. <c>DOTNET_ROOT</c> joined after macOS CI:
    /// a framework-dependent child whose runtime is outside the default place cannot start without it,
    /// and Windows finds the runtime through the registry instead.
    /// </remarks>
    private static readonly string[] MinimalWindows =
    [
        "PATH", "PATHEXT", "SystemRoot", "windir", "ComSpec", "USERPROFILE", "HOMEDRIVE", "HOMEPATH",
        "APPDATA", "LOCALAPPDATA", "TEMP", "TMP", "USERNAME", "ProgramData",
        "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432",
        "PROCESSOR_ARCHITECTURE", "PROCESSOR_IDENTIFIER", "PROCESSOR_LEVEL", "PROCESSOR_REVISION",
        "OS", "NUMBER_OF_PROCESSORS",
    ];

    private static readonly string[] MinimalUnix =
        ["PATH", "HOME", "USER", "LOGNAME", "SHELL", "LANG", "LC_ALL", "LC_CTYPE", "TERM", "TMPDIR", "TMP", "TEMP", "DOTNET_ROOT"];

    /// <summary>The minimal list for THIS platform — what <c>ProcessRequest.Passthrough</c> is set to for a question launch.</summary>
    public static IReadOnlySet<string> Minimal { get; } = MinimalFor(OperatingSystem.IsWindows());

    /// <summary>The minimal list a given platform gets — a QUESTION, for the reason <see cref="ForPlatform"/> gives.</summary>
    public static IReadOnlySet<string> MinimalFor(bool isWindows) =>
        (isWindows ? MinimalWindows : MinimalUnix).ToFrozenSet(ComparerFor(isWindows));

    /// <summary>
    /// The allowlist a given platform gets — asked as a QUESTION rather than read off the host.
    /// </summary>
    /// <remarks>
    /// The platform is a parameter for one reason, and it is a testing one rather than a design
    /// ambition: read off the host, each machine only ever exercises its own branch, so the Unix
    /// entries are never asserted on a Windows developer's machine and the Windows ones never in a
    /// Linux CI. That matters most for the entry that matters most — <c>HOME</c> was the plan round's
    /// Blocking finding, the one whose absence fails every Node CLI in initialisation, and the only
    /// test that could have caught its loss was a test that cannot run where the work is done.
    /// A test that can only inspect what is PRESENT is the rule this answers.
    /// <para>It is not an injection seam and should not become one: this launcher starts processes on
    /// the machine it is running on, so a request to confine "as Windows" from Linux would describe a
    /// capability that does not exist.</para>
    /// </remarks>
    public static IReadOnlySet<string> ForPlatform(bool isWindows) =>
        ((string[])[.. Everywhere, .. isWindows ? WindowsOnly : UnixOnly]).ToFrozenSet(ComparerFor(isWindows));
}
