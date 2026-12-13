namespace CoaiMcp.Server;

/// <summary>What a person asks of <c>--backup-restore</c> (D16 of <c>research/PLAN_data_folder_backup.md</c>).</summary>
/// <param name="Home">The backup home to restore from. Untrusted: it is on a share other software can write.</param>
/// <param name="Id">The dated folder to restore; empty for the newest restore point.</param>
/// <param name="To">The folder to restore into: new or empty. Empty for a verification, which writes nothing.</param>
/// <param name="LiveDataDir">The data folder this machine uses now, only to refuse a target that overlaps it; empty when none is known.</param>
/// <param name="VerifyOnly">Check every hash and place nothing.</param>
internal sealed record BackupRestoreRequest(string Home, string Id, string To, string LiveDataDir, bool VerifyOnly);

/// <summary>What a restore or a verification came to.</summary>
/// <param name="Result"><c>restored</c>, <c>verified</c>, <c>refused</c> (nothing was tried) or <c>failed</c> (something was tried and is undone).</param>
internal sealed record BackupRestoreResult(
    string Result,
    string Reason,
    string Sentence,
    string Id,
    int Files,
    long Bytes,
    string SeriesId,
    bool Pinned,
    string Target)
{
    public const string Restored = "restored";

    public const string Verified = "verified";

    public const string Repaired = "repaired";

    public const string Refused = "refused";

    public const string Failed = "failed";

    public bool Ok => Result is Restored or Verified;

    public static BackupRestoreResult Refuse(string reason, string sentence) => new(Refused, reason, sentence, string.Empty, 0, 0, string.Empty, false, string.Empty);

    public static BackupRestoreResult Fail(string reason, string sentence) => new(Failed, reason, sentence, string.Empty, 0, 0, string.Empty, false, string.Empty);
}

/// <summary>Where a test may look into or stop a restore: called with the name of the step that is about to happen, and how often a live pin is refreshed.</summary>
/// <param name="Detach">How a detached restore is started (the shared launcher, unless a test gives another).</param>
/// <param name="DetachWait">How long a detached start waits for the child's status file to show the run.</param>
/// <param name="Heartbeat">How often a live run writes its status file again.</param>
internal sealed record BackupRestoreSeams(
    Action<string>? At = null, TimeSpan? PinRefresh = null, Func<CoaiMcp.Runners.Detach.DetachSpec, CancellationToken, Task<CoaiMcp.Runners.Detach.DetachResult>>? Detach = null, TimeSpan? DetachWait = null, TimeSpan? Heartbeat = null);

/// <summary>One restore point of a home, as <c>--backup-restore --list</c> shows it.</summary>
internal sealed record BackupListedPoint(string Id, DateTimeOffset StartedUtc, int Files, long Bytes);

/// <summary>A dated folder of a home that is not a restore point, and why.</summary>
internal sealed record BackupListedSkip(string Id, string Why);

/// <summary>The restore points of a home, newest first, and the dated folders that are none.</summary>
internal sealed record BackupRestoreListing(IReadOnlyList<BackupListedPoint> Points, IReadOnlyList<BackupListedSkip> Skipped);
