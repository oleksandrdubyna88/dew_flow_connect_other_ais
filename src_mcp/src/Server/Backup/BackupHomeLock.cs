using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The one lock of the retention and the pins of a home (D12 of <c>research/PLAN_data_folder_backup.md</c>): <c>&lt;home&gt;/pins/.lock</c>, made with <see cref="FileMode.CreateNew"/> so that exactly one party holds it.
/// A restore takes it to write its pin; a prune takes it for each folder it decides on, and looks for a pin and deletes INSIDE it. So a pin is either written before a decision — and the decision
/// sees it and stops — or after the decision ended, and then the restore reads its point again and finds it gone (<c>restore-point-expired</c>): never in between, where the delete that follows the
/// look could take what the restore is about to read.
/// </summary>
/// <remarks>
/// <para><b>A lease, so that a holder that died blocks nobody.</b> A lock whose file was not touched for <see cref="Lease"/> is broken by the next party; a prune that has a long folder to go through
/// calls <see cref="Touch"/> between files. A party that waits longer than its <c>wait</c> gets no lock (<c>null</c>): a prune then stops, as it does for a pin, and a later run takes it up; a restore
/// writes its pin all the same, because a pin without the lock still stops every LATER decision.</para>
/// <para>Release removes the file only while it still holds this holder's token, so a holder whose lease ran out never removes the lock of the party that broke it.</para>
/// </remarks>
internal sealed class BackupHomeLock : IDisposable
{
    public const string FileName = ".lock";

    /// <summary>A lock not touched for this long was left by a holder that is gone.</summary>
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    /// <summary>How long a party waits for the lock before it goes on without it.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(25);

    /// <summary>What a prune waits, lock released, between two decisions: longer than a waiter's poll, so a restore that is waiting for the lock gets it, instead of the prune taking it again before the waiter looks.</summary>
    public static readonly TimeSpan Yield = TimeSpan.FromMilliseconds(60);

    private readonly string _file;

    private readonly string _token;

    private readonly TimeProvider _clock;

    private BackupHomeLock(string file, string token, TimeProvider clock)
    {
        _file = file;
        _token = token;
        _clock = clock;
    }

    /// <summary>The <c>pins</c> folder of the home, made when it is not there, as a real path below the home. A pins folder that leaves the home is an <see cref="IOException"/>.</summary>
    public static string PinsFolderOf(string home)
    {
        var folder = Path.Combine(home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(folder);
        var below = RealPath.ResolveBelow(home, folder, BackupShare.Rule);

        return below.Ok ? below.Path : throw new IOException($"the pins folder is not a folder of the home: {below.Why}");
    }

    /// <summary>The lock, or null when it stayed taken for longer than <paramref name="wait"/> (default <see cref="Wait"/>). A home that cannot be written is an <see cref="IOException"/> or an <see cref="UnauthorizedAccessException"/>.</summary>
    public static BackupHomeLock? Take(string home, TimeProvider clock, TimeSpan? wait = null)
    {
        var file = Path.Combine(PinsFolderOf(home), FileName);
        var token = Guid.NewGuid().ToString("N");
        var started = clock.GetTimestamp();
        for (var attempt = 0; !TryCreate(file, token, attempt); attempt++)
        {
            BreakIfStale(file, clock);
            if (clock.GetElapsedTime(started) > (wait ?? Wait))
            {
                return null;
            }

            Thread.Sleep(Poll);
        }

        return new BackupHomeLock(file, token, clock);
    }

    /// <summary>
    /// Makes the lock file; false when it is taken. The holder may release it between the refusal and the look at it, so a refusal while no file is there counts as taken too — for the first
    /// few tries; a create that keeps failing with nothing in the way is a real fault and goes on as one.
    /// </summary>
    private static bool TryCreate(string file, string token, int attempt)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(System.Text.Encoding.UTF8.GetBytes(token));

            return true;
        }
        catch (IOException) when (attempt < 5 || File.Exists(file))
        {
            return false;
        }
    }

    private static void BreakIfStale(string file, TimeProvider clock)
    {
        try
        {
            var info = new FileInfo(file);
            if (info.Exists && clock.GetUtcNow() - new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero) > Lease)
            {
                File.Delete(file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Another party broke it first, or the share refused: the next look decides again.
        }
    }

    /// <summary>Renews the lease; a prune calls it between the files of a folder.</summary>
    public void Touch()
    {
        try
        {
            File.SetLastWriteTimeUtc(_file, _clock.GetUtcNow().UtcDateTime);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The lock was broken: this holder's lease had run out.
        }
    }

    public void Dispose()
    {
        try
        {
            if (File.ReadAllText(_file) == _token)
            {
                File.Delete(_file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not ours any more, or not there: it ends by its lease.
        }
    }
}
