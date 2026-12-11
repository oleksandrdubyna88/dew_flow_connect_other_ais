using System.Security.Cryptography;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a test (or a later story) may do at the two moments a copy is not looking: after the source was read, and after the destination was written.</summary>
/// <param name="AfterRead">Called with the source path after each read of it, before it is stamped again — where a writer would change it.</param>
/// <param name="AfterWrite">Called with the destination path after each write of it is closed, before it is read back — where a bad disk would change it.</param>
internal sealed record BackupCopySeams(Action<string>? AfterRead = null, Action<string>? AfterWrite = null);

/// <summary>How copying one file ended. A closed union: a file is <see cref="Stored"/> only when its read-back hash was equal.</summary>
internal abstract record FileCopyOutcome
{
    private FileCopyOutcome()
    {
    }

    /// <summary>
    /// The bytes are at the destination and were read back with the SHA-256 they were read with.
    /// <paramref name="ChangedWhileRead"/> is true for an append-only file that grew through every read: what is stored is a prefix as it was read, and
    /// the manifest lists it so; it is never presented as a settled copy.
    /// </summary>
    public sealed record Stored(string Sha256, long Bytes, bool ChangedWhileRead, int Reads, int Writes) : FileCopyOutcome;

    /// <summary>A file that is not append-only and would not stay still through every read: nothing is left at the destination (<see cref="BackupReasons.NeverSettled"/>).</summary>
    public sealed record NotStored(string Reason) : FileCopyOutcome;

    /// <summary>The source was gone when it was opened — a session deleted since the list was made. Not a failure.</summary>
    public sealed record Vanished : FileCopyOutcome;

    /// <summary>Three writes in a row read back as something else. Nothing is left at the destination; the run ends <c>verify-failed</c> and names <paramref name="Destination"/>.</summary>
    public sealed record VerifyFailed(string Destination) : FileCopyOutcome
    {
        public string Reason => BackupReasons.VerifyFailed;

        public string Sentence => $"A copy of a file did not read back equal after {BackupFileCopy.MaxWrites} tries: {Destination}. The backup was not marked complete.";
    }
}

/// <summary>The words a backup says for a file that was not stored.</summary>
internal static class BackupReasons
{
    public const string NeverSettled = "never-settled";
    public const string VerifyFailed = "verify-failed";
}

/// <summary>
/// Copy one file and PROVE it (E1.S3.T4 of <c>todo/PLAN_data_folder_backup.md</c>, D9): stamp the source, read it once with the sharing a live writer allows
/// while hashing and writing, stamp it again — any difference reads it again, at most <see cref="MaxReads"/> times — then read the written file back and hash it.
/// A different hash deletes the file and writes it again, at most <see cref="MaxWrites"/> times.
/// </summary>
/// <remarks>
/// <para><b>What "unchanged" means.</b> The size, the modification time and, on Linux, the change time. A rewrite in place that keeps the size changes the
/// modification time, and one that also puts the modification time back changes the change time, which a program cannot set. A rewrite within one clock tick of the
/// first stamp is not seen: that is the residual.</para>
/// <para><b>What the read-back proves.</b> That the bytes the operating system returns for the written file are the bytes that were sent. A read-back answered from
/// the cache proves the bytes that were sent, not the bytes on the NAS's disk (known limit, <c>module_server.md</c>).</para>
/// <para><b>A file that may be torn is never marked verified.</b> An append-only file (a ledger, a log) that grew through every read is stored as the last
/// read saw it, from the start of the file to the size it had when that read began, and says so (<see cref="FileCopyOutcome.Stored.ChangedWhileRead"/>). Any other file that
/// never settles is not stored.</para>
/// <para><b>Both ceilings are ceilings of this unit, not of the run:</b> the run's three limits (D3) are the supervisor's, because a blocked network call cannot be
/// ended from inside the process that is blocked in it. Cancellation reaches every read and write here.</para>
/// <para>The destination's folder must exist: the run makes its own folders, never this unit. An I/O fault (a full disk, a refused write) is thrown, because
/// the run, not this unit, decides what it means (<c>write-failed</c>).</para>
/// </remarks>
internal static class BackupFileCopy
{
    /// <summary>Reads of the source before an unsettled file is given up on.</summary>
    public const int MaxReads = 3;

