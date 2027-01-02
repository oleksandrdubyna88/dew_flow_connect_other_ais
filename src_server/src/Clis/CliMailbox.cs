using System.Text.RegularExpressions;

namespace CoaiServer;

/// <summary>What the updater answered to one request.</summary>
/// <param name="Reason">One of the updater's own codes (<see cref="CliReasons"/>), never a text of a vendor.</param>
public sealed record CliAnswer(bool Done, string Reason, string Version)
{
    public static CliAnswer Not(string reason) => new(false, reason, string.Empty);
}

/// <summary>The folders that this server and <c>deploy/cli-updater/coai-cli-updater.sh</c> share (issue #1292).</summary>
/// <remarks>
/// <para>The updater is another system user. This server can only ask, with a small file, for one of five fixed things, and can only read
/// what is installed: that is why a review which runs as this server cannot change the programs of the next one.</para>
/// <para>A request is written beside the watched folder and RENAMED into it, taken by the updater with a rename, and withdrawn here with a
/// rename as well. So a request is either taken or withdrawn, never both, and one that was withdrawn can never run later.</para>
/// </remarks>
public sealed partial class CliMailbox(string clis, string requests, TimeSpan? pickUp = null, TimeSpan? tick = null)
{
    private readonly TimeSpan _pickUp = pickUp ?? TimeSpan.FromSeconds(30);
    private readonly TimeSpan _tick = tick ?? TimeSpan.FromMilliseconds(500);

    private string Watched => Path.Combine(requests, "new");

    /// <summary>This server's own folder, where a request is written and where a withdrawn one ends.</summary>
    private string Mine => Path.Combine(requests, "mine");

    /// <summary>Why no CLI can be updated on this machine, or empty.</summary>
    public string NotSetUp(string? searchPath) =>
        clis.Length == 0 || requests.Length == 0 ? "Updates from here are not set up on this server. deploy/README.md says how."
        : new[] { Watched, Mine, Path.Combine(clis, "bin"), Path.Combine(clis, "status") }.FirstOrDefault(d => !Directory.Exists(d)) is { } missing
            ? $"Updates from here are not set up completely on this server: {missing} is not there."
        : LeadsHere(searchPath) ? string.Empty
        : $"Updates from here are not set up completely on this server: {Path.Combine(clis, "bin")} must come first on its PATH.";

    /// <summary>Anything before this folder on the PATH would win over it, and an update would change nothing that runs.</summary>
    private bool LeadsHere(string? searchPath) =>
        string.Equals(
            (searchPath ?? string.Empty).Split(Path.PathSeparator)[0].TrimEnd(Path.DirectorySeparatorChar),
            Path.Combine(clis, "bin"),
            StringComparison.Ordinal);

    public static string ReleaseOf(string operation, string cli) => $"{cli}-{operation}";

    /// <summary>The prepared program itself, which nothing but the trial review starts.</summary>
    public string EntryOf(string operation, string cli) => Path.Combine(clis, "releases", ReleaseOf(operation, cli), "bin", cli);

    /// <summary>The release that a review started now would run, or empty.</summary>
    public string InUse(string cli) => Target(Path.Combine(clis, "bin", cli));

    public string VersionInUse(string cli) => VersionOf(InUse(cli));

    /// <summary>The release one press away, or empty when there is none to go back to.</summary>
    public string Previous(string cli) =>
        Target(Path.Combine(clis, "previous", cli)) is var previous && previous != InUse(cli) && VersionOf(previous).Length > 0 ? previous : string.Empty;

    /// <summary>Asks for one thing and waits until the updater has done it, has failed, or has not answered in time.</summary>
    /// <param name="wait">How long it may stay untaken. Longer than usual only where an earlier request may still be at work.</param>
    public async Task<CliAnswer> AskAsync(string operation, string action, string cli, TimeSpan limit, Action<string>? onStep, CancellationToken ct, TimeSpan? wait = null)
    {
        var name = $"{operation}.{action}";
        Put(name, $"{operation} {action} {cli}\n");
        if (!await TakenAsync(name, wait ?? _pickUp, ct))
        {
            return CliAnswer.Not(CliReasons.NobodyAnswers);
        }

        var until = DateTimeOffset.UtcNow + limit;
        while (DateTimeOffset.UtcNow < until)
        {
            var (step, answer) = Read(name);
            if (answer is not null)
            {
                return answer;
            }

            onStep?.Invoke(step);
            await Task.Delay(_tick, ct);
        }

        return CliAnswer.Not(CliReasons.TookTooLong);
    }

    /// <summary>Takes back everything the updater has not taken yet, and says what that was. For a server that finds work of the one before it.</summary>
    public IReadOnlyList<string> WithdrawAll() =>
        requests.Length > 0 && Directory.Exists(Watched)
            ? [.. Directory.GetFiles(Watched).Select(f => Path.GetFileName(f)).Where(Withdrawn)]
            : [];

    private void Put(string name, string line)
    {
        var written = Path.Combine(Mine, name);
        File.WriteAllText(written, line);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(written, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }

        File.Move(written, Path.Combine(Watched, name), overwrite: true);
    }

    private async Task<bool> TakenAsync(string name, TimeSpan wait, CancellationToken ct)
    {
        var until = DateTimeOffset.UtcNow + wait;
        while (File.Exists(Path.Combine(Watched, name)))
        {
            if (DateTimeOffset.UtcNow >= until)
            {
                return !Withdrawn(name);
            }

            await Task.Delay(_tick, ct);
        }

        return true;
    }

    /// <summary>True when the request is ours again. False when the updater was quicker: then it is followed to its end.</summary>
    private bool Withdrawn(string name)
    {
        var (waiting, ours) = (Path.Combine(Watched, name), Path.Combine(Mine, name));
        try
        {
            File.Move(waiting, ours, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Taken a moment ago, or our own folder is gone or closed to us. Then it must not run later all the same, and only who was
            // quicker stays unknown.
            TryDelete(waiting);

            return false;
        }

        TryDelete(ours);

        return true;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // One file that cannot go must not keep the others waiting.
        }
    }

    private (string Step, CliAnswer? Answer) Read(string name)
    {
        var said = Lines(Path.Combine(clis, "status", name));
        var step = said.GetValueOrDefault("step", "started");

        return (step, step is "done" or "failed"
            ? new CliAnswer(step == "done", said.GetValueOrDefault("reason", string.Empty), Clean(said.GetValueOrDefault("version")))
            : null);
    }

    private static Dictionary<string, string> Lines(string path)
    {
        try
        {
            return File.ReadAllLines(path)
                .Select(line => line.Split('=', 2))
                .Where(pair => pair.Length == 2)
                .GroupBy(pair => pair[0], StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public string VersionOf(string release)
    {
        try
        {
            return release.Length == 0 ? string.Empty : Clean(File.ReadAllText(Path.Combine(clis, "releases", release, "VERSION")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <summary>The release folder that <c>../releases/&lt;release&gt;/bin/&lt;cli&gt;</c> names, or empty.</summary>
    private static string Target(string link)
    {
        var parts = (new FileInfo(link).LinkTarget ?? string.Empty).Split('/');

        return parts is ["..", "releases", var release, ..] ? release : string.Empty;
    }

    private static string Clean(string? version) => VersionNumber().Match(version ?? string.Empty).Value;

    [GeneratedRegex(@"[0-9]+(\.[0-9]+)+[0-9A-Za-z.+-]{0,40}", RegexOptions.CultureInvariant)]
    internal static partial Regex VersionNumber();
}
