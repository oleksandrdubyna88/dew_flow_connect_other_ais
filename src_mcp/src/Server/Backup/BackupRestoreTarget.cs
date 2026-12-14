using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// Where a restore may write (D16): a folder that is new or empty, beside an existing parent, and not the data folder in use, a folder inside it or one that holds it. A restore never
/// writes into a data folder in place; it makes a new one, and the person points coai at it. Everything here is decided before anything is written.
/// </summary>
internal static class BackupRestoreTarget
{
    public const string NotEmpty = "target-not-empty";

    public const string OverlapsData = "target-overlaps-data";

    public const string Unusable = "target-unusable";

    /// <summary>The refusal, or null when <paramref name="request"/>'s target may be restored into.</summary>
    public static BackupRestoreResult? Refusal(BackupRestoreRequest request)
    {
        var target = Path.GetFullPath(request.To);

        return OverlapRefusal(target, request.LiveDataDir) ?? ParentRefusal(target) ?? EmptyRefusal(Swept(target));
    }

    private static BackupRestoreResult? OverlapRefusal(string target, string liveDataDir)
    {
        return liveDataDir.Length == 0 ? null : Overlap(target, liveDataDir, RealPath.Resolve(target), RealPath.Resolve(liveDataDir));
    }

    private static BackupRestoreResult? Overlap(string target, string liveDataDir, RealPathResult there, RealPathResult live)
    {
        if (!there.Ok || !live.Ok)
        {
            return BackupRestoreResult.Refuse(Unusable, $"The folder {target} or the data folder {liveDataDir} could not be resolved to a real path, so a restore cannot tell whether they overlap. Nothing was changed.");
        }

        return BackupSettings.Overlaps(there.Path, live.Path, BackupSettings.CaseInsensitivePlatform)
            ? BackupRestoreResult.Refuse(OverlapsData, $"The folder {target} is the data folder in use ({liveDataDir}), is inside it, or holds it. A restore never writes into a data folder: restore into a new folder, then point coai at it with \"Change where your data lives…\". Nothing was changed.")
            : null;
    }

    private static BackupRestoreResult? ParentRefusal(string target) =>
        Path.GetDirectoryName(target) is { Length: > 0 } parent && Directory.Exists(parent)
            ? null
            : BackupRestoreResult.Refuse(Unusable, $"The folder {target} has no existing parent folder to restore beside. Name a folder inside one that exists. Nothing was changed.");

    /// <summary>
    /// Before the target is judged: the staging folders that a restore left when it was killed, in the target (when it is there) or beside it, are removed, so an interrupted restore never makes the
    /// next try "not empty". A folder that a live restore holds, or one this program did not make, stays.
    /// </summary>
    private static string Swept(string target)
    {
        BackupRestoreStaging.SweepDead(Directory.Exists(target) ? target : Path.GetDirectoryName(target)!);

        return target;
    }

    private static BackupRestoreResult? EmptyRefusal(string target)
    {
        try
        {
            return IsOccupied(target)
                ? BackupRestoreResult.Refuse(NotEmpty, $"The folder {target} is not empty. A restore needs a new or empty folder, so that it can never overwrite data that is there. Choose another folder; if {target} is a data folder that coai-mcp or the extension holds open, close them first and restore into a new folder instead. Nothing was changed.")
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return BackupRestoreResult.Refuse(Unusable, $"The folder {target} could not be looked into: {e.Message}. Nothing was changed.");
        }
    }

    private static bool IsOccupied(string target) => File.Exists(target) || (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any());
}