    /// <summary>Writes of the destination before the copy is given up on as unverifiable.</summary>
    public const int MaxWrites = 3;

    private const int BufferSize = 80 * 1024;

    public static async Task<FileCopyOutcome> CopyAsync(
        string source, string destination, bool appendOnly, BackupThrottle throttle, BackupCopySeams seams, CancellationToken ct)
    {
        for (var write = 1; write <= MaxWrites; write++)
        {
            var read = await ReadAndWriteAsync(source, destination, appendOnly, throttle, seams, ct);
            switch (read)
            {
                case ReadAnswer.Gone:
                    DeleteIfThere(destination);

                    return new FileCopyOutcome.Vanished();
                case ReadAnswer.Unsettled:
                    DeleteIfThere(destination);

                    return new FileCopyOutcome.NotStored(BackupReasons.NeverSettled);
                case ReadAnswer.Written written:
                    seams.AfterWrite?.Invoke(destination);
                    if (string.Equals(await HashOfAsync(destination, throttle, ct), written.Sha256, StringComparison.Ordinal))
                    {
                        return new FileCopyOutcome.Stored(written.Sha256, written.Bytes, written.ChangedWhileRead, written.Reads, write);
                    }

                    DeleteIfThere(destination);

                    break;
                default:
                    throw new InvalidOperationException("a read answers gone, unsettled or written");
            }
        }

        return new FileCopyOutcome.VerifyFailed(destination);
    }

    private abstract record ReadAnswer
    {
        private ReadAnswer()
        {
        }

        public sealed record Gone : ReadAnswer;

        public sealed record Unsettled : ReadAnswer;

        public sealed record Written(string Sha256, long Bytes, bool ChangedWhileRead, int Reads) : ReadAnswer;
    }

    /// <summary>Up to <see cref="MaxReads"/> stamped reads of the source into the destination: the first that was still when it ended, else (append-only) the last.</summary>
    private static async Task<ReadAnswer> ReadAndWriteAsync(
        string source, string destination, bool appendOnly, BackupThrottle throttle, BackupCopySeams seams, CancellationToken ct)
    {
        ReadAnswer.Written? last = null;
        for (var read = 1; read <= MaxReads; read++)
        {
            if (FileStamps.Of(source) is not FileStampRead.Stamped before)
            {
                return new ReadAnswer.Gone();
            }

            var copied = await ReadOnceAsync(source, destination, before.Stamp.Size, throttle, ct);
            if (copied is null)
            {
                return new ReadAnswer.Gone();
            }

            seams.AfterRead?.Invoke(source);
            var still = FileStamps.Of(source) is FileStampRead.Stamped after && after.Stamp == before.Stamp && copied.Bytes == before.Stamp.Size;
            last = new ReadAnswer.Written(copied.Sha256, copied.Bytes, !still, read);
            if (still)
            {
                return last;
            }
        }

        return appendOnly && last is not null ? last : new ReadAnswer.Unsettled();
    }

    private sealed record Copied(string Sha256, long Bytes);

    /// <summary>One read of the source — at most <paramref name="size"/> bytes of it, so a ledger that grows as it is read cannot keep this read going — hashed and written. Null when the source is gone.</summary>
    private static async Task<Copied?> ReadOnceAsync(string source, string destination, long size, BackupThrottle throttle, CancellationToken ct)
    {
        try
        {
            await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[BufferSize];
            long total = 0;
            while (total < size)
            {
                var got = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, size - total)), ct);
                if (got == 0)
                {
                    break;
                }

                hash.AppendData(buffer, 0, got);
                await output.WriteAsync(buffer.AsMemory(0, got), ct);
                total += got;
                await throttle.PaceAsync(got, ct);
            }

            await output.FlushAsync(ct);

            return new Copied(Convert.ToHexStringLower(hash.GetHashAndReset()), total);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException && !File.Exists(source))
        {
            return null;
        }
    }

    /// <summary>The SHA-256 of a file as the operating system returns it now, paced like the write that made it.</summary>
    private static async Task<string> HashOfAsync(string file, BackupThrottle throttle, CancellationToken ct)
    {
        await using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        int got;
        while ((got = await input.ReadAsync(buffer, ct)) > 0)
        {
            hash.AppendData(buffer, 0, got);
            await throttle.PaceAsync(got, ct);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static void DeleteIfThere(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }
}
