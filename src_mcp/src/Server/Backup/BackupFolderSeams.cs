namespace CoaiMcp.Server;

/// <summary>
/// How a backup looks at the folder a person named, and how long it waits for the answer (D3). Every call on that folder is made through <see cref="Bounded"/>: a
/// share that does not answer must cost 15 seconds and a reason, never the run. A test hands its own folder, volume and bound.
/// </summary>
/// <param name="Bound">How long one look at the folder may take. 15 seconds in the product.</param>
/// <param name="VolumeOf">Which volume a path is on.</param>
internal sealed record BackupFolderSeams(TimeSpan Bound, Func<string, BackupVolume> VolumeOf)
{
    public static readonly TimeSpan DefaultBound = TimeSpan.FromSeconds(15);

    public static BackupFolderSeams Real { get; } = new(DefaultBound, BackupVolumes.Read);

    /// <summary>
    /// Runs <paramref name="look"/> on a thread of its own and waits at most <see cref="Bound"/> for it. A look that never returns is left behind (the thread of a
    /// blocked call cannot be ended from here) and answers <c>false</c>: the caller says <c>folder-missing</c>.
    /// </summary>
    /// <remarks>An abandoned look that fails later has its fault READ (and written to stderr) by a continuation that waits for nothing, so the finalizer never reports it as an unobserved task exception.</remarks>
    public async Task<(bool Answered, T Value)> Bounded<T>(Func<T> look, CancellationToken ct)
    {
        var task = Task.Run(look, CancellationToken.None);
        var delay = Task.Delay(Bound, ct);
        if (await Task.WhenAny(task, delay) != task)
        {
            ct.ThrowIfCancellationRequested();
            _ = task.ContinueWith(Observed, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            return (false, default!);
        }

        try
        {
            return (true, await task);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (false, default!);
        }
    }

    private static void Observed(Task abandoned) =>
        Console.Error.WriteLine($"[coai-mcp] a look at the backup folder that had been given up on ended with: {abandoned.Exception?.GetBaseException().Message}");
}
