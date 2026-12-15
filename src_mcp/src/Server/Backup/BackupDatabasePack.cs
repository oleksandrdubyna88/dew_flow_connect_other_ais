using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Server;

/// <summary>The database as the run will copy it: the file to copy, how it is encoded, and what the plain snapshot was.</summary>
/// <param name="File">The staging file the copy reads: <c>coai.db.gz</c> when compressed, else <c>coai.db</c>.</param>
/// <param name="Encoding"><c>gzip</c> or null.</param>
internal sealed record BackupPackedDatabase(string File, string? Encoding, string PlainSha256, long PlainSize);

/// <summary>What a test may do between the check of the source and SQLite's open of it.</summary>
internal sealed record BackupDatabaseSeams(Action? AfterCheck = null);

/// <summary>Why the snapshot was refused: the one word of D14 and its sentence.</summary>
internal sealed record BackupSnapshotRefusal(string Reason, string Sentence);

/// <summary>
/// The database part of a run (D8): the online snapshot into a local staging file (<see cref="DatabaseSnapshot"/>), then the owner's rule for compression —
/// gzip, fastest, when this snapshot compresses 2 to 1 or better, else the plain copy — decided by the measured ratio of THIS snapshot, never assumed (E1.S2
/// measured 2.83 to 1 at 0.6 s on 61 MB). The plain hash is kept beside the stored one, so a restore checks both.
/// </summary>
internal static class BackupDatabasePack
{
    public const string SnapshotFailed = "snapshot-failed";

    /// <summary>The owner's rule: compress when the ratio is this or better.</summary>
    public const double MinimumRatio = 2.0;

    public const string PlainName = "coai.db";

    public const string GzipName = "coai.db.gz";

    /// <summary>Whether a snapshot of <paramref name="plainSize"/> bytes that compressed to <paramref name="gzipSize"/> is stored compressed. Pure.</summary>
    public static bool Compresses(long plainSize, long gzipSize) => gzipSize > 0 && plainSize >= MinimumRatio * gzipSize;

    /// <summary>
    /// Empties <paramref name="staging"/>, snapshots <paramref name="databaseFile"/> into it and chooses the encoding. Either a packed database or the refusal. A
    /// database that is not there is no refusal: the answer is null and the run backs up the files alone.
    /// </summary>
    public static (BackupPackedDatabase? Packed, BackupSnapshotRefusal? Refusal) Pack(string databaseFile, string staging, Action<int>? onBytes = null, BackupDatabaseSeams? seams = null)
    {
        Empty(staging);
        var looked = Look(databaseFile);
        if (looked.Refusal is not null || !looked.Present)
        {
            return (null, looked.Refusal);
        }

        var plain = Path.Combine(staging, PlainName);
        if (Snapshot(databaseFile, plain, seams) is { } refusal)
        {
            return (null, refusal);
        }

        return (Choose(plain, Path.Combine(staging, GzipName), onBytes), null);
    }

    private static BackupSnapshotRefusal Failed(string sentence) => new(SnapshotFailed, sentence);

    /// <summary>
    /// The snapshot of the VERIFIED file: <c>coai.db</c> is opened by the handle road first, held while SQLite opens the same path, and the copy is made only if SQLite's connection
    /// is on that file (<see cref="BackupVerifiedDatabase"/>). Null when the snapshot is in <paramref name="plain"/> and sound; else the refusal.
    /// </summary>
    private static BackupSnapshotRefusal? Snapshot(string databaseFile, string plain, BackupDatabaseSeams? seams)
    {
        try
        {
            var (held, refusal) = BackupVerifiedDatabase.Open(databaseFile);
            if (held is null)
            {
                return refusal ?? Failed("The database could not be snapshotted: coai.db was gone when it was opened.");
            }

            using (held)
            {
                Between(seams);

                return Verdict(DatabaseSnapshot.TakeBound(databaseFile, plain, held.SqliteHasIt));
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            return Failed($"The database could not be snapshotted: {e.Message}");
        }
    }

    private static void Between(BackupDatabaseSeams? seams) => seams?.AfterCheck?.Invoke();

    private static BackupSnapshotRefusal? Verdict(DatabaseSnapshotResult? taken) =>
        taken is null ? BackupVerifiedDatabase.Redirected("SQLite opened another file than the one that was checked")
        : taken.Inspection.Sound ? null
        : Failed("The snapshot of the database did not pass its own check (integrity or schema step), so it was not backed up. The next backup tries again.");

    private sealed record Looked(bool Present, BackupSnapshotRefusal? Refusal);

    /// <summary>
    /// Whether there is a database file to snapshot. A file that is not there is no refusal (the run backs up the files alone); one that cannot be LOOKED AT (a folder that may not be
    /// searched, an I/O error) is a refusal naming the fault, because <see cref="File.Exists(string)"/> answers false for those too, and a run that went on without its database
    /// would be taken for a complete backup. SQLite opens the file by path, so the file is first opened by the verified handle road (no link, a regular file) and the connection is shown to be on it before anything is copied
    /// (<see cref="BackupVerifiedDatabase"/>); the snapshot's own integrity check is the second line.
    /// </summary>
    private static Looked Look(string file)
    {
        try
        {
            return File.GetAttributes(file).HasFlag(FileAttributes.Directory)
                ? new Looked(false, new BackupSnapshotRefusal(SnapshotFailed, "The database could not be snapshotted: coai.db is a folder, not a file."))
                : new Looked(true, null);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return new Looked(false, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Looked(false, new BackupSnapshotRefusal(SnapshotFailed, $"The database could not be looked at: {e.Message}"));
        }
    }

    private static BackupPackedDatabase Choose(string plain, string gzip, Action<int>? onBytes)
    {
        var plainSize = new FileInfo(plain).Length;
        var plainHash = HashOf(plain, onBytes);
        Compress(plain, gzip, onBytes);

        if (Compresses(plainSize, new FileInfo(gzip).Length))
        {
            File.Delete(plain);

            return new BackupPackedDatabase(gzip, BackupManifestEntry.Gzip, plainHash, plainSize);
        }

        File.Delete(gzip);

        return new BackupPackedDatabase(plain, null, plainHash, plainSize);
    }

    private static string HashOf(string file, Action<int>? onBytes)
    {
        using var input = BackupLocalOpen.Read(file);

        return BackupHashing.Sha256(input, onBytes);
    }

    private static void Compress(string plain, string gzip, Action<int>? onBytes)
    {
        using var input = BackupLocalOpen.Read(plain);
        using var output = new FileStream(gzip, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var packer = new GZipStream(output, CompressionLevel.Fastest);
        var buffer = new byte[80 * 1024];
        int got;
        while ((got = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            packer.Write(buffer, 0, got);
            onBytes?.Invoke(got);
        }
    }

    /// <summary>Removes a run's staging folder when the run ends; a folder that cannot be removed now is left for a later run's tidy.</summary>
    public static void Discard(string staging)
    {
        try
        {
            if (Directory.Exists(staging))
            {
                Runners.Files.GitScratch.DeleteEvenIfReadOnly(staging);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // left for TidyStaging
        }
    }

    private static void Empty(string folder)
    {
        if (Directory.Exists(folder))
        {
            Runners.Files.GitScratch.DeleteEvenIfReadOnly(folder);
        }

        Directory.CreateDirectory(folder);
    }
}
