using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>One file the run will copy: its path relative to the data folder, and whether it is a ledger or a log that is only ever appended to (D9).</summary>
internal sealed record BackupListed(string Path, long Size, bool AppendOnly);

/// <summary>What is in the set right now, and what was left out on purpose with its reason.</summary>
internal sealed record BackupListing(IReadOnlyList<BackupListed> Files, IReadOnlyList<BackupLeftOut> LeftOut);

/// <summary>
/// The manifest builder's list (E1.S4 of <c>todo/PLAN_data_folder_backup.md</c>): every file of the data folder that <see cref="BackupSet"/> says is copied, minus
/// the files that mean something only to a process that is alive. Each left-out file is named with its reason, in the manifest, so a person reading it can see what
/// a backup does not hold and why.
/// </summary>
/// <remarks>
/// <para><b>Left out, by name, wherever they are:</b> <c>*.lock</c> and <c>job.lock</c> (<see cref="LockFile"/>: held exclusive by their owner, they carry no content, and on Windows
/// a held one cannot be opened at all), <c>*.turn</c> (<see cref="TurnFile"/>: the turn a session writer holds), <c>lease</c> and <c>heartbeat</c> (<see cref="LeaseFile"/>: the
/// claim of a role job's runner; a copy would hand a restored folder a claim on a runner that is not there), and <c>*.tmp</c> and <c>*.writing</c> (<see cref="TemporaryFile"/>:
/// a writer's file that is about to be renamed or removed).</para>
/// <para><b>Left out by the entry's own rule:</b> in <c>roles/jobs/</c> only the folders of jobs that are over (<see cref="JobNotOver"/>), and at the top of such a folder never the
/// <c>Leave</c> list (<see cref="RunnerOnly"/>) — the rule the extension's move already applies.</para>
/// <para>A link or a reparse point is never followed: the file is left out (<see cref="Link"/>), so a link planted in the data folder cannot make a backup read what it points at.</para>
/// </remarks>
internal static partial class BackupFileLister
{
    public const string LockFile = "lock-file";

    public const string TurnFile = "turn-file";

    public const string LeaseFile = "lease-file";

    public const string TemporaryFile = "temporary-file";

    public const string JobNotOver = "job-not-over";

    public const string RunnerOnly = "runner-only";

    public const string Link = "link";

    private static readonly string[] OverStates = ["succeeded", "failed", "cancelled", "lost"];

    public static BackupListing List(string dataDir)
    {
        var files = new List<BackupListed>();
        var left = new List<BackupLeftOut>();
        foreach (var entry in BackupSet.Entries.Where(entry => entry.Fate == BackupFate.Copy))
        {
            if (entry.IsDirectory)
            {
                if (IsLink(Path.Combine(dataDir, entry.Path.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar))))
                {
                    left.Add(new BackupLeftOut(entry.Path, Link));
                    continue;
                }

                Walk(dataDir, entry.Path.TrimEnd('/'), entry, files, left);
            }
            else
            {
                AddFile(dataDir, entry.Path, entry, files, left);
            }
        }

