namespace CoaiMcp.Server;

/// <summary>One file of the data folder as this run sees it: its place in the set, its hash now, and how the run would read it.</summary>
/// <param name="Sha256">The hash of the bytes now; for the database, of the plain snapshot. Empty when the file could not be read to be hashed.</param>
/// <param name="Database">Set for the database only: the packed snapshot the copy reads.</param>
internal sealed record BackupLocalFile(string Path, string Sha256, long Size, bool AppendOnly, string SourceFile, BackupPackedDatabase? Database);

/// <summary>What one run copies and what it carries from the last restore point (D11). A copied file may name the earlier entry it falls back to.</summary>
/// <param name="Fallbacks">For a file that is copied now and was in the last restore point: that earlier entry. A file that never settles keeps it — if its bytes are still in the home, which is checked when it is used.</param>
internal sealed record BackupDiff(IReadOnlyList<BackupLocalFile> ToCopy, IReadOnlyList<BackupManifestEntry> Carried, IReadOnlyDictionary<string, BackupManifestEntry> Fallbacks);

/// <summary>
/// The manifest difference of D11 as a pure function: a file whose path and hash are in the last complete manifest, and whose bytes are still in the home, is not
/// copied; its entry keeps the old <c>in</c>. Everything else is copied. A file that is gone from the data folder is simply not in the new manifest.
/// </summary>
internal static class BackupDiffer
{
    /// <param name="previous">The last restore point's manifest, or none.</param>
    /// <param name="local">Every file of the run, hashed.</param>
    /// <param name="presentIn">Which of the old entries (by path) still have their bytes in the home. Asked ONCE, and only about the entries a file of this run could be carried from.</param>
    public static BackupDiff Of(BackupManifest? previous, IReadOnlyList<BackupLocalFile> local, Func<IReadOnlyList<BackupManifestEntry>, IReadOnlySet<string>> presentIn)
    {
        var old = OldEntries(previous);
        var candidates = Candidates(old, local);

        return Split(old, local, candidates.Count == 0 ? new HashSet<string>() : presentIn(candidates));
    }

    private static Dictionary<string, BackupManifestEntry> OldEntries(BackupManifest? previous) =>
        (previous?.Files ?? []).ToDictionary(entry => entry.Path, StringComparer.Ordinal);

    /// <summary>The old entries a file of this run could be carried from: the path is there and the bytes are the same.</summary>
    private static List<BackupManifestEntry> Candidates(Dictionary<string, BackupManifestEntry> old, IReadOnlyList<BackupLocalFile> local) =>
        [.. local.Where(file => old.TryGetValue(file.Path, out var entry) && Same(entry, file)).Select(file => old[file.Path])];

    private enum Fate
    {
        Copy,
        CopyWithFallback,
        Carry,
    }

    private static Fate FateOf(BackupManifestEntry? entry, BackupLocalFile file, IReadOnlySet<string> present) =>
        entry is null ? Fate.Copy
        : !Same(entry, file) ? Fate.CopyWithFallback // a changed file keeps its earlier entry in case it never holds still; the worker checks the home when it uses it
        : present.Contains(file.Path) ? Fate.Carry
        : Fate.Copy; // the same bytes, but the home no longer holds them: nothing to carry and nothing to fall back to

    private static BackupDiff Split(Dictionary<string, BackupManifestEntry> old, IReadOnlyList<BackupLocalFile> local, IReadOnlySet<string> present)
    {
        List<BackupLocalFile> toCopy = [];
        List<BackupManifestEntry> carried = [];
        Dictionary<string, BackupManifestEntry> fallbacks = new(StringComparer.Ordinal);
        foreach (var file in local)
        {
            var entry = old.GetValueOrDefault(file.Path);
            var fate = FateOf(entry, file, present);
            if (fate == Fate.Carry)
            {
                carried.Add(entry!);
                continue;
            }

            toCopy.Add(file);
            if (fate == Fate.CopyWithFallback)
            {
                fallbacks[file.Path] = entry!;
            }
        }

        return new BackupDiff(toCopy, carried, fallbacks);
    }

    /// <summary>
    /// Whether the old entry already holds these bytes. A file read while it grew (<see cref="BackupManifestEntry.ChangedWhileRead"/>) is a prefix of what it is now,
    /// whatever its hash says, so it is copied again; a file that could not be hashed is copied.
    /// </summary>
    public static bool Same(BackupManifestEntry entry, BackupLocalFile file) =>
        file.Sha256.Length > 0 && !entry.ChangedWhileRead && (file.Database is { } database ? DatabaseSame(entry, database) : PlainSame(entry, file));

    private static bool DatabaseSame(BackupManifestEntry entry, BackupPackedDatabase database) =>
        entry.Encoding == database.Encoding && (database.Encoding is null ? entry.Sha256 : entry.PlainSha256) == database.PlainSha256;

    private static bool PlainSame(BackupManifestEntry entry, BackupLocalFile file) =>
        entry.Encoding is null && entry.Size == file.Size && entry.Sha256 == file.Sha256;
}
