using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>The answer of a series press (D3): a series, the one question that needs the person's word, or the refusal.</summary>
internal abstract record BackupSeriesAnswer
{
    private BackupSeriesAnswer()
    {
    }

    /// <summary>The home was made (or adopted) and recorded; no data was copied.</summary>
    public sealed record Started(string Id, string Home) : BackupSeriesAnswer;

    /// <summary>The folder is on the data folder's own volume: nothing was made. <c>--allow-same-volume</c> is the person's yes.</summary>
    public sealed record SameVolume(string Sentence) : BackupSeriesAnswer;

    public sealed record Refused(BackupRefusal Refusal) : BackupSeriesAnswer;
}

/// <summary>
/// The two transitions of D3, both made only by a person's press and both copying no data: <c>--start-new-series</c> makes the home and its marker and writes
/// <c>&lt;data&gt;/backup/identity.json</c>; <c>--adopt-series</c> checks the newest restore point of an existing home and records its id and volume. The
/// folder the person named is never made, only the home inside it.
/// </summary>
internal static class BackupSeries
{
    public const string SameVolumeWord = "sameVolume";

    public const string NoRestorePoint = "no-restore-point";

    public static async Task<BackupSeriesAnswer> StartNewAsync(
        BackupSettings settings, BackupLayout layout, bool allowSameVolume, BackupFolderSeams seams, TimeProvider clock, CancellationToken ct)
    {
        if (await Common(settings, seams, ct) is { } refused)
        {
            return new BackupSeriesAnswer.Refused(refused);
        }

        var volume = seams.VolumeOf(settings.Folder);

        return OnTheDataDisk(settings, allowSameVolume, volume, seams)
            ? new BackupSeriesAnswer.SameVolume(
                "This folder is on the same disk as your data, so it would not survive that disk failing. Nothing was made. Use it anyway only if you mean to.")
            : await MakeAsync(settings, layout, volume, seams, clock, ct);
    }

    private static bool OnTheDataDisk(BackupSettings settings, bool allowSameVolume, BackupVolume volume, BackupFolderSeams seams) =>
        !allowSameVolume && volume != BackupVolume.Unknown && volume == seams.VolumeOf(settings.DataDir);

    private static async Task<BackupSeriesAnswer> MakeAsync(
        BackupSettings settings, BackupLayout layout, BackupVolume volume, BackupFolderSeams seams, TimeProvider clock, CancellationToken ct)
    {
        var (answered, made) = await seams.Bounded(() => MakeHome(settings.Home, clock), ct);
        if (!answered || made is null)
        {
            return Refuse(BackupHomeGuard.FolderNotWritable, $"coai cannot make the backup home {settings.Home}, or it did not answer. Nothing was changed on your data.");
        }

        return made.Id.Length == 0
            ? Refuse(BackupHomeGuard.OtherInstallation, $"The backup home {settings.Home} already holds a series (its marker is there). Nothing was changed. Continue that series (\"Continue this series here\") instead of starting another, or choose another folder.")
            : Begun(settings, layout, made.Id, volume, clock);
    }

    private static BackupSeriesAnswer Begun(BackupSettings settings, BackupLayout layout, string id, BackupVolume volume, TimeProvider clock)
    {
        BackupStateStore.WriteIdentity(layout, new BackupIdentity(BackupIdentity.CurrentFormat, id, settings.Home, volume, clock.GetUtcNow()));

        return new BackupSeriesAnswer.Started(id, settings.Home);
    }

    public static async Task<BackupSeriesAnswer> AdoptAsync(BackupSettings settings, BackupLayout layout, BackupFolderSeams seams, TimeProvider clock, CancellationToken ct)
    {
        if (await Common(settings, seams, ct) is { } refused)
        {
            return new BackupSeriesAnswer.Refused(refused);
        }

        var (answered, found) = await seams.Bounded(() => Inspect(settings.Home), ct);

        return !answered || found is null
            ? Refuse(BackupHomeGuard.HomeVanished, $"The backup home {settings.Home} has no marker, so there is no series to continue in it.")
            : Adopted(settings, layout, found, seams, clock);
    }

    private static BackupSeriesAnswer Adopted(BackupSettings settings, BackupLayout layout, Inspected found, BackupFolderSeams seams, TimeProvider clock) =>
        found.Why.Length > 0
            ? Refuse(found.Id.Length == 0 ? NoRestorePoint : BackupManifestValidator.BadManifest, found.Why)
            : Begun(settings, layout, found.Id, seams.VolumeOf(settings.Folder), clock);

    private static async Task<BackupRefusal?> Common(BackupSettings settings, BackupFolderSeams seams, CancellationToken ct) =>
        settings.HasFolder
            ? await BackupHomeGuard.FolderRefusal(settings, seams, ct)
            : new BackupRefusal(BackupHomeGuard.NoFolder, "No backup folder is chosen. Choose one first.");

    /// <summary>Makes the home and its marker; an empty id means a marker is already there. Null when the disk refused.</summary>
    private static MadeHome? MakeHome(string home, TimeProvider clock)
    {
        try
        {
            if (BackupHomeGuard.ReadMarker(home) is not null)
            {
                return new MadeHome(string.Empty);
            }

            Directory.CreateDirectory(home);
            var marker = new BackupHomeMarker(BackupHomeMarker.CurrentFormat, Guid.NewGuid().ToString("N"), clock.GetUtcNow());
            AtomicFile.Write(Path.Combine(home, BackupHomeMarker.FileName), System.Text.Json.JsonSerializer.Serialize(marker, ServerJsonContext.Default.BackupHomeMarker), AtomicFile.SharingRetry);

            return new MadeHome(marker.Id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed record MadeHome(string Id);

    /// <summary>The marker's id and a sentence that is empty when the home's newest restore point is sound; null when there is no marker.</summary>
    private static Inspected? Inspect(string home)
    {
        if (BackupHomeGuard.ReadMarker(home) is not { } marker)
        {
            return null;
        }

        if (BackupRestorePoints.Ids(home).Count == 0)
        {
            return new Inspected(string.Empty, "The backup home holds no restore point yet, so there is nothing to continue. Start a new series in a home that is empty.");
        }

        return BackupRestorePoints.Newest(home) is null
            ? new Inspected(marker.Id, "No dated folder of the home is a sound restore point (each needs a complete.json whose manifest hash matches, and a manifest that passes the checks). Nothing was recorded.")
            : new Inspected(marker.Id, string.Empty);
    }

    private sealed record Inspected(string Id, string Why);

    private static BackupSeriesAnswer Refuse(string reason, string sentence) => new BackupSeriesAnswer.Refused(new BackupRefusal(reason, sentence));
}
