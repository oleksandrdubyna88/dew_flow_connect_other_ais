using System.Text.RegularExpressions;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Runners.Worktrees;

/// <summary>
/// The one place that decides how git is asked to work in a tree coai MADE — a round tree or a person's
/// review tree.
/// </summary>
/// <remarks>
/// <para>On Windows git refuses to create, read or remove a file whose absolute path passes 259
/// UTF-16 units (<see cref="Platform.WindowsPathLimits.FileUnits"/>) unless <c>core.longpaths</c> is on, and it is on nowhere by default. A round tree's root
/// is already 82 characters, so a tracked path of only 177 made <c>review_code</c> fail with "Could not
/// reset index file", which names the index while the cause is the path. Nothing about it is
/// confined to the checkout: <c>status</c> reads a clean tree as dirty, <c>worktree remove</c> drops the
/// registration and leaves the files, and a submodule's nested clone fails the same way
/// (probes P1-P10).</para>
/// <para><b>Per command, never a config write.</b> The flag travels as <c>-c</c> on the git process we
/// start, so no repository, no global and no system file is touched — the person's own git keeps the
/// setting it had. Every launch point that works on one of OUR trees goes through here, which is why a
/// git call added to one of them later inherits the flag instead of needing to remember it.</para>
/// <para><b>Windows only.</b> The key belongs to Git for Windows, and "git elsewhere ignores it" is a claim
/// about every git a Linux or macOS user might run. The argv there stays exactly what it was.</para>
/// </remarks>
internal static partial class TreeGit
{
    private static readonly string[] LongPaths = ["-c", "core.longpaths=true"];

    /// <summary>
    /// The setting that names no folder of hooks. On Windows it is not <c>/dev/null</c>: git-lfs writes its own hooks into the folder this
    /// names, and there it reads that as <c>dev\null</c> below the tree and makes it, so the tree held files nobody committed and a review
    /// tree could not be given back (measured 2026-12-30, Git for Windows 2.56.1). A device can be made into no folder on any system.
    /// </summary>
    internal static readonly string NoHooks = OperatingSystem.IsWindows() ? "core.hooksPath=//./NUL" : "core.hooksPath=/dev/null";

    /// <summary>
    /// No hook and no file monitor runs: a relative path in either setting (husky's <c>core.hooksPath</c>) names a script of
    /// the reviewed branch itself (issue #1199).
    /// </summary>
    private static readonly IReadOnlyList<string> NoScripts = ["-c", NoHooks, "-c", "core.fsmonitor=false"];

    /// <summary>
    /// One git command on a round tree or a review tree (issue #1201): no hook and no file monitor, and no relative folder in PATH,
    /// so that a program git starts by its name is never a file of the tree. A command that reads or writes the tree's files
    /// takes <see cref="FiltersOffAsync"/> as well.
    /// </summary>
    internal static ProcessRequest Request(string folder, TimeSpan budget, IReadOnlyList<string> args) =>
        new("git", Argv([.. NoScripts, .. args]), folder) { Timeout = budget, Environment = AbsolutePathOnly() };

    private static IReadOnlyDictionary<string, string?> AbsolutePathOnly()
    {
        var kept = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
            .Where(static folder => Path.IsPathFullyQualified(folder.Trim('"'))).ToList();

        // Removed when nothing is left: an empty PATH means the current folder to some shells.
        return new Dictionary<string, string?> { ["PATH"] = kept.Count > 0 ? string.Join(Path.PathSeparator, kept) : null };
    }

    /// <summary>What <c>git lfs install</c> writes, in its present and older forms: a program from PATH, given no path but the file's own.</summary>
    private static readonly HashSet<string> LfsCommands = new(StringComparer.Ordinal)
    {
        "git-lfs clean -- %f", "git-lfs clean %f",
        "git-lfs smudge -- %f", "git-lfs smudge %f", "git-lfs smudge --skip -- %f", "git-lfs smudge --skip %f",
        "git-lfs filter-process", "git-lfs filter-process --skip",
    };

