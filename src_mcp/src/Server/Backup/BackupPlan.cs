namespace CoaiMcp.Server;

/// <summary>One file the run will copy now: where it is read from, where it sits in the set, and how it is encoded.</summary>
/// <param name="Path">Relative to the data folder, as the manifest spells it.</param>
/// <param name="SourceFile">The file the copy reads: the live file, or the staging file of the database.</param>
/// <param name="Database">Set for the database only.</param>
internal sealed record BackupPlanItem(string Path, string SourceFile, bool AppendOnly, BackupPackedDatabase? Database)
{
    public string StoredPath => Database?.Encoding == BackupManifestEntry.Gzip ? Path + ".gz" : Path;
}

/// <summary>What a run copies, and what it keeps from the last restore point without copying (D11).</summary>
/// <param name="ToCopy">Every file whose bytes are new.</param>
/// <param name="Carried">The entries of the last restore point whose bytes are still right; they keep their old <c>in</c>.</param>
internal sealed record BackupPlan(IReadOnlyList<BackupPlanItem> ToCopy, IReadOnlyList<BackupManifestEntry> Carried)
{
    /// <summary>With no earlier restore point to compare with, every file is copied.</summary>
    public static BackupPlan Everything(string dataDir, BackupListing listing, BackupPackedDatabase? database)
    {
        List<BackupPlanItem> items = [];
        if (database is not null)
        {
            items.Add(new BackupPlanItem("coai.db", database.File, false, database));
        }

        items.AddRange(listing.Files.Select(file => new BackupPlanItem(file.Path, System.IO.Path.Combine(dataDir, file.Path.Replace('/', System.IO.Path.DirectorySeparatorChar)), file.AppendOnly, null)));

        return new BackupPlan(items, []);
    }
}
