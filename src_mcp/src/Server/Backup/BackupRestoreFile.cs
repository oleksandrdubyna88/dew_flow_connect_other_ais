using System.IO.Compression;
using System.Security.Cryptography;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// One file of a restore point, read from the share and checked (D16, D19): opened by the no-follow road, its stored bytes hashed as they are read, and — for the database stored as
/// <c>gzip</c> — unpacked through the same read and its plain bytes hashed too. The bytes go to a new file below the staging folder, or nowhere when only verifying. Nothing here
/// throws for a reason the disk or the share gives: it answers the failure, naming the path.
/// </summary>
internal static class BackupRestoreFile
{
    public const string Missing = "file-missing";

    public const string Redirected = "source-redirected";

    public const string Mismatch = "hash-mismatch";

    public const string WriteFailed = "write-failed";

    private const int Chunk = 80 * 1024;

    /// <summary>Null when <paramref name="entry"/> was read, checked and (with a <paramref name="staging"/> folder) written; else the failure, naming the file.</summary>
    public static BackupRestoreResult? Place(ReadRoot root, BackupManifestEntry entry, string? staging, CancellationToken ct)
    {
        try
        {
            return Opened(HandleRead.Open(root, $"{entry.In}/data/{entry.StoredPath}", BackupShare.Rule, FileShare.Read), entry, staging, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return BackupRestoreResult.Fail(Mismatch, $"{entry.Path} could not be read from the backup or does not unpack ({e.Message}). Nothing was restored.");
        }
    }

    private static BackupRestoreResult? Opened(HandleOpen opened, BackupManifestEntry entry, string? staging, CancellationToken ct) => opened switch
    {
        HandleOpen.Opened file => Copied(file.Stream, entry, staging, ct),
        HandleOpen.Missing => BackupRestoreResult.Fail(Missing, $"The backup has no {entry.Path}: its bytes should be in {entry.In}/data/{entry.StoredPath}. Nothing was restored."),
        _ => BackupRestoreResult.Fail(Redirected, $"The backup's copy of {entry.Path} is not the file that was written: {((HandleOpen.Refused)opened).Reason}. Nothing was restored."),
    };

    private static BackupRestoreResult? Copied(FileStream stored, BackupManifestEntry entry, string? staging, CancellationToken ct)
    {
        using (stored)
        {
            var destination = staging is null ? new Destination(Stream.Null, null) : Destination.Make(staging, entry.Path);
            if (destination.Refusal is { } refusal)
            {
                return refusal;
            }

            using (destination.Stream)
            {
                var failure = entry.Encoding is null ? Raw(stored, destination.Stream, entry, ct) : Packed(stored, destination.Stream, entry, ct);
                destination.Stream.Flush();

                return failure;
            }
        }
    }

    private static BackupRestoreResult? Raw(Stream stored, Stream sink, BackupManifestEntry entry, CancellationToken ct)
    {
        using var hashed = new BackupHashedStream(stored);
        var over = Pump(hashed, sink, entry.Size, ct);

        return Judged(hashed, over, entry);
    }

    private static BackupRestoreResult? Judged(BackupHashedStream hashed, bool over, BackupManifestEntry entry)
    {
        var sha = hashed.Finish();

        return !over && hashed.Count == entry.Size && sha == entry.Sha256
            ? null
            : BackupRestoreResult.Fail(Mismatch, $"{entry.Path} in the backup is damaged: its bytes are not the ones that were stored (the hash or the size differs). Nothing was restored.");
    }

    private static BackupRestoreResult? Packed(Stream stored, Stream sink, BackupManifestEntry entry, CancellationToken ct)
    {
        using var hashed = new BackupHashedStream(stored);
        using var plain = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var unpacked = new GZipStream(hashed, CompressionMode.Decompress, leaveOpen: true);
        var counted = new HashingSink(sink, plain);
        var over = Pump(unpacked, counted, entry.PlainSize ?? 0, ct);

        return Judged(hashed, false, entry) ?? PlainJudged(over, counted.Count, Convert.ToHexStringLower(plain.GetHashAndReset()), entry);
    }

    private static BackupRestoreResult? PlainJudged(bool over, long count, string sha, BackupManifestEntry entry) =>
        !over && count == entry.PlainSize && sha == entry.PlainSha256
            ? null
            : BackupRestoreResult.Fail(Mismatch, $"{entry.Path} in the backup is damaged: it unpacks to bytes that are not the ones that were packed. Nothing was restored.");

    /// <summary>Copies at most <paramref name="limit"/> bytes; true when the source had more (a file that grew or was swapped for a longer one).</summary>
    private static bool Pump(Stream source, Stream sink, long limit, CancellationToken ct)
    {
        var buffer = new byte[Chunk];
        long total = 0;
        int got;
        while ((got = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            total += got;
            if (total > limit)
            {
                return true;
            }

            sink.Write(buffer, 0, got);
        }

        return false;
    }

    /// <summary>Where a file goes: a new file below the staging folder (its real path judged to be below it), or nowhere.</summary>
    private sealed record Destination(Stream Stream, BackupRestoreResult? Refusal)
    {
        public static Destination Make(string staging, string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(staging, path.Replace('/', Path.DirectorySeparatorChar)))!);
                var below = BackupManifestValidator.ResolveBelow(staging, path);

                return below.Ok ? new Destination(new FileStream(below.Path!, FileMode.CreateNew, FileAccess.Write, FileShare.None), null) : Failed(below.Refusal!.Sentence);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return Failed($"{path} could not be written: {e.Message}");
            }
        }

        private static Destination Failed(string why) => new(Stream.Null, BackupRestoreResult.Fail(WriteFailed, why + " Nothing was restored."));
    }

    /// <summary>A write-only stream that hashes and counts what goes through it on its way to <paramref name="inner"/>.</summary>
    private sealed class HashingSink(Stream inner, IncrementalHash hash) : Stream
    {
        public long Count { get; private set; }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            hash.AppendData(buffer, offset, count);
            Count += count;
            inner.Write(buffer, offset, count);
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
