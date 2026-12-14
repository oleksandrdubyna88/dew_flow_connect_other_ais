namespace CoaiMcp.Server;

/// <summary>
/// The restore of D16 of <c>research/PLAN_data_folder_backup.md</c>: a restore point of a backup home comes back as a NEW data folder, every file checked, from a manifest that is not
/// trusted. It never writes into a data folder in place; it writes a staging folder (beside a target that is new, inside one that exists and is empty) and puts it in place only when every file passed.
/// </summary>
/// <remarks>
/// <para><b>Order.</b> The target is judged first (<see cref="BackupRestoreTarget"/>); the home must be one; the restore point is chosen and read; the series is PINNED
/// (<see cref="BackupPin"/>), and the restore point is read again — gone or changed now it is <c>restore-point-expired</c>; each file is opened by the no-follow road, hashed as it is
/// read, and placed in the staging folder (the database unpacked and checked with <c>integrity_check</c>); the series id is written; the staging folder is renamed into place; the pin
/// goes. A failure at any step removes the staging folder and the pin and leaves the target as it was.</para>
/// <para><b>What is never written</b>: <c>keys/</c> and <c>servers/</c> — the manifest validator refuses a path under either, and the placement judges every destination below the
/// staging folder by real path. A verification (<see cref="BackupRestoreRequest.VerifyOnly"/>) does everything but write, and cannot run <c>integrity_check</c> (no file is made).</para>
/// </remarks>
internal static class BackupRestore
{
    public const string RestorePointExpired = "restore-point-expired";

    public const string DatabaseDamaged = "database-damaged";

    public static Task<BackupRestoreResult> RunAsync(BackupRestoreRequest request, TimeProvider clock, BackupRestoreSeams? seams, CancellationToken ct) =>
        Task.Run(() => Guarded(request, seams ?? new BackupRestoreSeams(), ct), ct);

    private static BackupRestoreResult Guarded(BackupRestoreRequest request, BackupRestoreSeams seams, CancellationToken ct)
    {
        try
        {
            return (request.VerifyOnly ? null : BackupRestoreTarget.Refusal(request)) ?? Chosen(request, seams, ct);
        }
        catch (OperationCanceledException)
        {
            return BackupRestoreResult.Fail("cancelled", "The restore was stopped. Nothing was restored and the staging folder was removed.");
        }
    }

    private static BackupRestoreResult Chosen(BackupRestoreRequest request, BackupRestoreSeams seams, CancellationToken ct)
    {
        var (chosen, refusal) = BackupRestoreChoice.Choose(request.Home, request.Id);

        return chosen is null ? refusal! : Pinned(request, chosen, seams, ct);
    }

    private static BackupRestoreResult Pinned(BackupRestoreRequest request, BackupRestoreChosen chosen, BackupRestoreSeams seams, CancellationToken ct)
    {
        using var pin = BackupPin.Take(request.Home, null, seams.PinRefresh);
        seams.At?.Invoke("pinned");
        var again = BackupRestorePoints.Read(request.Home, chosen.Point.Id).Point;
        if (again is null || again.Complete.ManifestSha256 != chosen.Point.Complete.ManifestSha256)
        {
            return BackupRestoreResult.Fail(RestorePointExpired, $"The restore point {chosen.Point.Id} was removed or changed while the restore was starting (a backup pruned it). Nothing was changed. Choose a newer point.");
        }

        return Finished(request, chosen, pin, seams, ct);
    }

    private static BackupRestoreResult Finished(BackupRestoreRequest request, BackupRestoreChosen chosen, BackupPin pin, BackupRestoreSeams seams, CancellationToken ct)
    {
        var result = request.VerifyOnly ? Verified(chosen, seams, ct) : Restored(request, chosen, seams, ct);

        return result.Ok ? result with { Pinned = pin.Held, Sentence = result.Sentence + PinNote(pin) } : result;
    }

    private static string PinNote(BackupPin pin) =>
        pin.Held ? string.Empty : $" The series was not pinned ({pin.Why}), so a backup that ran at the same time could have pruned a file; every file was still checked.";

    private static BackupRestoreResult Verified(BackupRestoreChosen chosen, BackupRestoreSeams seams, CancellationToken ct) =>
        BackupRestoreFiles.PlaceAll(chosen, null, seams, ct) ?? Done(BackupRestoreResult.Verified, chosen, string.Empty, $"Every file of restore point {chosen.Point.Id} was read and its hash checked. Nothing was written.");

    private static BackupRestoreResult Restored(BackupRestoreRequest request, BackupRestoreChosen chosen, BackupRestoreSeams seams, CancellationToken ct)
    {
        var target = Path.GetFullPath(request.To);
        var (made, why) = BackupRestoreStaging.TryMake(target);
        if (made is null)
        {
            return BackupRestoreResult.Fail(BackupRestoreFile.WriteFailed, why);
        }

        using var staging = made;
        if (BackupRestoreFiles.PlaceAll(chosen, staging.Path, seams, ct) is { } failure)
        {
            return failure;
        }

        var (sealFailure, note) = BackupRestoreFiles.Seal(chosen, staging.Path);

        return sealFailure ?? Published(staging, target, chosen, note, seams);
    }

    private static BackupRestoreResult Published(BackupRestoreStaging staging, string target, BackupRestoreChosen chosen, string note, BackupRestoreSeams seams) =>
        staging.Publish(target, seams.At) is { } why
            ? BackupRestoreResult.Fail(BackupRestoreFile.WriteFailed, why)
            : Done(BackupRestoreResult.Restored, chosen, target, $"Restored restore point {chosen.Point.Id} into {target}: every file was checked.{note} Point coai at this folder (\"Change where your data lives…\"), then press \"Continue this series here\".");

    private static BackupRestoreResult Done(string result, BackupRestoreChosen chosen, string target, string sentence) =>
        new(result, string.Empty, sentence, chosen.Point.Id, chosen.Point.Manifest.Files.Count, BackupRestoreFiles.BytesOf(chosen.Point.Manifest), chosen.SeriesId, false, target);

    /// <summary>The restore points of a home, newest first, and the dated folders that hold a complete.json that is no restore point. Folders that expired (no complete.json) are not listed.</summary>
    public static BackupRestoreListing List(string home)
    {
        var reads = BackupRestorePoints.Ids(home).Select(id => (Id: id, Read: BackupRestorePoints.Read(home, id))).ToList();

        return new BackupRestoreListing(
            [.. reads.Where(item => item.Read.Point is not null).Select(item => Listed(item.Read.Point!))],
            [.. reads.Where(item => item.Read.Point is null && item.Read.Why != BackupRestorePoints.NoComplete).Select(item => new BackupListedSkip(item.Id, item.Read.Why))]);
    }

    private static BackupListedPoint Listed(BackupRestorePoint point) => new(point.Id, point.Manifest.StartedUtc, point.Manifest.Files.Count, point.Complete.Bytes);
}
