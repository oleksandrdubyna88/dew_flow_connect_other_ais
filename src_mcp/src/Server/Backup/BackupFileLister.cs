namespace CoaiMcp.Server;

/// <summary>One file the run will copy: its path relative to the data folder, and whether it is a ledger or a log that is only ever appended to (D9).</summary>
internal sealed record BackupListed(string Path, long Size, bool AppendOnly);

/// <summary>A place the listing could not look into: its path and the sentence for a person.</summary>
internal sealed record BackupListProblem(string Path, string Sentence);

/// <summary>What is in the set right now, and what was left out on purpose with its reason; <c>Problem</c> is set when a folder that is there could not be looked into.</summary>
internal sealed record BackupListing(IReadOnlyList<BackupListed> Files, IReadOnlyList<BackupLeftOut> LeftOut, BackupListProblem? Problem = null);

/// <summary>
/// The manifest builder's list (E1.S4 of <c>research/PLAN_data_folder_backup.md</c>): every file of the data folder that <see cref="BackupSet"/> says is copied, minus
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
internal static class BackupFileLister
{
    public const string LockFile = "lock-file";

    public const string TurnFile = "turn-file";

    public const string LeaseFile = "lease-file";

    public const string TemporaryFile = "temporary-file";

    public const string JobNotOver = "job-not-over";

    public const string RunnerOnly = "runner-only";

    public const string Link = "link";

    private enum Kind
    {
        Missing,
        Fault,
        Link,
        Folder,
        File,
    }

    public static BackupListing List(string dataDir)
    {
        var found = new BackupListingBuilder(dataDir);
        foreach (var entry in BackupSet.Entries.Where(entry => entry.Fate == BackupFate.Copy))
        {
            Top(found, entry);
        }

        return found.Done();
    }

    /// <summary>The reason a file name is never in a backup, or empty. Judged on the NAME alone.</summary>
    public static string ReasonOf(string name) => NameRules.FirstOrDefault(rule => Matches(name, rule)).Reason ?? string.Empty;

    /// <summary>The names that are never in a backup: a suffix, or the whole name, and the reason that says why. Compared without regard to case.</summary>
    private static readonly (string Text, bool Whole, string Reason)[] NameRules =
    [
        (".lock", false, LockFile),
        (".turn", false, TurnFile),
        ("lease", true, LeaseFile),
        ("heartbeat", true, LeaseFile),
        (".tmp", false, TemporaryFile),
        (".writing", false, TemporaryFile),
    ];

    private static bool Matches(string name, (string Text, bool Whole, string Reason) rule) =>
        rule.Whole ? name.Equals(rule.Text, StringComparison.OrdinalIgnoreCase) : name.EndsWith(rule.Text, StringComparison.OrdinalIgnoreCase);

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

    private static void Top(BackupListingBuilder found, BackupEntry entry)
    {
        var relative = entry.Path.TrimEnd('/');
        var kind = Settle(found, relative, entry.Path, Probe(found.PathOf(relative)));
        if (kind == (entry.IsDirectory ? Kind.Folder : Kind.File))
        {
            Place(found, relative, entry, kind);
        }
    }

    private static void Child(BackupListingBuilder found, string relative, BackupEntry entry) =>
        Place(found, relative, entry, Settle(found, relative, relative, Probe(found.PathOf(relative))));

    /// <summary>Tells a fault or a link (which is never followed) and answers <see cref="Kind.Missing"/> for it; any other kind goes on.</summary>
    private static Kind Settle(BackupListingBuilder found, string relative, string leftOutAs, (Kind Kind, string Fault) probed)
    {
        if (probed.Kind == Kind.Fault)
        {
            found.CouldNotLook(relative, probed.Fault);
        }
        else if (probed.Kind == Kind.Link)
        {
            found.LeftOut(leftOutAs, Link);
        }

        return probed.Kind is Kind.Fault or Kind.Link ? Kind.Missing : probed.Kind;
    }

    private static void Place(BackupListingBuilder found, string relative, BackupEntry entry, Kind kind)
    {
        if (kind == Kind.Folder)
        {
            WalkChild(found, relative, entry);
        }
        else if (kind == Kind.File)
        {
            AddFile(found, relative, entry);
        }
    }

    private static void WalkChild(BackupListingBuilder found, string relative, BackupEntry entry)
    {
        if (BackupSet.EntryOf(relative + "/") != entry)
        {
            return; // a nested entry with its own fate judges it
        }

        if (BackupJobRule.NotOver(found.DataDir, entry, relative))
        {
            found.LeftOut(relative + "/", JobNotOver);

            return;
        }

        Walk(found, relative, entry);
    }

    private static void Walk(BackupListingBuilder found, string relativeFolder, BackupEntry entry)
    {
        var (names, fault) = Tried(() => Directory.EnumerateFileSystemEntries(found.PathOf(relativeFolder)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray(), []);
        if (fault is not null)
        {
            found.CouldNotLook(relativeFolder, fault);

            return;
        }

        foreach (var name in names)
        {
            Child(found, relativeFolder + "/" + name, entry);
        }
    }

    private static void AddFile(BackupListingBuilder found, string relative, BackupEntry entry)
    {
        if (BackupSet.EntryOf(relative) != entry)
        {
            return;
        }

        var reason = BackupJobRule.FileReason(entry, relative) is { Length: > 0 } job ? job : ReasonOf(BackupJobRule.NameOf(relative));
        if (reason.Length > 0)
        {
            found.LeftOut(relative, reason);
        }
        else
        {
            Measure(found, relative, entry);
        }
    }

    private static void Measure(BackupListingBuilder found, string relative, BackupEntry entry)
    {
        var (size, fault) = Tried(() => new FileInfo(found.PathOf(relative)).Length, -1L);
        if (fault is not null)
        {
            found.CouldNotLook(relative, fault);
        }
        else if (size >= 0)
        {
            found.Found(relative, size, entry.AppendOnly);
        }
    }

    /// <summary>What kind of thing a path is, by one look that does not follow a link; a path that cannot be looked at is a fault with its words, never "missing".</summary>
    private static (Kind Kind, string Fault) Probe(string path)
    {
        var (attributes, fault) = Tried(() => File.GetAttributes(path), (FileAttributes)(-1));
        if (fault is not null)
        {
            return (Kind.Fault, fault);
        }

        return ((int)attributes < 0 ? Kind.Missing : KindOf(attributes), string.Empty);
    }

    private static Kind KindOf(FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.ReparsePoint) ? Kind.Link : attributes.HasFlag(FileAttributes.Directory) ? Kind.Folder : Kind.File;

    /// <summary>The answer of <paramref name="look"/>; <paramref name="whenMissing"/> with no fault when the thing is not there, and with the fault's words when it is there but cannot be reached.</summary>
    private static (T Value, string? Fault) Tried<T>(Func<T> look, T whenMissing)
    {
        try
        {
            return (look(), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (whenMissing, e is FileNotFoundException or DirectoryNotFoundException ? null : e.Message);
        }
    }
}
