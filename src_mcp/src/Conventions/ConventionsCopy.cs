using System.Globalization;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Conventions;

/// <summary>What a reader of the copy is given: off, no usable copy (and why), or the copy.</summary>
internal abstract record ConventionsView
{
    private ConventionsView()
    {
    }

    /// <summary>The setting is <c>off</c>.</summary>
    public sealed record Off : ConventionsView;

    /// <summary>No copy can be served — a refused source, or a source with no usable copy yet.</summary>
    public sealed record None(string Source, string Reason) : ConventionsView;

    /// <summary>The copy of the CURRENT source.</summary>
    /// <param name="Commit">The latest commit a refresh saw, or <c>local folder</c>.</param>
    /// <param name="AgeNote">How old the copy is, and why it may be older than it should be (a failed or forbidden refresh).</param>
    public sealed record Ready(
        string Source, string Path, string Revision, string Commit, DateTime? FetchedUtc, string AgeNote) : ConventionsView;
}

/// <summary>How one refresh ended. Every outcome but <see cref="Published"/> leaves the old copy exactly as it was.</summary>
internal enum RefreshResult
{
    Published,
    Unchanged,
    Off,
    Refused,
    Busy,
    NotPermitted,
    Failed,
}

/// <summary>
/// coai's own copy of the shared conventions — the latest <c>main</c> of a source, with no pin (plan §2).
/// </summary>
/// <remarks>
/// <para><b>One folder per source</b>, <c>&lt;data dir&gt;/conventions/&lt;source key&gt;/</c>, holding
/// <c>CONVENTIONS.md</c>, <c>state.json</c> and the lock. Every reader computes the folder from the CURRENT setting when
/// it reads, so it can only reach the current source's copy; <c>off</c> serves nothing and deletes nothing.</para>
/// <para><b>Rebuilt only when the content changes:</b> a refresh that finds the same revision touches only
/// <c>state.json</c>.</para>
/// <para><b>A shared data directory</b> (group-writable, as on a shared server) gets setgid group-writable folders and
/// group-writable files whatever the process umask; a user who still cannot write serves the existing copy read-only and
/// says so.</para>
/// </remarks>
internal sealed class ConventionsCopy(
    string dataDir, Func<ConventionsSource> source, IProcessLauncher launcher, Func<DateTime> utcNow, Serilog.ILogger log)
{
    /// <summary>The subfolder of the data directory every source's copy lives under.</summary>
    public const string FolderName = "conventions";

    /// <summary>A clone that has not finished in this long is not going to (plan §2.2).</summary>
    public static readonly TimeSpan CloneLimit = TimeSpan.FromSeconds(30);

    /// <summary>How often a round may ask the source again.</summary>
    public static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(1);

    /// <summary>How soon a round tries again after a refresh that left no usable copy.</summary>
    public static readonly TimeSpan RetryWithoutACopy = TimeSpan.FromMinutes(5);

    /// <summary>A source folder nobody refreshed for this long is deleted at start.</summary>
    public static readonly TimeSpan KeepUnused = TimeSpan.FromDays(30);

    private const string LockName = ".lock";

    /// <summary>The copy of this process: the data directory's settings file under the environment, read afresh at every call.</summary>
    public static ConventionsCopy For(string dataDir, IProcessLauncher launcher, Serilog.ILogger log) =>
        new(dataDir,
            () => ConventionsSource.From(Server.DeviceLimits.Layered(dataDir, Environment.GetEnvironmentVariable)),
            launcher, () => DateTime.UtcNow, log);

    /// <summary>The source the setting names NOW.</summary>
    public ConventionsSource Current() => source();

    /// <summary>The folder of a source's copy.</summary>
    public string FolderOf(ConventionsSource of) => Path.Combine(dataDir, FolderName, of.Key);

    /// <summary>
    /// The copy as it stands — never fetched. A folder source is read again (its files, not the network) and republished
    /// only when its revision changed.
    /// </summary>
    public async Task<ConventionsView> ReadAsync(CancellationToken ct = default)
    {
        var now = source();
        switch (now)
        {
            case ConventionsSource.Off:
                return new ConventionsView.Off();
            case ConventionsSource.Refused refused:
                return new ConventionsView.None(string.Empty, refused.Reason);
            case ConventionsSource.Folder:
                await RefreshAsync(now, ct);
                break;
        }

        var view = View(now);
        if (now is not ConventionsSource.Url || !RefreshRunning(FolderOf(now)))
        {
            return view;
        }

        return view switch
        {
            ConventionsView.None none => none with { Reason = $"{none.Reason}; a refresh is running now — call again in a minute" },
            ConventionsView.Ready ready => ready with { AgeNote = $"{ready.AgeNote}; a refresh is running now" },
            _ => view,
        };
    }

    /// <summary>Whether another refresh holds the source folder's lock right now.</summary>
    private bool RefreshRunning(string folder)
    {
        if (!File.Exists(Path.Combine(folder, LockName)))
        {
            return false;
        }

        try
        {
            using var held = TryLock(folder);
            return held is null;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task WaitForRefreshAsync(string folder, CancellationToken ct)
    {
        var until = utcNow() + CloneLimit + TimeSpan.FromSeconds(5);
        while (RefreshRunning(folder) && utcNow() < until)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
        }
    }

    /// <summary>
    /// The copy a review round reads: a URL source is refreshed first when its last attempt is over an hour old or it has
    /// no usable copy yet (a first review on a fresh install, or a source just changed), within <see cref="CloneLimit"/>.
    /// </summary>
    public async Task<ConventionsView> ForRoundAsync(CancellationToken ct = default)
    {
        var now = source();
        if (now is ConventionsSource.Url)
        {
            // Due only decides whether to START a refresh. A round that finds no usable copy waits for one that is
            // already running (a first round on a fresh install meets the start-up clone), within the clone's own limit.
            if (Due(now))
            {
                await RefreshAsync(now, ct);
            }

            if (View(now) is ConventionsView.None)
            {
                await WaitForRefreshAsync(FolderOf(now), ct);
            }
        }

        return await ReadAsync(ct);
    }

    /// <summary>Refreshes the current source.</summary>
    public Task<RefreshResult> RefreshAsync(CancellationToken ct = default) => RefreshAsync(source(), ct);

    /// <summary>
    /// Refreshes <paramref name="of"/> into ITS folder — the folder of the source it started with, so a refresh still
    /// running when the setting changes never lands in the new source's folder.
    /// </summary>
    private async Task<RefreshResult> RefreshAsync(ConventionsSource of, CancellationToken ct)
    {
        if (of is ConventionsSource.Off)
        {
            return RefreshResult.Off;
        }

        if (of is ConventionsSource.Refused refused)
        {
            log.Warning("shared conventions: {Reason}", refused.Reason);
            return RefreshResult.Refused;
        }

        if (!Directory.Exists(dataDir))
        {
            // Never made here: a data folder that is not there is the installer's to make, not a refresh's.
            log.Warning("shared conventions: the data folder {DataDir} is not there, so no copy can be kept", dataDir);
            return RefreshResult.Failed;
        }

        var folder = FolderOf(of);
        FileStream? held;
        try
        {
            await MakeFolderAsync(Path.Combine(dataDir, FolderName), ct);
            await MakeFolderAsync(folder, ct);
            held = TryLock(folder);
        }
        catch (UnauthorizedAccessException)
        {
            log.Information("shared conventions: refresh not permitted for this user; the copy at {Folder} is served read-only", folder);
            return RefreshResult.NotPermitted;
        }

        if (held is null)
        {
            return RefreshResult.Busy;
        }

        using (held)
        {
            return await RefreshHeldAsync(of, folder, ct);
        }
    }

    private async Task<RefreshResult> RefreshHeldAsync(ConventionsSource of, string folder, CancellationToken ct)
    {
        var before = StateOf(folder);
        var attempt = utcNow();
        try
        {
            WriteState(folder, before with { Source = of.Shown, LastAttemptUtc = attempt });
            var (files, commit, error) = of is ConventionsSource.Url url
                ? await CloneAsync(url.Value, ct)
                : await FolderFilesAsync(((ConventionsSource.Folder)of).Path, ct);
            if (error.Length == 0 && files.Count == 0)
            {
                // A mistyped folder or a repository with no rule files is not a copy: the previous one stays.
                error = "the source holds no rule files (*.md outside tools/, .github/ and dot-folders)";
            }

            if (error.Length > 0)
            {
                WriteState(folder, before with { Source = of.Shown, LastAttemptUtc = attempt, LastError = error });
                log.Warning("shared conventions: the refresh of {Source} failed — {Error}; the previous copy stays", of.Shown, error);
                return RefreshResult.Failed;
            }

            return Publish(of, folder, before, ConventionsBundle.Ordered(files), commit, attempt);
        }
        catch (UnauthorizedAccessException)
        {
            log.Information("shared conventions: refresh not permitted for this user; the copy at {Folder} is served read-only", folder);
            return RefreshResult.NotPermitted;
        }
        catch (IOException e)
        {
            log.Warning("shared conventions: the refresh of {Source} could not write its copy — {Error}", of.Shown, e.Message);
            return RefreshResult.Failed;
        }
    }

    private RefreshResult Publish(
        ConventionsSource of, string folder, ConventionsState before, IReadOnlyList<SharedFile> files, string commit, DateTime attempt)
    {
        var revision = ConventionsBundle.RevisionOf(files);
        var bundle = Path.Combine(folder, ConventionsBundle.FileName);
        // Judged by the bundle ON DISK, not state.json: a crash between the two writes must not leave a mislabelled copy for good.
        var changed = revision != ConventionsBundle.RevisionOnDisk(bundle);
        if (changed)
        {
            WriteAtomically(folder, ConventionsBundle.FileName, ConventionsBundle.Render(of.Shown, revision, files));
        }

        WriteState(folder, new ConventionsState(
            of.Shown, revision, changed ? commit : before.FirstCommit, commit, attempt, attempt, string.Empty));
        log.Information(
            "shared conventions: {Source} at {Commit}, revision {Revision} ({Files} file(s)){Changed}",
            of.Shown, commit, revision, files.Count, changed ? ", published" : ", unchanged");

        return changed ? RefreshResult.Published : RefreshResult.Unchanged;
    }

    /// <summary>The view of <paramref name="of"/>'s folder: served only when its state says it is THIS source's copy.</summary>
    private ConventionsView View(ConventionsSource of)
    {
        var folder = FolderOf(of);
        var bundle = Path.Combine(folder, ConventionsBundle.FileName);
        var state = StateOf(folder);
        if (!File.Exists(bundle) || state.Revision.Length == 0 || state.Source != of.Shown)
        {
            var why = state.LastError.Length > 0 ? $" (the last refresh failed: {state.LastError})" : string.Empty;
            return new ConventionsView.None(of.Shown, $"the selected source has no usable copy yet{why}");
        }

        return new ConventionsView.Ready(of.Shown, bundle, state.Revision, state.LatestCommit, state.FetchedUtc, AgeNote(state));
    }

    private string AgeNote(ConventionsState state)
    {
        var age = state.FetchedUtc is { } fetched ? $"fetched {Ago(utcNow() - fetched)} ago" : "fetch time unknown";
        return state.LastError.Length > 0 && state.LastAttemptUtc > state.FetchedUtc
            ? $"{age}; the last refresh failed ({state.LastError}), so this copy may be behind its source"
            : CanWrite(FolderOf(source())) ? age : $"{age}; refresh not permitted for this user";
    }

    private static string Ago(TimeSpan age) =>
        age.TotalMinutes < 1 ? "under a minute"
        : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min"
        : age.TotalDays < 2 ? $"{(int)age.TotalHours} h"
        : $"{(int)age.TotalDays} days";

    private bool Due(ConventionsSource of)
    {
        var state = StateOf(FolderOf(of));
        // With no usable copy a round tries again sooner than hourly, but not on every round: an unreachable source
        // would otherwise hold each round for the whole clone limit.
        return state.LastAttemptUtc is not { } last || utcNow() - last >= RefreshEvery
            || (View(of) is not ConventionsView.Ready && utcNow() - last >= RetryWithoutACopy);
    }

    /// <summary>
    /// <c>git clone --depth 1 --branch main -- &lt;url&gt;</c> into a scratch folder, then the tracked <c>*.md</c> files it
    /// holds. Never a prompt: a private or mistyped URL fails at once.
    /// </summary>
    private async Task<(IReadOnlyList<SharedFile> Files, string Commit, string Error)> CloneAsync(string url, CancellationToken ct)
    {
        var scratch = Directory.CreateTempSubdirectory("coai-conventions-").FullName;
        try
        {
            var target = Path.Combine(scratch, "src");
            var clone = await GitAsync(scratch, ct, "clone", "--depth", "1", "--branch", "main", "--quiet", "--", url, target);
            if (clone.Length > 0)
            {
                return ([], string.Empty, clone);
            }

            var (listed, commit, error) = await TrackedAsync(target, ct);
            return error.Length > 0 ? ([], string.Empty, error) : (ReadAll(target, listed), commit, string.Empty);
        }
        finally
        {
            TryDelete(scratch);
        }
    }

    /// <summary>A folder source: its tracked <c>*.md</c> when it is a git working tree, else every <c>*.md</c> under it.</summary>
    private async Task<(IReadOnlyList<SharedFile> Files, string Commit, string Error)> FolderFilesAsync(string folder, CancellationToken ct)
    {
        if (!Directory.Exists(folder))
        {
            return ([], string.Empty, "the conventions folder does not exist");
        }

        if (Path.Exists(Path.Combine(folder, ".git")))
        {
            var (listed, _, error) = await TrackedAsync(folder, ct);
            return error.Length > 0 ? ([], string.Empty, error) : (ReadAll(folder, listed), "local folder", string.Empty);
        }

        var walk = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        // A folder that holds coai's data directory must not read coai's own copies back in.
        var copies = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(dataDir, FolderName))) + Path.DirectorySeparatorChar;
        var paths = Directory.EnumerateFiles(folder, "*.md", walk)
            .Where(p => !Path.GetFullPath(p).StartsWith(copies, StringComparison.Ordinal))
            .Select(p => Path.GetRelativePath(folder, p).Replace('\\', '/'));
        return (ReadAll(folder, paths), "local folder", string.Empty);
    }

    private async Task<(IReadOnlyList<string> Paths, string Commit, string Error)> TrackedAsync(string tree, CancellationToken ct)
    {
        var head = await launcher.RunAsync(Git(tree, "-C", tree, "rev-parse", "HEAD"), ct);
        var listed = await launcher.RunAsync(Git(tree, "-C", tree, "ls-files", "-z", "--", "*.md"), ct);
        if (listed.ExitCode != 0)
        {
            return ([], string.Empty, $"git ls-files failed: {LastLine(listed.StdErr)}");
        }

        var commit = head.ExitCode == 0 ? head.StdOut.Trim() : string.Empty;
        return ([.. listed.StdOut.Split('\0', StringSplitOptions.RemoveEmptyEntries)], commit, string.Empty);
    }

    private static List<SharedFile> ReadAll(string root, IEnumerable<string> relative) =>
        [.. relative
            .Where(ConventionsBundle.Keeps)
            .Select(p => (Path: p, Full: Path.Combine(root, p.Replace('/', Path.DirectorySeparatorChar))))
            .Where(p => File.Exists(p.Full) && !File.GetAttributes(p.Full).HasFlag(FileAttributes.ReparsePoint))
            .Select(p => new SharedFile(p.Path, File.ReadAllText(p.Full)))];

    private async Task<string> GitAsync(string cwd, CancellationToken ct, params string[] args)
    {
        var result = await launcher.RunAsync(Git(cwd, args) with { Timeout = CloneLimit }, ct);
        return result.TimedOut ? $"git did not finish in {CloneLimit.TotalSeconds:0} s"
            : result.ExitCode != 0 ? $"git {args[0]} failed: {LastLine(result.StdErr)}"
            : string.Empty;
    }

    /// <summary>git with no prompt of any kind: no terminal, no credential manager window, no ssh question.</summary>
    private static ProcessRequest Git(string cwd, params string[] args) => new("git", args, cwd)
    {
        Environment = new Dictionary<string, string?>
        {
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GCM_INTERACTIVE"] = "never",
            ["GIT_SSH_COMMAND"] = Environment.GetEnvironmentVariable("GIT_SSH_COMMAND") is { Length: > 0 } own ? own : "ssh -o BatchMode=yes",
        },
        Timeout = CloneLimit,
    };

    private static string LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "no message";

    private static ConventionsState StateOf(string folder)
    {
        try
        {
            var path = Path.Combine(folder, ConventionsState.FileName);
            return File.Exists(path) ? ConventionsState.Parse(File.ReadAllText(path)) : ConventionsState.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return ConventionsState.Empty;
        }
    }

    private void WriteState(string folder, ConventionsState state) =>
        WriteAtomically(folder, ConventionsState.FileName, state.ToJson());

    /// <summary>A temporary file beside the real one, its mode set, then renamed over it — a reader never sees half a file.</summary>
    private void WriteAtomically(string folder, string name, string text)
    {
        var temp = Path.Combine(folder, $".{name}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, text);
            SetFileMode(temp);
            File.Move(temp, Path.Combine(folder, name), overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    /// <summary>The lock of a source folder, taken without waiting — null when another refresh holds it.</summary>
    private FileStream? TryLock(string folder)
    {
        var path = Path.Combine(folder, LockName);
        var existed = File.Exists(path);
        try
        {
            var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (!existed)
            {
                SetFileMode(path);
            }

            return stream;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Whether this user may refresh a source folder: write to it and open its lock.</summary>
    private static bool CanWrite(string folder)
    {
        if (OperatingSystem.IsWindows() || !Directory.Exists(folder))
        {
            return true;
        }

        try
        {
            using var probe = new FileStream(Path.Combine(folder, LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            // Held by a refresh running now: whoever it is, the folder is writable.
            return true;
        }
    }

    /// <summary>Whether the data directory is shared by a group (group-writable): then the copy is too.</summary>
    private bool Shared() =>
        !OperatingSystem.IsWindows() && Directory.Exists(dataDir)
        && (File.GetUnixFileMode(dataDir) & UnixFileMode.GroupWrite) != 0;

    private async Task MakeFolderAsync(string folder, CancellationToken ct)
    {
        if (Directory.Exists(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var shared = Shared();
        TrySetMode(folder, shared
            ? UnixFileMode.SetGroup | (UnixFileMode)Convert.ToInt32("775", 8)
            : (UnixFileMode)Convert.ToInt32("755", 8));
        if (shared)
        {
            // The data directory's group, so every user of the group can refresh, replace and delete. Best effort: a user
            // outside that group keeps their own group, and the read-only answer covers the rest.
            await launcher.RunAsync(new ProcessRequest("chgrp", ["--reference=" + dataDir, "--", folder], dataDir) { Timeout = TimeSpan.FromSeconds(10) }, ct);
        }
    }

    private void SetFileMode(string file)
    {
        if (!OperatingSystem.IsWindows())
        {
            TrySetMode(file, (UnixFileMode)Convert.ToInt32(Shared() ? "664" : "644", 8));
        }
    }

    private void TrySetMode(string path, UnixFileMode mode)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(path, mode);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Debug("shared conventions: could not set the mode of {Path}: {Error}", path, e.Message);
        }
    }

    /// <summary>
    /// Deletes the folders of sources nobody refreshed for <see cref="KeepUnused"/> — never the current source's, and
    /// each only under its own lock.
    /// </summary>
    public void PruneStale()
    {
        var root = Path.Combine(dataDir, FolderName);
        if (!Directory.Exists(root))
        {
            return;
        }

        // Only a working source may prune: `off` or a refused value deletes nothing (plan §2.2).
        var of = source();
        if (of is not (ConventionsSource.Url or ConventionsSource.Folder))
        {
            return;
        }

        var current = of.Key;
        foreach (var folder in Directory.EnumerateDirectories(root))
        {
            // Only coai's own source folders: a 16-hex name and a real folder, never a link a group member put there.
            if (!IsSourceFolder(folder) || Path.GetFileName(folder) == current || !Stale(folder))
            {
                continue;
            }

            try
            {
                using (var held = TryLock(folder))
                {
                    // Judged again under the lock: a refresh may have used this source since the first look.
                    if (held is null || !Stale(folder))
                    {
                        continue;
                    }

                    foreach (var file in Directory.EnumerateFiles(folder).Where(f => Path.GetFileName(f) != LockName))
                    {
                        File.Delete(file);
                    }
                }

                // After the lock is released: the lock file, then the folder only if it is empty. A refresh that took
                // the lock in between has written its state there, and a non-recursive delete leaves it alone.
                File.Delete(Path.Combine(folder, LockName));
                Directory.Delete(folder, recursive: false);
                log.Information("shared conventions: removed the copy of a source unused for {Days} days ({Folder})", KeepUnused.TotalDays, folder);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                log.Debug("shared conventions: could not remove {Folder}: {Error}", folder, e.Message);
            }
        }
    }

    private static bool IsSourceFolder(string folder)
    {
        var name = Path.GetFileName(folder);
        return name.Length == 16 && name.All(char.IsAsciiHexDigitLower)
            && !new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint);
    }

    private bool Stale(string folder)
    {
        var last = StateOf(folder).LastAttemptUtc ?? Directory.GetLastWriteTimeUtc(folder);
        return utcNow() - last > KeepUnused;
    }

    private static void TryDelete(string folder)
    {
        try
        {
            // Git marks its object files read-only on Windows; a plain recursive delete would leave every clone behind.
            CoaiMcp.Runners.Files.GitScratch.DeleteEvenIfReadOnly(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A scratch clone left in the temporary folder is the system's to clean.
        }
    }

    /// <summary>
    /// The start-up refresh (plan §2.2): in the background, never blocking and never fatal — the current source, then the
    /// sources nobody used for a month.
    /// </summary>
    public static Task RefreshInBackground(string dataDir, IProcessLauncher launcher, Serilog.ILogger log, CancellationToken ct) =>
        Task.Run(async () =>
        {
            try
            {
                var copy = For(dataDir, launcher, log);
                await copy.RefreshAsync(ct);
                copy.PruneStale();
            }
            catch (OperationCanceledException)
            {
                // The server is ending; the next round or start refreshes.
            }
            catch (Exception e)
            {
                log.Warning(e, "shared conventions: the start-up refresh failed");
            }
        }, CancellationToken.None);

    /// <summary>For a log line or a reply: a time as UTC text.</summary>
    public static string Utc(DateTime? time) =>
        time is { } t ? t.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture) : "unknown";
}
