namespace CoaiMcp.Server;

/// <summary>One file of the data folder as this run sees it: its place in the set, its hash now, and how the run would read it.</summary>
/// <param name="Sha256">The hash of the bytes now; for the database, of the plain snapshot. Empty when the file could not be read to be hashed.</param>
/// <param name="Database">Set for the database only: the packed snapshot the copy reads.</param>
internal sealed record BackupLocalFile(string Path, string Sha256, long Size, bool AppendOnly, string SourceFile, BackupPackedDatabase? Database);

/// <summary>What one run copies and what it carries from the last restore point (D11). A copied file may name the earlier entry it falls back to.</summary>
/// <param name="Fallbacks">For a file that is copied now and was in the last restore point: that earlier entry, whose bytes are still in the home. A file that never settles keeps it.</param>
internal sealed record BackupDiff(IReadOnlyList<BackupLocalFile> ToCopy, IReadOnlyList<BackupManifestEntry> Carried, IReadOnlyDictionary<string, BackupManifestEntry> Fallbacks);

/// <summary>
/// The manifest difference of D11 as a pure function: a file whose path and hash are in the last complete manifest, and whose bytes are still in the home, is not
/// copied; its entry keeps the old <c>in</c>. Everything else is copied. A file that is gone from the data folder is simply not in the new manifest.
/// </summary>
internal static class BackupDiffer
{
    /// <param name="previous">The last restore point's manifest, or none.</param>
    /// <param name="local">Every file of the run, hashed.</param>
    /// <param name="inHome">Whether the bytes an old entry names are still in the home. Asked only for an entry that would be carried or fallen back to.</param>
    public static BackupDiff Of(BackupManifest? previous, IReadOnlyList<BackupLocalFile> local, Func<BackupManifestEntry, bool> inHome)
    {
        var old = (previous?.Files ?? []).ToDictionary(entry => entry.Path, StringComparer.Ordinal);
        List<BackupLocalFile> toCopy = [];
        List<BackupManifestEntry> carried = [];
        Dictionary<string, BackupManifestEntry> fallbacks = new(StringComparer.Ordinal);
        foreach (var file in local)
        {
            if (!old.TryGetValue(file.Path, out var entry) || !inHome(entry))
            {
                toCopy.Add(file);
            }
            else if (Same(entry, file))
            {
                carried.Add(entry);
            }
            else
            {
                toCopy.Add(file);
                fallbacks[file.Path] = entry;
            }
        }

        return new BackupDiff(toCopy, carried, fallbacks);
    }

    /// <summary>
    /// Whether the old entry already holds these bytes. A file read while it grew (<see cref="BackupManifestEntry.ChangedWhileRead"/>) is a prefix of what it is now,
    /// whatever its hash says, so it is copied again; a file that could not be hashed is copied.
    /// </summary>
    public static bool Same(BackupManifestEntry entry, BackupLocalFile file) =>
        file.Sha256.Length > 0
        && !entry.ChangedWhileRead
        && (file.Database is { } database
            ? entry.Encoding == database.Encoding && (database.Encoding is null ? entry.Sha256 : entry.PlainSha256) == database.PlainSha256
            : entry.Encoding is null && entry.Size == file.Size && entry.Sha256 == file.Sha256);
}
