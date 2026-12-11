using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Server;

/// <summary>The database as the run will copy it: the file to copy, how it is encoded, and what the plain snapshot was.</summary>
/// <param name="File">The staging file the copy reads: <c>coai.db.gz</c> when compressed, else <c>coai.db</c>.</param>
/// <param name="Encoding"><c>gzip</c> or null.</param>
internal sealed record BackupPackedDatabase(string File, string? Encoding, string PlainSha256, long PlainSize);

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
    public static (BackupPackedDatabase? Packed, BackupSnapshotRefusal? Refusal) Pack(string databaseFile, string staging)
    {
        Empty(staging);
        if (!File.Exists(databaseFile))
        {
            return (null, null);
        }

        var plain = Path.Combine(staging, PlainName);
        try
        {
            var taken = DatabaseSnapshot.Take(databaseFile, plain);
            if (!taken.Inspection.Sound)
            {
                return (null, new BackupSnapshotRefusal(SnapshotFailed, "The snapshot of the database did not pass its own check (integrity or schema step), so it was not backed up. The next backup tries again."));
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            return (null, new BackupSnapshotRefusal(SnapshotFailed, $"The database could not be snapshotted: {e.Message}"));
        }

        return (Choose(plain, Path.Combine(staging, GzipName)), null);
    }

    private static BackupPackedDatabase Choose(string plain, string gzip)
    {
        var plainSize = new FileInfo(plain).Length;
        var plainHash = HashOf(plain);
        using (var input = File.OpenRead(plain))
        using (var output = File.Create(gzip))
        using (var packer = new GZipStream(output, CompressionLevel.Fastest))
        {
            input.CopyTo(packer);
        }

        if (Compresses(plainSize, new FileInfo(gzip).Length))
        {
            File.Delete(plain);

            return new BackupPackedDatabase(gzip, BackupManifestEntry.Gzip, plainHash, plainSize);
        }

        File.Delete(gzip);

        return new BackupPackedDatabase(plain, null, plainHash, plainSize);
    }

    private static string HashOf(string file)
    {
        using var input = File.OpenRead(file);

        return Convert.ToHexStringLower(SHA256.HashData(input));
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
