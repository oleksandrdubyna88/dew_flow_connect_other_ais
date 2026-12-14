using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The pin of a restore or a verification (D12): <c>&lt;home&gt;/pins/&lt;random&gt;.json</c>, written before the restore reads and removed at its end, so a backup that finishes meanwhile
/// does not prune the folders the restore is reading. A home that cannot be written, or whose <c>pins</c> folder is a link out of it, gives no pin: <see cref="Held"/> is false and
/// <see cref="Why"/> says what happened, and the restore goes on, because its own checks of every hash still hold.
/// </summary>
/// <remarks>
/// <para>The pin is written under the home's lock (<see cref="BackupHomeLock"/>), so it never lands in the middle of a prune's decision. A pin is honoured while it is younger than a day, so a
/// LIVE pin is touched again every <see cref="RefreshEvery"/> for as long as the restore runs: a restore that takes more than 24 hours keeps its series, and only a restore that died has a pin that grows
/// old.</para>
/// </remarks>
internal sealed class BackupPin : IDisposable
{
    /// <summary>How often a live pin is touched, so that it never reads as the pin of a restore that died.</summary>
    public static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(10);

    private readonly string? _file;

    private readonly Timer? _refresh;

    private readonly TimeProvider _clock;

    private BackupPin(string? file, string why, TimeProvider clock, TimeSpan refreshEvery)
    {
        _file = file;
        _clock = clock;
        Why = why;
        _refresh = file is null ? null : new Timer(_ => Touch(), null, refreshEvery, refreshEvery);
    }

    public bool Held => _file is not null;

    /// <summary>Why there is no pin; empty when there is one.</summary>
    public string Why { get; }

    public static BackupPin Take(string home, TimeProvider? clock = null, TimeSpan? refreshEvery = null)
    {
        var time = clock ?? TimeProvider.System;
        try
        {
            return Written(home, time, refreshEvery ?? RefreshEvery);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new BackupPin(null, e.Message, time, RefreshEvery);
        }
    }

    private static BackupPin Written(string home, TimeProvider clock, TimeSpan refreshEvery)
    {
        var folder = BackupHomeLock.PinsFolderOf(home);
        using var gate = BackupHomeLock.Take(home, clock);
        var file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write("{}"u8);
        }

        return new BackupPin(file, string.Empty, clock, refreshEvery);
    }

    private void Touch()
    {
        try
        {
            File.SetLastWriteTimeUtc(_file!, _clock.GetUtcNow().UtcDateTime);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The pin is gone (the restore ended) or the share is away; a pin that cannot be touched ends by its age.
        }
    }

    public void Dispose()
    {
        if (_file is null)
        {
            return;
        }

        _refresh?.Dispose();
        try
        {
            File.Delete(_file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A pin that cannot be removed ends by itself: the prune ignores one older than a day (D12).
        }
    }
}
