namespace CoaiMcp.Server;

/// <summary>What one dated folder still holds: the stored paths below its <c>data</c> folder (the database spelled <c>coai.db.gz</c> when it is compressed).</summary>
internal sealed record BackupHoldsRecord(int Format, string Id, IReadOnlyList<string> Paths)
{
    public const int CurrentFormat = 1;
}

/// <summary>
/// <c>&lt;data&gt;/backup/holds/&lt;id&gt;.json</c> (D12): what each dated folder holds, so the prune lists nothing on the share and repeats no delete. It is a cache of the
/// manifests: a folder holds exactly the entries of its own manifest whose <c>in</c> is its own id. When the file is lost it is made again from that manifest.
/// </summary>
internal static class BackupHolds
{
    /// <summary>The stored paths a manifest puts in the folder <paramref name="id"/>: the entries whose bytes are its own.</summary>
    public static IReadOnlyList<string> OfManifest(BackupManifest manifest, string id) =>
        [.. manifest.Files.Where(entry => entry.In == id).Select(entry => entry.StoredPath).Order(StringComparer.Ordinal)];

    public static void Write(BackupLayout layout, string id, IReadOnlyList<string> paths) =>
        BackupStateStore.Write(layout.HoldsOf(id), new BackupHoldsRecord(BackupHoldsRecord.CurrentFormat, id, paths), ServerJsonContext.Default.BackupHoldsRecord);

    /// <summary>The paths the folder holds, from its file; null when there is none, it cannot be read, or it is another folder's.</summary>
    public static IReadOnlyList<string>? Read(BackupLayout layout, string id) =>
        BackupStateStore.Read(layout.HoldsOf(id), ServerJsonContext.Default.BackupHoldsRecord) is { } record && record.Id == id && record.Format == BackupHoldsRecord.CurrentFormat
            ? record.Paths
            : null;

    /// <summary>The paths the folder holds: its file, or else what its own manifest says (and the file is written again).</summary>
    public static IReadOnlyList<string> Of(BackupLayout layout, string home, string id)
    {
        if (Read(layout, id) is { } known)
        {
            return known;
        }

        var manifest = BackupPrevious.ManifestOf(layout, home, id);
        if (manifest is null)
        {
            return [];
        }

        var paths = OfManifest(manifest, id);
        try
        {
            Write(layout, id, paths);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The local disk refused the cache; it is rebuilt again next time.
        }

        return paths;
    }

    public static void Remove(BackupLayout layout, string id)
    {
        TryDelete(layout.HoldsOf(id));
        TryDelete(layout.ManifestOf(id));
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // left for the next run
        }
    }
}
