using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a run copies, and what it keeps from the last restore point without copying (D11).</summary>
/// <param name="ToCopy">Every file whose bytes are new.</param>
/// <param name="Carried">The entries of the last restore point whose bytes are still right; they keep their old <c>in</c>.</param>
/// <param name="Fallbacks">For a copied file that was in the last restore point: that earlier entry.</param>
internal sealed record BackupPlan(IReadOnlyList<BackupPlanItem> ToCopy, IReadOnlyList<BackupManifestEntry> Carried, IReadOnlyDictionary<string, BackupManifestEntry> Fallbacks);

/// <summary>One file the run will copy now: where it is read from, where it sits in the set, and how it is encoded.</summary>
/// <param name="Path">Relative to the data folder, as the manifest spells it.</param>
/// <param name="SourceFile">The file the copy reads: the live file, or the staging file of the database.</param>
/// <param name="Database">Set for the database only.</param>
internal sealed record BackupPlanItem(string Path, string SourceFile, bool AppendOnly, BackupPackedDatabase? Database)
{
    public string StoredPath => Database?.Encoding == BackupManifestEntry.Gzip ? Path + ".gz" : Path;
}

/// <summary>
/// Hashes every local file (a local disk: seconds for about 113 MB) and applies <see cref="BackupDiffer"/>. With no earlier restore point everything is copied; so is
/// everything whose bytes the home no longer holds, which is how a file a person deleted from the share comes back.
/// </summary>
internal static class BackupPlanner
{
    public static BackupPlan Make(string dataDir, ReadRoot root, BackupListing listing, BackupPackedDatabase? database, BackupManifest? previous, Func<IReadOnlyList<BackupManifestEntry>, IReadOnlySet<string>> presentIn, Action<int>? onBytes = null)
    {
        List<BackupLocalFile> local = [];
        if (database is not null)
        {
            local.Add(new BackupLocalFile("coai.db", database.PlainSha256, database.PlainSize, false, database.File, database));
        }

        local.AddRange(listing.Files.Select(file =>
        {
            var source = System.IO.Path.Combine(dataDir, file.Path.Replace('/', System.IO.Path.DirectorySeparatorChar));

            return new BackupLocalFile(file.Path, HashOf(root, file.Path, onBytes), file.Size, file.AppendOnly, source, null);
        }));
        var diff = BackupDiffer.Of(previous, local, presentIn);

        return new BackupPlan([.. diff.ToCopy.Select(file => new BackupPlanItem(file.Path, file.SourceFile, file.AppendOnly, file.Database))], diff.Carried, diff.Fallbacks);
    }

    /// <summary>
    /// The SHA-256 of a local file read through the same verified open as the copy (<see cref="HandleRead.Open"/>), or empty when it cannot be read now: a file that vanished, is
    /// locked, or is not the listed file is then copied, and the copy has its own verdict (and refuses a link). Each block read is counted in <paramref name="onBytes"/>.
    /// </summary>
    private static string HashOf(ReadRoot root, string relative, Action<int>? onBytes)
    {
        try
        {
            if (HandleRead.Open(root, relative, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal, FileShare.ReadWrite | FileShare.Delete) is not HandleOpen.Opened opened)
            {
                return string.Empty;
            }

            using (opened.Stream)
            {
                return BackupHashing.Sha256(opened.Stream, onBytes);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }
}