    /// <summary>
    /// The flags that switch off the filter drivers configured for <paramref name="folder"/>, for a git command that reads or
    /// writes the files of a tree.
    /// </summary>
    /// <remarks>
    /// The branch's <c>.gitattributes</c> chooses which file goes through which driver, and a driver with a relative command
    /// runs a script of the branch. A filtered file is then checked out as it was committed. git-LFS is the one exception, by
    /// its exact commands: whether any other command would run a file of the branch cannot be read from its text.
    /// </remarks>
    /// <param name="lfs">Whether a git-LFS set up as <c>git lfs install</c> does it stays on, with the person's own skip settings; false leaves pointers.</param>
    /// <exception cref="WorktreeException">The filters could not be read, or one has a name that no flag can spell.</exception>
    internal static async Task<IReadOnlyList<string>> FiltersOffAsync(IProcessLauncher launcher, string folder, bool lfs, CancellationToken ct = default)
    {
        var asked = await launcher.RunAsync(
            Request(folder, ReviewTreeRoot.Asking, ["config", "--null", "--get-regexp", @"^(filter|lfs|credential)\.|^core\.(sshcommand|askpass|gitproxy)$"]), ct);
        var off = DriversToSwitchOff(asked.StdOut, lfs);

        if (off.FirstOrDefault(static driver => driver.Contains('=')) is { } unspellable)
        {
            throw new WorktreeException("config", $"'{unspellable}' could not be switched off: git takes no '=' in a name given by -c");
        }

        return Answered(asked)
            ? [.. off.SelectMany(static driver => (string[])["-c", $"{driver}.clean=", "-c", $"{driver}.smudge=", "-c", $"{driver}.process=", "-c", $"{driver}.required=false"])]
            : throw new WorktreeException("config", $"the repository's filters could not be read, so they could not be switched off: {asked.StdErr.Trim()}");
    }

    /// <summary>Whether git said what is configured. 1 is its "no such key".</summary>
    private static bool Answered(ProcessResult asked) => !asked.TimedOut && !asked.Cancelled && asked.ExitCode is 0 or 1;

    /// <summary>The drivers of the listing, as <c>filter.name</c>, but git-LFS when it is wanted and starts no further program.</summary>
    private static IReadOnlyList<string> DriversToSwitchOff(string listing, bool lfs)
    {
        // An entry is "key\nvalue", or the key alone when it has no value.
        var entries = listing.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(static entry => entry.Split('\n', 2)).ToList();
        var keepsLfs = lfs && !entries.Any(StartsMore);

        return [.. entries.Where(static entry => entry[0].StartsWith("filter.", StringComparison.Ordinal))
            .GroupBy(static entry => entry[0][..entry[0].LastIndexOf('.')], StringComparer.Ordinal)
            .Where(driver => !keepsLfs || !driver.All(IsOfLfs))
            .Select(static driver => driver.Key)];
    }

    /// <summary>
    /// A setting that makes git-LFS itself start a program somebody configured: an extension or a custom transfer, or, for its
    /// downloads, an ssh, proxy, credential or password command with a relative path in it.
    /// </summary>
    private static bool StartsMore(string[] entry) =>
        entry[0].StartsWith("lfs.extension.", StringComparison.OrdinalIgnoreCase)
        || entry[0].StartsWith("lfs.customtransfer.", StringComparison.OrdinalIgnoreCase)
        || (IsOfTransport(entry[0]) && entry.Length == 2 && NamesARelativePath(entry[1]));

    private static bool IsOfTransport(string key) =>
        key.StartsWith("core.", StringComparison.Ordinal) || (key.StartsWith("credential.", StringComparison.Ordinal) && key.EndsWith(".helper", StringComparison.Ordinal));

    /// <summary>Whether a word of a command is a path that starts at the current folder. A space inside a path is escaped or in quotes.</summary>
    private static bool NamesARelativePath(string command) =>
        RelativeWord.IsMatch(AbsoluteInQuotes.Replace(command.Replace("\\ ", "_", StringComparison.Ordinal), "_"));

    [GeneratedRegex("""(["'])(?:[A-Za-z]:|[/\\~$])[^"']*\1""")]
    private static partial Regex AbsoluteInQuotes { get; }

    [GeneratedRegex("""(?:^|[\s=])[!"']*[^\s/\\:~$"'!=][^\s/\\:"'=]*[/\\]""")]
    private static partial Regex RelativeWord { get; }

    /// <summary>Whether one setting of a driver is git-LFS's own: one of its commands, or <c>required</c>, which names none.</summary>
    private static bool IsOfLfs(string[] entry) =>
        entry[0].EndsWith(".required", StringComparison.Ordinal) || (entry.Length == 2 && LfsCommands.Contains(entry[1]));

    /// <summary>The arguments to start git with: <paramref name="args"/>, led by the long-path flag on Windows.</summary>
    internal static IReadOnlyList<string> Argv(IReadOnlyList<string> args) =>
        OperatingSystem.IsWindows() ? [.. LongPaths, .. args] : args;
}
