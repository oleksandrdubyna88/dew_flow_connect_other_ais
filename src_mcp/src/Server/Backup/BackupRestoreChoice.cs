using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>A backup home that is one, and the restore point a restore or a verification works from.</summary>
internal sealed record BackupRestoreChosen(ReadRoot Root, string Home, string SeriesId, BackupRestorePoint Point);

/// <summary>
/// Which home and which restore point (D16). The home is a home only with its marker (<c>coai-backup.json</c>), read by the no-follow road like everything else on the share; the
/// restore point is the one named, or the newest that is sound. A manifest that fails D19 is refused by that name when it was asked for.
/// </summary>
internal static class BackupRestoreChoice
{
    public const string NotAHome = "not-a-home";

    public const string NoRestorePoint = "no-restore-point";

    public static BackupHomeMarker? MarkerOf(string home) => BackupHomeGuard.ReadMarker(home);

    /// <summary>The refusal when <paramref name="home"/> is not a backup home, else null.</summary>
    public static BackupRestoreResult? HomeRefusal(string home) =>
        MarkerOf(home) is null
            ? BackupRestoreResult.Refuse(NotAHome, $"The folder {home} is not a coai backup home: it has no readable coai-backup.json of its own. Name the folder that holds coai-backup.json (the one inside coai-backups). Nothing was changed.")
            : null;

    /// <summary>The restore point to work from, or the refusal. <paramref name="id"/> empty means the newest sound one.</summary>
    public static (BackupRestoreChosen? Chosen, BackupRestoreResult? Refusal) Choose(string home, string id)
    {
        if (HomeRefusal(home) is { } refused)
        {
            return (null, refused);
        }

        var read = id.Length > 0 ? BackupRestorePoints.Read(home, id) : Newest(home);

        return read.Point is { } point
            ? (new BackupRestoreChosen(BackupShare.Trust(home), home, MarkerOf(home)!.Id, point), null)
            : (null, Missing(home, id, read));
    }

    private static BackupRestorePointRead Newest(string home) =>
        BackupRestorePoints.Ids(home).Select(candidate => BackupRestorePoints.Read(home, candidate)).FirstOrDefault(read => read.Point is not null)
        ?? new BackupRestorePointRead(null, "the home holds no complete restore point");

    private static BackupRestoreResult Missing(string home, string id, BackupRestorePointRead read)
    {
        var which = id.Length > 0 ? $"The restore point {id}" : "A restore point";
        var reason = read.Reason.Length > 0 ? read.Reason : NoRestorePoint;

        return BackupRestoreResult.Refuse(reason, $"{which} of {home} cannot be used: {read.Why}. Nothing was changed. List the points of this home with --backup-restore --list.");
    }
}
