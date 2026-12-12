namespace CoaiMcp.Server;

/// <summary>Every file of a restore point read, checked and (for a restore) placed; then the database checked and the series id written (D16).</summary>
internal static class BackupRestoreFiles
{
    /// <summary>The bytes the restored folder will hold: each file's own size, the database's unpacked size.</summary>
    public static long BytesOf(BackupManifest manifest) => manifest.Files.Sum(entry => entry.PlainSize ?? entry.Size);

    /// <summary>Null when every file was read and passed; else the first failure, naming one file. <paramref name="staging"/> null only verifies.</summary>
    public static BackupRestoreResult? PlaceAll(BackupRestoreChosen chosen, string? staging, BackupRestoreSeams seams, CancellationToken ct)
    {
        foreach (var entry in chosen.Point.Manifest.Files)
        {
            ct.ThrowIfCancellationRequested();
            seams.At?.Invoke($"place:{entry.Path}");
            if (BackupRestoreFile.Place(chosen.Root, entry, staging, ct) is { } failure)
            {
                return failure;
            }
        }

        return null;
    }

    /// <summary>The checks that need the placed files, the pass of D8 over the rounds, and the series id: the failure, or null with the note the pass left.</summary>
    public static (BackupRestoreResult? Failure, string Note) Seal(BackupRestoreChosen chosen, string staging)
    {
        var failure = DatabaseFailure(chosen, staging);
        if (failure is not null)
        {
            return (failure, string.Empty);
        }

        var repair = chosen.Point.Manifest.Files.Any(entry => entry.Path == "coai.db") ? BackupRestoreRounds.Repair(staging) : new BackupRoundsRepair(0, string.Empty);

        return (IdentityFailure(chosen, staging), repair.Note);
    }

    private static BackupRestoreResult? DatabaseFailure(BackupRestoreChosen chosen, string staging) =>
        chosen.Point.Manifest.Files.Any(entry => entry.Path == "coai.db") && !DatabaseSnapshot.IsWhole(Path.Combine(staging, "coai.db"))
            ? BackupRestoreResult.Fail(BackupRestore.DatabaseDamaged, "The restored coai.db is not a whole database (its integrity check failed), although every hash matched. Nothing was restored.")
            : null;

    private static BackupRestoreResult? IdentityFailure(BackupRestoreChosen chosen, string staging)
    {
        try
        {
            var layout = new BackupLayout(staging);
            Directory.CreateDirectory(layout.Root);
            BackupStateStore.WriteIdentity(layout, new BackupIdentity(BackupIdentity.CurrentFormat, chosen.SeriesId, chosen.Home, BackupVolumes.Read(chosen.Home), DateTimeOffset.UtcNow));

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return BackupRestoreResult.Fail(BackupRestoreFile.WriteFailed, $"The series id could not be written into the restored folder: {e.Message}. Nothing was restored.");
        }
    }
}
