namespace CoaiMcp.Server;

/// <summary>
/// One file of a restore point (D10). <see cref="In"/> is the id of the dated folder that holds its bytes: this backup's own for a file that was copied now, an
/// older one's for a file that did not change (D11).
/// </summary>
/// <param name="Path">Relative to the data folder, <c>/</c> between parts, as the inventory spells it.</param>
/// <param name="Size">The bytes as STORED (the compressed size for a database stored as <c>gzip</c>).</param>
/// <param name="Sha256">Of the stored bytes, lower-case hex.</param>
/// <param name="In">The dated folder that holds the bytes.</param>
/// <param name="Encoding"><c>gzip</c> for the database when the snapshot compressed 2 to 1 or better (D8, the owner's rule); absent for a file stored as it is. Stored under <c>Path + ".gz"</c>.</param>
/// <param name="PlainSha256">Of the bytes before the encoding; set only with an <see cref="Encoding"/>.</param>
/// <param name="PlainSize">The size before the encoding; set only with an <see cref="Encoding"/>.</param>
/// <param name="ChangedWhileRead">An append-only file that grew through every read: stored as read, never presented as settled (D9).</param>
internal sealed record BackupManifestEntry(
    string Path,
    long Size,
    string Sha256,
    string In,
    string? Encoding = null,
    string? PlainSha256 = null,
    long? PlainSize = null,
    bool ChangedWhileRead = false)
{
    public const string Gzip = "gzip";

    /// <summary>Where the bytes are, relative to <c>&lt;home&gt;/&lt;in&gt;/data</c>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string StoredPath => Encoding == Gzip ? Path + ".gz" : Path;
}

/// <summary>A file the run left out of the set on purpose, and the one word that says why (a lock file, a job that is not over, a temporary file).</summary>
internal sealed record BackupLeftOut(string Path, string Reason);

/// <summary>A file that never settled and had no earlier copy: listed, never stored (D9).</summary>
internal sealed record BackupSkipped(string Path, string Reason);

/// <summary>Every file of a restore point (D10). Untrusted input to everything that reads it (D19).</summary>
internal sealed record BackupManifest(
    int Format,
    string Id,
    DateTimeOffset StartedUtc,
    IReadOnlyList<BackupManifestEntry> Files,
    IReadOnlyList<BackupSkipped> Skipped,
    IReadOnlyList<BackupLeftOut> LeftOut)
{
    public const int CurrentFormat = 1;
}

/// <summary>Written last, into the <c>.partial</c> folder, before the rename (D10): a dated folder is a restore point only with this, and only when <see cref="ManifestSha256"/> is the hash of the folder's <c>manifest.json</c>.</summary>
internal sealed record BackupComplete(
    int Format,
    string Id,
    string ManifestSha256,
    int Files,
    long Bytes,
    int CopiedFiles,
    long CopiedBytes,
    DateTimeOffset StartedUtc,
    DateTimeOffset EndedUtc)
{
    public const int CurrentFormat = 1;
}

/// <summary>The marker at the root of a home (<c>coai-backup.json</c>, D3): a format number and the id of the installation that owns the series.</summary>
internal sealed record BackupHomeMarker(int Format, string Id, DateTimeOffset CreatedUtc)
{
    public const int CurrentFormat = 1;

    public const string FileName = "coai-backup.json";
}

/// <summary>What the volume a folder is on is called: a mount point, a file system and a device on Linux; a drive root, a format and a drive type on Windows. Compared as a whole, never in part.</summary>
internal sealed record BackupVolume(string Kind, string Mount, string FileSystem, string Device)
{
    public static BackupVolume Unknown { get; } = new("unknown", string.Empty, string.Empty, string.Empty);
}

/// <summary><c>&lt;data&gt;/backup/identity.json</c> (D3): the series id, the home and the volume the home was on when the person made or adopted it.</summary>
internal sealed record BackupIdentity(int Format, string Id, string Home, BackupVolume Volume, DateTimeOffset CreatedUtc)
{
    public const int CurrentFormat = 1;
}

/// <summary>The last backup that completed.</summary>
internal sealed record BackupSuccess(
    string Id,
    DateTimeOffset StartedUtc,
    DateTimeOffset EndedUtc,
    int Files,
    long Bytes,
    int CopiedFiles,
    long CopiedBytes,
    string DatabaseEncoding);

/// <summary>
/// The last attempt, whatever came of it. <see cref="Result"/> is <c>done</c>, <c>failed</c> or <c>interrupted</c> (a run whose process was gone with the
/// lease free). <see cref="FailuresInARow"/> counts failed and interrupted attempts since the last success.
/// </summary>
internal sealed record BackupAttempt(
    string RunId,
    string Result,
    string Reason,
    string Sentence,
    DateTimeOffset StartedUtc,
    DateTimeOffset EndedUtc,
    int FailuresInARow)
{
    public const string Done = "done";

    public const string Failed = "failed";

    public const string Interrupted = "interrupted";
}

/// <summary>A run that is going, as its supervisor last wrote it. Nobody trusts it alone: a free lease with this record is <c>interrupted</c> (D5).</summary>
internal sealed record BackupRunning(
    string RunId,
    int SupervisorPid,
    DateTimeOffset SupervisorStartedUtc,
    int WorkerPid,
    DateTimeOffset WorkerStartedUtc,
    string Phase,
    int Files,
    long Bytes,
    DateTimeOffset StartedUtc,
    DateTimeOffset BeatUtc);

/// <summary><c>&lt;data&gt;/backup/state.json</c> (D13). Written only by the supervisor, through <c>AtomicFile</c>.</summary>
internal sealed record BackupState(int Format, BackupSuccess? LastSuccess, BackupAttempt? LastAttempt, BackupRunning? Running)
{
    public const int CurrentFormat = 1;

    public static BackupState Empty { get; } = new(CurrentFormat, null, null, null);

    /// <summary>What <see cref="BackupDue"/> needs: when the last success started, and when the newest attempt failed (only while it is newer than the success).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public BackupHistory History => new(LastSuccess?.StartedUtc, FailedAfter(LastSuccess?.StartedUtc, LastAttempt));

    private static DateTimeOffset? FailedAfter(DateTimeOffset? successStarted, BackupAttempt? attempt) =>
        attempt is { Result: not BackupAttempt.Done } failed && (successStarted is not { } started || failed.EndedUtc > started) ? failed.EndedUtc : null;
}

/// <summary>What a worker says to its supervisor, in a local file of its own (<c>progress/&lt;run&gt;.json</c>): who it is, what it is doing, how many bytes it has finished writing, and how it ended.</summary>
/// <param name="BytesDone">Bytes whose write or hash is finished. The only number the stall limit reads: a worker that is blocked cannot raise it.</param>
internal sealed record BackupProgress(
    string RunId,
    int WorkerPid,
    DateTimeOffset WorkerStartedUtc,
    string Phase,
    int Files,
    long BytesDone,
    DateTimeOffset BeatUtc,
    BackupWorkerResult? Result);

/// <summary>How a worker ended: it made a restore point, or it failed for one reason of D14 and says what to do.</summary>
internal sealed record BackupWorkerResult(bool Ok, string Reason, string Sentence, BackupSuccess? Success);
