using System.Text.Json;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What the guard decided: a series this run may write into, or the one refusal.</summary>
internal abstract record BackupGuarded
{
    private BackupGuarded()
    {
    }

    /// <summary>The home is there, is this installation's, and is on the volume it was made on.</summary>
    public sealed record Ready(BackupIdentity Identity, string Home) : BackupGuarded;

    public sealed record Refused(BackupRefusal Refusal) : BackupGuarded;
}

/// <summary>
/// The rules of D3 for a run that makes no series: a scheduled run, and every run without <c>--start-new-series</c> or <c>--adopt-series</c>. It never makes a
/// home; it needs this installation's marker, on the recorded volume. A missing folder, an empty mount point, a drive that is not mounted: nothing is written.
/// </summary>
/// <remarks>Every look at the folder is bounded (<see cref="BackupFolderSeams.Bounded"/>); one that does not answer is <c>folder-missing</c>.</remarks>
internal static class BackupHomeGuard
{
    public const string FolderMissing = "folder-missing";

    public const string FolderNotWritable = "folder-not-writable";

    public const string FolderOverlapsData = "folder-overlaps-data";

    public const string HomeVanished = "home-vanished";

    public const string OtherInstallation = "other-installation";

    public const string NoSeries = "no-series";

    public const string NoFolder = "no-folder";

    public static async Task<BackupGuarded> CheckAsync(BackupSettings settings, BackupLayout layout, BackupFolderSeams seams, CancellationToken ct)
    {
        if (!settings.HasFolder)
        {
            return Refuse(NoFolder, "No backup folder is chosen, so nothing is backed up. Choose one on the Setup page.");
        }

        if (await FolderRefusal(settings, seams, ct) is { } refused)
        {
            return new BackupGuarded.Refused(refused);
        }

        var identity = BackupStateStore.ReadIdentity(layout);

        return InThisHome(identity, settings)
            ? await HomedAsync(settings, identity!, seams, ct)
            : Refuse(NoSeries, $"No backup series was started in {settings.Folder}. Start one there (\"Start a new series here\"), or continue the series that is already in it.");
    }

    private static bool InThisHome(BackupIdentity? identity, BackupSettings settings) => identity is not null && SamePath(identity.Home, settings.Home);

    private static async Task<BackupGuarded> HomedAsync(BackupSettings settings, BackupIdentity identity, BackupFolderSeams seams, CancellationToken ct)
    {
        var refusal = await HomeRefusal(settings, identity, seams, ct) ?? await Writable(settings.Home, seams, ct);

        return refusal is null ? new BackupGuarded.Ready(identity, settings.Home) : new BackupGuarded.Refused(refusal);
    }

    /// <summary>The refusal that holds for the FOLDER alone, for a run and for a series press alike: it is not there, or it overlaps the data folder on real paths.</summary>
    public static async Task<BackupRefusal?> FolderRefusal(BackupSettings settings, BackupFolderSeams seams, CancellationToken ct)
    {
        var (answered, exists) = await seams.Bounded(() => Directory.Exists(settings.Folder), ct);
        if (!answered || !exists)
        {
            return new BackupRefusal(
                FolderMissing,
                $"The backup folder {settings.Folder} could not be found, or did not answer in {seams.Bound.TotalSeconds:0} seconds. Nothing was written. Check that the drive or share is there; coai never makes this folder itself.");
        }

        return Overlap(settings);
    }

    private static BackupRefusal? Overlap(BackupSettings settings)
    {
        var folder = RealPath.Resolve(settings.Folder);
        var data = RealPath.Resolve(settings.DataDir);

        return folder.Ok && data.Ok && BackupSettings.Overlaps(folder.Path, data.Path, BackupSettings.CaseInsensitivePlatform)
            ? new BackupRefusal(FolderOverlapsData, $"The backup folder {settings.Folder} is the data folder, is inside it, or holds it, once links are followed. Name a folder somewhere else, on another disk if you can.")
            : null;
    }

    private static async Task<BackupRefusal?> HomeRefusal(BackupSettings settings, BackupIdentity identity, BackupFolderSeams seams, CancellationToken ct)
    {
        var (answered, marker) = await seams.Bounded(() => ReadMarker(settings.Home), ct);
        if (MarkerRefusal(settings, identity, answered, marker) is { } refused)
        {
            return refused;
        }

        var (_, volume) = await seams.Bounded(() => seams.VolumeOf(settings.Folder), ct);

        return volume != identity.Volume
            ? new BackupRefusal(HomeVanished, $"The backup folder {settings.Folder} is on another volume than the series was made on ({identity.Volume.Mount}, {identity.Volume.FileSystem}), so a drive was swapped or is not mounted. Nothing was written.")
            : null;
    }

    private static BackupRefusal? MarkerRefusal(BackupSettings settings, BackupIdentity identity, bool answered, BackupHomeMarker? marker) =>
        !answered || marker is null
            ? new BackupRefusal(HomeVanished, $"The backup home {settings.Home} has no marker, so the folder is not mounted, was emptied, or was never this series' home. Nothing was written. Start a new series or continue one on the Setup page.")
            : !string.Equals(marker.Id, identity.Id, StringComparison.Ordinal)
                ? new BackupRefusal(OtherInstallation, $"The backup home {settings.Home} belongs to another installation (its id is not this one's). Nothing was written. Choose another folder, or continue that series on purpose.")
                : null;

    private static async Task<BackupRefusal?> Writable(string home, BackupFolderSeams seams, CancellationToken ct)
    {
        var (answered, wrote) = await seams.Bounded(() => TryWrite(home), ct);

        return answered && wrote
            ? null
            : new BackupRefusal(FolderNotWritable, $"coai cannot write into the backup home {home}. Nothing was written. Check the permissions or the free space of the folder.");
    }

    /// <summary>The marker of a home, or null when it is missing or unreadable.</summary>
    internal static BackupHomeMarker? ReadMarker(string home)
    {
        try
        {
            // The marker is on the share, which is not trusted: it is read by the no-follow road, so a link in its place is no marker.
            return BackupShare.ReadText(BackupShare.Trust(home), BackupHomeMarker.FileName) is ShareText.Text text
                ? JsonSerializer.Deserialize(text.Value, ServerJsonContext.Default.BackupHomeMarker)
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static bool TryWrite(string home)
    {
        var probe = Path.Combine(home, $".coai-write-test-{Guid.NewGuid():N}");
        try
        {
            using (var created = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created.WriteByte((byte)'x');
            }

            File.Delete(probe);

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static BackupGuarded Refuse(string reason, string sentence) => new BackupGuarded.Refused(new BackupRefusal(reason, sentence));

    internal static bool SamePath(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