        return new BackupListing(
            [.. files.OrderBy(file => file.Path, StringComparer.Ordinal)],
            [.. left.OrderBy(item => item.Path, StringComparer.Ordinal)]);
    }

    /// <summary>The reason a file name is never in a backup, or empty. Judged on the NAME alone.</summary>
    public static string ReasonOf(string name) =>
        name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) ? LockFile
        : name.EndsWith(".turn", StringComparison.OrdinalIgnoreCase) ? TurnFile
        : name.Equals("lease", StringComparison.OrdinalIgnoreCase) || name.Equals("heartbeat", StringComparison.OrdinalIgnoreCase) ? LeaseFile
        : name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".writing", StringComparison.OrdinalIgnoreCase) ? TemporaryFile
        : string.Empty;

    /// <summary>The sentence for a reason word, for the notice and the status.</summary>
    public static string SentenceOf(string reason) => reason switch
    {
        LockFile => "a lock file: held by its owner and carrying no content",
        TurnFile => "a turn file: held by a session writer and carrying no content",
        LeaseFile => "a runner's lease or heartbeat: it means something only while that runner lives",
        TemporaryFile => "a temporary file of a writer that is about to rename or remove it",
        JobNotOver => "a role job that is not over: its runner is on this machine",
        RunnerOnly => "a file that means something only while a job's runner lives",
        Link => "a link: never followed, so a backup cannot read what it points at",
        _ => reason,
    };

    private static void Walk(string dataDir, string relativeFolder, BackupEntry entry, List<BackupListed> files, List<BackupLeftOut> left)
    {
        var folder = Path.Combine(dataDir, relativeFolder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var child in Directory.EnumerateFileSystemEntries(folder).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(child);
            var relative = relativeFolder + "/" + name;
            if (IsLink(child))
            {
                left.Add(new BackupLeftOut(relative, Link));
            }
            else if (Directory.Exists(child))
            {
                WalkChild(dataDir, relative, entry, files, left);
            }
            else
            {
                AddFile(dataDir, relative, entry, files, left);
            }
        }
    }

    private static void WalkChild(string dataDir, string relative, BackupEntry entry, List<BackupListed> files, List<BackupLeftOut> left)
    {
        if (BackupSet.EntryOf(relative + "/") != entry)
        {
            return; // a nested entry with its own fate judges it
        }

        if (entry.OnlyFinished && IsJobFolder(entry, relative) && !IsFinishedJob(dataDir, relative))
        {
            left.Add(new BackupLeftOut(relative + "/", JobNotOver));

            return;
        }

        Walk(dataDir, relative, entry, files, left);
    }

    private static void AddFile(string dataDir, string relative, BackupEntry entry, List<BackupListed> files, List<BackupLeftOut> left)
    {
        var path = Path.Combine(dataDir, relative.Replace('/', Path.DirectorySeparatorChar));
        var name = relative[(relative.LastIndexOf('/') + 1)..];
        if (!File.Exists(path) || BackupSet.EntryOf(relative) != entry)
        {
            return;
        }

        if (IsLink(path))
        {
            left.Add(new BackupLeftOut(relative, Link));
        }
        else if (entry.OnlyFinished && IsJobFolder(entry, relative))
        {
            left.Add(new BackupLeftOut(relative, JobNotOver)); // a file where a job's folder should be
        }
        else if (entry.OnlyFinished && IsTopOfJob(entry, relative) && entry.Left.Contains(name, StringComparer.Ordinal))
        {
            left.Add(new BackupLeftOut(relative, RunnerOnly));
        }
        else if (ReasonOf(name) is { Length: > 0 } reason)
        {
            left.Add(new BackupLeftOut(relative, reason));
        }
        else
        {
            files.Add(new BackupListed(relative, new FileInfo(path).Length, entry.AppendOnly));
        }
    }

    /// <summary><c>roles/jobs/&lt;job&gt;/&lt;file&gt;</c>: a file at the top of a job folder, where the entry's <c>Leave</c> list applies.</summary>
    private static bool IsTopOfJob(BackupEntry entry, string relative) =>
        relative.Count(c => c == '/') == entry.Path.TrimEnd('/').Count(c => c == '/') + 2;

    /// <summary>The child of the entry's own folder: <c>roles/jobs/&lt;job&gt;</c>, where the "only finished" rule applies.</summary>
    private static bool IsJobFolder(BackupEntry entry, string relative) =>
        relative.Count(c => c == '/') == entry.Path.TrimEnd('/').Count(c => c == '/') + 1;

    private static bool IsJobId(string relative) => JobId().IsMatch(relative[(relative.LastIndexOf('/') + 1)..]);

    [System.Text.RegularExpressions.GeneratedRegex(@"^r\d{14}-[0-9a-f]{8}$")]
    private static partial System.Text.RegularExpressions.Regex JobId();

    private static bool IsFinishedJob(string dataDir, string relativeJob)
    {
        var record = Path.Combine(dataDir, relativeJob.Replace('/', Path.DirectorySeparatorChar), "job.json");
        try
        {
            if (!IsJobId(relativeJob))
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(record));

            return document.RootElement.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.String && OverStates.Contains(state.GetString(), StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private static bool IsLink(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return false;
        }

        try
        {
            FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);

            return info.Attributes.HasFlag(FileAttributes.ReparsePoint); // also set for a symbolic link on Unix, so the target is never read
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
