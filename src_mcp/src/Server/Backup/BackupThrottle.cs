namespace CoaiMcp.Server;

/// <summary>
/// The speed cap of a backup (<c>COAI_BACKUP_MAX_KBPS</c>, D2): bytes through the destination, counted over the whole run, never allowed to be ahead of
/// what the cap pays for. Zero is no cap. A kilobyte is 1024 bytes.
/// </summary>
/// <remarks>The wait is a <see cref="Task.Delay(TimeSpan, TimeProvider, CancellationToken)"/> on the run's clock, so the run's cancellation reaches it.</remarks>
internal sealed class BackupThrottle(int maxKbps, TimeProvider clock, Action<int>? onBytes = null)
{
    private readonly long _started = clock.GetTimestamp();
    private long _bytes;

    /// <summary>A throttle that never waits.</summary>
    public static BackupThrottle Unlimited { get; } = new(0, TimeProvider.System);

    /// <summary>How long to wait so that <paramref name="bytes"/> have not gone faster than <paramref name="maxKbps"/> over <paramref name="elapsed"/>. Pure.</summary>
    public static TimeSpan DelayFor(long bytes, TimeSpan elapsed, int maxKbps)
    {
        if (maxKbps <= 0 || bytes <= 0)
        {
            return TimeSpan.Zero;
        }

        var owed = TimeSpan.FromSeconds(bytes / (maxKbps * 1024.0));

        return owed > elapsed ? owed - elapsed : TimeSpan.Zero;
    }

    /// <summary>Counts <paramref name="count"/> bytes that were just sent or read through the destination and waits if the run is ahead of its cap.</summary>
    public async ValueTask PaceAsync(int count, CancellationToken ct)
    {
        onBytes?.Invoke(count);
        if (maxKbps <= 0)
        {
            return;
        }

        var total = Interlocked.Add(ref _bytes, count);
        var wait = DelayFor(total, clock.GetElapsedTime(_started), maxKbps);
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, clock, ct);
        }
    }
}
