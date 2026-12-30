namespace CoaiMcp.Runners.Processes;

/// <summary>
/// Turning a bare command name into something <see cref="System.Diagnostics.Process"/> can start.
/// </summary>
/// <remarks>
/// <para><b>Found by the second real run (2026-08-31).</b> Every reviewer vendor here installs
/// through npm, and on Windows npm writes THREE shims: an extensionless shell script, a
/// <c>.cmd</c> and a <c>.ps1</c>. A shell resolves `codex` to `codex.cmd` through <c>PATHEXT</c>;
/// <c>Process.Start</c> with <c>UseShellExecute=false</c> does not — it looks for a file called
/// exactly `codex`, finds the extensionless SHELL script, and fails with "The system cannot find
/// the file specified". Which is why `which codex` on this machine answers a path that cannot be
/// executed by the very code that was about to run it.</para>
/// <para>So the resolution is ours: walk <c>PATH</c>, try the name as given and then each
/// <c>PATHEXT</c> suffix, in that order. On POSIX the name is returned unchanged — there is no
/// such gap there.</para>
/// <para>Pure apart from the file probe, and the probe is injected, so the whole table is a unit
/// test rather than something discovered on somebody's laptop.</para>
/// </remarks>
public static class ExecutableResolver
{
    /// <summary>The order Windows itself uses; the executable ones only — a `.py` shim is not ours to start.</summary>
    private static readonly string[] WindowsExtensions = [".exe", ".cmd", ".bat", ".com"];

    /// <summary>
    /// The path to start, or the name unchanged when nothing better was found — a caller that
    /// still fails then gets the OS's own message about the name the person configured.
    /// </summary>
    public static string Resolve(
        string command,
        bool isWindows,
        string? pathVariable,
        Func<string, bool> fileExists)
    {
        // An explicit path is the person's decision; never second-guess it.
        if (!isWindows || !IsBareName(command))
        {
            return command;
        }

        // Extensions FIRST, the bare name last: on Windows an extensionless file next to a `.cmd`
        // is npm's shell script, which Process.Start cannot execute — trying it first is exactly
        // the bug this class exists to fix, and the first version of it made that mistake.
        var candidates = Path.HasExtension(command)
            ? [command]
            : WindowsExtensions.Select(e => command + e).Append(command);

        // The separators come from the TARGET platform, not the host: this function is told which
        // platform it is resolving for, and a test that says `isWindows: true` on a Linux runner
        // must get Windows behaviour. Using Path.PathSeparator here made the suite pass locally
        // and fail in CI, which is the least useful place to learn it.
        foreach (var directory in WindowsFolders(pathVariable))
        {
            if (In(directory, candidates, isWindows: true, fileExists) is { Length: > 0 } found)
            {
                return found;
            }
        }

        return command;
    }

    /// <summary>
    /// The folders of a Windows <c>PATH</c> that a name is looked for in: the absolute ones, without the pair of quotes an entry may stand in.
    /// What a relative entry means depends on a current folder, this process's or a drive's, which can be a project, so it is passed over.
    /// </summary>
    internal static IEnumerable<string> WindowsFolders(string? pathVariable) =>
        (pathVariable ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static entry => entry is ['"', .. var inside, '"'] ? inside : entry)
            .Where(static folder => folder is [_, ':', '\\' or '/', ..] or ['\\' or '/', '\\' or '/', ..]);

    /// <summary>Whether <paramref name="command"/> is a name without a folder, which the OS would look up by its own rules.</summary>
    internal static bool IsBareName(string command) => !command.Contains('/') && !command.Contains('\\');

    /// <summary>
    /// The first of <paramref name="candidates"/> that exists in ONE <paramref name="directory"/>, as the path to start, or empty —
    /// the per-directory probe of <see cref="Resolve(string, bool, string?, Func{string, bool})"/>, shared with
    /// <c>KimiTools</c>, which asks it for <c>rg</c> and <c>fd</c> over a PATH of its own (E4.2 decision 2) rather than copy it.
    /// </summary>
    internal static string In(string directory, IEnumerable<string> candidates, bool isWindows, Func<string, bool> fileExists)
    {
        var separator = isWindows ? '\\' : '/';
        foreach (var candidate in candidates)
        {
            var full = $"{directory.TrimEnd(separator)}{separator}{candidate}";
            if (fileExists(full))
            {
                return full;
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Where a bare command is found on a POSIX <c>PATH</c> (<c>:</c>-separated) — the first directory holding it — or
    /// empty when none does.
    /// </summary>
    /// <remarks>
    /// <see cref="Resolve(string, bool, string?, Func{string, bool})"/> returns a POSIX name unchanged because the OS
    /// resolves it; this is for the caller that must know WHETHER it will, before choosing a fallback (agy on Linux:
    /// the PATH's agy wins, <c>~/.local/bin/agy</c> only when there is none). Pure apart from the injected probe,
    /// and separated by <c>:</c> and <c>/</c> whatever the host, like the Windows branch above.
    /// </remarks>
    public static string OnPosixPath(string command, string? pathVariable, Func<string, bool> fileExists) =>
        (pathVariable ?? string.Empty)
            .Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(directory => $"{directory.TrimEnd('/')}/{command}")
            .FirstOrDefault(fileExists) ?? string.Empty;

    /// <summary>
    /// A file that exists and, off Windows, carries an execute bit — what an installed CLI candidate must be to count (DL5 of the "kimi and vibe on linux" plan: a stray file named <c>vibe</c>, <c>kimi</c> or
    /// <c>rg</c> is not an install). The one implementation Vibe's and Kimi's searches share.
    /// </summary>
    public static bool IsInstalledFile(string path) =>
        File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0);

    /// <summary>The same, against this machine — on Windows also in its two system folders, which <c>CreateProcess</c> searches whatever <c>PATH</c> says.</summary>
    public static string Resolve(string command) =>
        Resolve(command, OperatingSystem.IsWindows(), SearchPath(), File.Exists);

    private static string? SearchPath() =>
        OperatingSystem.IsWindows()
            ? $"{Environment.GetEnvironmentVariable("PATH")};{Environment.SystemDirectory};{Environment.GetFolderPath(Environment.SpecialFolder.Windows)}"
            : Environment.GetEnvironmentVariable("PATH");
}
