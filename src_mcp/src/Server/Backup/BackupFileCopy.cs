using System.Security.Cryptography;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a test (or a later story) may do at the two moments a copy is not looking: after the source was read, and after the destination was written.</summary>
/// <param name="AfterRead">Called with the source path after each read of it, before it is stamped again — where a writer would change it.</param>
/// <param name="BeforeOpen">Called with the source path right before each open of it — where a swap between the list and the open would happen.</param>
/// <param name="AfterWrite">Called with the destination path after each write of it is closed, before it is read back — where a bad disk would change it.</param>
internal sealed record BackupCopySeams(Action<string>? AfterRead = null, Action<string>? AfterWrite = null, Action<string>? BeforeOpen = null);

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

    /// <summary>What was opened is not the file that was listed: a link, or a folder that is one, was put in its place. Nothing is left at the destination; the run ends <c>source-redirected</c>.</summary>
    public sealed record Redirected(string Source, string Detail) : FileCopyOutcome
    {
        public string Reason => BackupReasons.SourceRedirected;

        public string Sentence => $"A file of the data folder was not the file that was listed: {Detail} ({System.IO.Path.GetFileName(Source)}). It was not copied and the backup was not marked complete.";
    }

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
    public const string SourceRedirected = "source-redirected";
}

/// <summary>
/// Copy one file and PROVE it (E1.S3.T4 of <c>research/PLAN_data_folder_backup.md</c>, D9): stamp the source, read it once with the sharing a live writer allows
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

    /// <summary>One file's copy, as its parts need them: what is read, where it goes, and how.</summary>
    private sealed record CopyJob(string Source, string Destination, bool AppendOnly, BackupThrottle Throttle, BackupCopySeams Seams, ReadRoot Root);

    public static async Task<FileCopyOutcome> CopyAsync(
        string source, string destination, bool appendOnly, BackupThrottle throttle, BackupCopySeams seams, ReadRoot root, CancellationToken ct)
    {
        var job = new CopyJob(source, destination, appendOnly, throttle, seams, root);
        for (var write = 1; write <= MaxWrites; write++)
        {
            if (await WriteOnceAsync(job, write, ct) is { } outcome)
            {
                return outcome;
            }
        }

        return new FileCopyOutcome.VerifyFailed(destination);
    }

    /// <summary>One write of the destination: an outcome when the file ended there (stored, gone, redirected, unsettled), or null when the read-back differed and it is to be written again.</summary>
    private static async Task<FileCopyOutcome?> WriteOnceAsync(CopyJob job, int write, CancellationToken ct)
    {
        var read = await ReadAndWriteAsync(job, ct);

        return read is ReadAnswer.Written written ? await VerifiedAsync(job, written, write, ct) : Ended(job, read);
    }

    private static async Task<FileCopyOutcome?> VerifiedAsync(CopyJob job, ReadAnswer.Written written, int write, CancellationToken ct)
    {
        job.Seams.AfterWrite?.Invoke(job.Destination);
        if (string.Equals(await HashOfAsync(job.Destination, job.Throttle, ct), written.Sha256, StringComparison.Ordinal))
        {
            return new FileCopyOutcome.Stored(written.Sha256, written.Bytes, written.ChangedWhileRead, written.Reads, write);
        }

        DeleteIfThere(job.Destination);

        return null;
    }

    /// <summary>A read that left nothing to keep: nothing stays at the destination.</summary>
    private static FileCopyOutcome Ended(CopyJob job, ReadAnswer read)
    {
        DeleteIfThere(job.Destination);

        return read switch
        {
            ReadAnswer.Redirected redirected => new FileCopyOutcome.Redirected(job.Source, redirected.Detail),
            ReadAnswer.Unsettled => new FileCopyOutcome.NotStored(BackupReasons.NeverSettled),
            _ => new FileCopyOutcome.Vanished(),
        };
    }

    private abstract record ReadAnswer
    {
        private ReadAnswer()
        {
        }

        public sealed record Gone : ReadAnswer;

        public sealed record Unsettled : ReadAnswer;

        public sealed record Redirected(string Detail) : ReadAnswer;

        public sealed record Written(string Sha256, long Bytes, bool ChangedWhileRead, int Reads) : ReadAnswer;
    }

    /// <summary>Up to <see cref="MaxReads"/> stamped reads of the source into the destination: the first that was still when it ended, else (append-only) the last.</summary>
    private static async Task<ReadAnswer> ReadAndWriteAsync(CopyJob job, CancellationToken ct)
    {
        ReadAnswer.Written? last = null;
        for (var read = 1; read <= MaxReads; read++)
        {
            var answer = await ReadStepAsync(job, read, ct);
            if (answer is not ReadAnswer.Written { ChangedWhileRead: true } changed)
            {
                return answer;
            }

            last = changed;
        }

        return Settled(job, last);
    }

    /// <summary>No read was still: an append-only file keeps the last read as it was (and says so), any other file is not stored.</summary>
    private static ReadAnswer Settled(CopyJob job, ReadAnswer.Written? last) => job.AppendOnly && last is not null ? last : new ReadAnswer.Unsettled();

    /// <summary>One stamped read: the file gone, a link in its place, or the bytes written with whether the file was still while they were read.</summary>
    private static async Task<ReadAnswer> ReadStepAsync(CopyJob job, int read, CancellationToken ct)
    {
        if (FileStamps.Of(job.Source) is not FileStampRead.Stamped before)
        {
            return new ReadAnswer.Gone();
        }

        var once = await ReadOnceAsync(job, before.Stamp.Size, ct);
        if (once is not Once.Copied copied)
        {
            return NotRead(once);
        }

        job.Seams.AfterRead?.Invoke(job.Source);

        return new ReadAnswer.Written(copied.Sha256, copied.Bytes, !StillThere(job.Source, before.Stamp, copied.Bytes), read);
    }

    private static ReadAnswer NotRead(Once once) => once is Once.Redirected redirected ? new ReadAnswer.Redirected(redirected.Detail) : new ReadAnswer.Gone();

    private static bool StillThere(string source, FileStamp before, long bytes) =>
        FileStamps.Of(source) is FileStampRead.Stamped after && after.Stamp == before && bytes == before.Size;

    /// <summary>What one read of the source came to.</summary>
    private abstract record Once
    {
        private Once()
        {
        }

        public sealed record Copied(string Sha256, long Bytes) : Once;

        public sealed record Gone : Once;

        public sealed record Redirected(string Detail) : Once;
    }

    private static readonly StringComparison PathRule = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    /// One read of the source — at most <paramref name="size"/> bytes of it, so a ledger that grows as it is read cannot keep this read going — hashed and written. The source is
    /// opened by a handle that is SHOWN to be the listed file under the data folder's real path (<see cref="HandleRead.Open"/>); a link put in its place, or in a folder above it, is
    /// <see cref="Once.Redirected"/> and nothing is read from it.
    /// </summary>
    private static async Task<Once> ReadOnceAsync(CopyJob job, long size, CancellationToken ct)
    {
        job.Seams.BeforeOpen?.Invoke(job.Source);
        var relative = Path.GetRelativePath(job.Root.Path, job.Source);
        var opened = IsBelow(relative) ? HandleRead.Open(job.Root, relative, PathRule, FileShare.ReadWrite | FileShare.Delete) : new HandleOpen.Refused("the file is not below the data folder");

        return await PumpedAsync(opened, job, size, ct);
    }

    private static async Task<Once> PumpedAsync(HandleOpen opened, CopyJob job, long size, CancellationToken ct)
    {
        if (opened is HandleOpen.Opened ok)
        {
            await using (ok.Stream)
            {
                return await PumpAsync(ok.Stream, job.Destination, size, job.Throttle, ct);
            }
        }

        return opened is HandleOpen.Refused refused ? new Once.Redirected(refused.Reason) : new Once.Gone();
    }

    private static bool IsBelow(string relative) =>
        !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    /// <summary>The destination is made new: a link (or anything) planted there is removed first and never written through, and a create that finds one anyway fails.</summary>
    private static async Task<Once> PumpAsync(Stream input, string destination, long size, BackupThrottle throttle, CancellationToken ct)
    {
        DeleteIfThere(destination);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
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

        return new Once.Copied(Convert.ToHexStringLower(hash.GetHashAndReset()), total);
    }

    /// <summary>The SHA-256 of a file as the operating system returns it now, paced like the write that made it.</summary>
    private static async Task<string> HashOfAsync(string file, BackupThrottle throttle, CancellationToken ct)
    {
        await using var input = BackupLocalOpen.Read(file);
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

    /// <summary>Deletes the file, or a link at its place (<see cref="File.Delete(string)"/> removes the link itself and does not follow it); nothing happens when there is none.</summary>
    private static void DeleteIfThere(string file) => File.Delete(file);
}
