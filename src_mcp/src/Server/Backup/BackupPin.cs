using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The pin of a restore or a verification (D12): <c>&lt;home&gt;/pins/&lt;random&gt;.json</c>, written before the restore reads and removed at its end, so a backup that finishes meanwhile
/// does not prune the folders the restore is reading. A home that cannot be written, or whose <c>pins</c> folder is a link out of it, gives no pin: <see cref="Held"/> is false and
/// <see cref="Why"/> says what happened, and the restore goes on, because its own checks of every hash still hold.
/// </summary>
internal sealed class BackupPin : IDisposable
{
    private readonly string? _file;

    private BackupPin(string? file, string why)
    {
        _file = file;
        Why = why;
    }

    public bool Held => _file is not null;

    /// <summary>Why there is no pin; empty when there is one.</summary>
    public string Why { get; }

    public static BackupPin Take(string home)
    {
        try
        {
            return Written(home);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new BackupPin(null, e.Message);
        }
    }

    private static BackupPin Written(string home)
    {
        var folder = Path.Combine(home, BackupRetention.PinsFolder);
        Directory.CreateDirectory(folder);
        var below = RealPath.ResolveBelow(home, folder, BackupShare.Rule);
        if (!below.Ok)
        {
            return new BackupPin(null, $"the pins folder is not a folder of the home: {below.Why}");
        }

        var file = Path.Combine(below.Path, Guid.NewGuid().ToString("N") + ".json");
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write("{}"u8);
        }

        return new BackupPin(file, string.Empty);
    }

    public void Dispose()
    {
        if (_file is null)
        {
            return;
        }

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
