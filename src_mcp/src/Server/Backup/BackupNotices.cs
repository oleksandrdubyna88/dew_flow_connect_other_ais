using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server;

/// <summary>
/// The one notice a failed backup writes (D14 of <c>research/PLAN_data_folder_backup.md</c>): code <c>backup-failed</c>, the subject is the reason word, the title says what
/// failed and the cure says what to do. At most one for each reason for each backup day while the failures go on. Nothing else here writes a notice: a success, "nothing due",
/// a lease held, no folder chosen and one interrupted run are not failures.
/// </summary>
internal static class BackupNotices
{
    /// <summary>The reasons of D14. A reason outside this list is not a failure that gets a notice.</summary>
    public static readonly IReadOnlyList<string> Reasons =
    [
        "folder-missing", "folder-not-writable", "folder-overlaps-data", "home-vanished", "other-installation",
        "write-failed", "stalled", "too-long", "verify-failed", "snapshot-failed", "bad-manifest", BackupWorker.SourceUnreadable,
    ];

    private const string Source = "backup";

    /// <summary>Whether this failure writes a notice: its reason is one of D14's, and the attempt before it was not the same reason on the same backup day.</summary>
    public static bool IsDue(string reason, BackupAttempt? previous, DateTimeOffset now, TimeZoneInfo zone) =>
        Reasons.Contains(reason, StringComparer.Ordinal)
        && !(previous is { Result: BackupAttempt.Failed } last && last.Reason == reason && BackupDue.BackupDayOf(last.EndedUtc, zone) == BackupDue.BackupDayOf(now, zone));

    public static ServerNotice Of(string reason, string sentence, DateTimeOffset now) => new()
    {
        Utc = ServerNotice.Iso(now),
        Class = "failure",
        Source = Source,
        Code = ServerNoticeCodes.BackupFailed,
        Subject = reason,
        Title = TitleOf(reason),
        Detail = ServerNotice.Shortened(sentence, Redaction.DetailLimit),
        Cure = CureOf(reason),
    };

    private static string TitleOf(string reason) => reason switch
    {
        "folder-missing" => "The backup folder could not be found, so no backup was made",
        "folder-not-writable" => "coai cannot write into the backup folder, so no backup was made",
        "folder-overlaps-data" => "The backup folder overlaps your data folder, so no backup was made",
        "home-vanished" => "The backup home is gone or is on another disk, so no backup was made",
        "other-installation" => "The backup home belongs to another installation, so no backup was made",
        "write-failed" => "A backup could not be written and was not marked complete",
        "stalled" => "A backup stopped making progress and was ended",
        "too-long" => "A backup ran for hours and was ended",
        "verify-failed" => "A backed-up file did not read back equal, so the backup was not marked complete",
        "snapshot-failed" => "The database could not be snapshotted, so no backup was made",
        BackupWorker.SourceUnreadable => "A folder of your data could not be read, so no backup was made",
        _ => "A backup's manifest was refused, so nothing was changed",
    };

    private static string CureOf(string reason) => reason switch
    {
        "folder-missing" or "home-vanished" => "Check that the drive or share is connected, then press Back up now. coai never makes the folder itself.",
        "folder-not-writable" => "Check the permissions and the free space of the backup folder.",
        "folder-overlaps-data" => "Choose a backup folder that is somewhere else, on another disk if you can.",
        "other-installation" => "Choose another folder, or continue that series on purpose on the Setup page.",
        "stalled" or "too-long" => "The share may be slow or gone. The earlier restore points are untouched; the next backup tries again.",
        "verify-failed" => "The disk or share may be damaged. The earlier restore points are untouched.",
        BackupWorker.SourceUnreadable => "Check the permissions of the folder named in the notice, and that the disk is healthy, then press Back up now. The earlier restore points are untouched.",
        _ => "The earlier restore points are untouched; the next backup tries again.",
    };
}
