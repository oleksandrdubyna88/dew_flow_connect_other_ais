namespace CoaiMcp.Server;

/// <summary>
/// The one-backup-at-a-time lease (D5 of <c>research/PLAN_data_folder_backup.md</c>): a file on the DATA folder's own disk, held open with
/// <see cref="FileShare.None"/> for as long as the run lives. The kernel frees it when the process dies, however it dies, so nobody trusts a
/// <c>running</c> record: a free lease with such a record is an interrupted run.
/// </summary>
/// <remarks>
/// A starting run tries 3 times in 300 ms, so that a probe (the scheduler's, <c>--backup-status</c>'s) that holds the file for a moment never costs it the run.
/// The probe opens it once, without waiting, and closes it at once. A data folder that is itself on a share makes the lease as reliable as that share's locks (known limit).
/// </remarks>
internal sealed class BackupLease : IDisposable
{
    /// <summary>How many times a starting run tries, and how long it waits between tries (3 tries in 300 ms).</summary>
    public const int Tries = 3;

    public static readonly TimeSpan TryEvery = TimeSpan.FromMilliseconds(100);

    private FileStream? _held;

    private BackupLease(FileStream held) => _held = held;

    /// <summary>The lease, or null when another process holds it after every try. Makes <c>&lt;data&gt;/backup/</c>; the data folder itself must already be there.</summary>
    public static BackupLease? TryTake(BackupLayout layout)
    {
        Directory.CreateDirectory(layout.Root);
        for (var attempt = 1; attempt <= Tries; attempt++)
        {
            if (Open(layout.Lease) is { } held)
            {
                return new BackupLease(held);
            }

            if (attempt < Tries)
            {
                Thread.Sleep(TryEvery);
            }
        }

        return null;
    }

    /// <summary>Whether a live process holds the lease right now. One non-blocking open, closed at once; a lease file that is not there is not held.</summary>
    public static bool IsHeld(BackupLayout layout)
    {
        if (!File.Exists(layout.Lease))
        {
            return false;
        }

        using var probe = Open(layout.Lease);

        return probe is null;
    }

    private static FileStream? Open(string file)
    {
        try
        {
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            // A sharing violation: somebody else holds it. Any other fault is a different kind of IOException only on a disk that is gone — it is held as far as this run can tell.
            return null;
        }
    }

    public void Dispose()
    {
        var held = Interlocked.Exchange(ref _held, null);
        held?.Dispose();
    }
}
