namespace CoaiMcp.Server;

/// <summary>
/// How a backup looks at the folder a person named, and how long it waits for the answer (D3). Every call on that folder is made through <see cref="Bounded"/>: a
/// share that does not answer must cost 15 seconds and a reason, never the run. A test hands its own folder, volume and bound.
/// </summary>
/// <param name="Bound">How long one look at the folder may take. 15 seconds in the product.</param>
/// <param name="VolumeOf">Which volume a path is on.</param>
internal sealed record BackupFolderSeams(TimeSpan Bound, Func<string, BackupVolume> VolumeOf, Serilog.ILogger? Log = null)
{
    public static readonly TimeSpan DefaultBound = TimeSpan.FromSeconds(15);

    public static BackupFolderSeams Real { get; } = new(DefaultBound, BackupVolumes.Read);

    /// <summary>The product's seams, with the faults of looks that were given up on told through <paramref name="log"/>.</summary>
    public static BackupFolderSeams RealWith(Serilog.ILogger log) => new(DefaultBound, BackupVolumes.Read, log);

    /// <summary>
    /// Runs <paramref name="look"/> on a thread of its own and waits at most <see cref="Bound"/> for it. A look that never returns is left behind (the thread of a
    /// blocked call cannot be ended from here) and answers <c>false</c>: the caller says <c>folder-missing</c>.
    /// </summary>
    /// <remarks>
    /// The fault of a look is READ by a continuation that is registered BEFORE anything can throw (a cancellation of the caller included), so the finalizer never reports it as an unobserved
    /// task exception. When the look had been given up on by then, the fault is told through <see cref="Log"/>; a look the caller waited for is the caller's to report.
    /// </remarks>
    public async Task<(bool Answered, T Value)> Bounded<T>(Func<T> look, CancellationToken ct)
    {
        var task = Task.Run(look, CancellationToken.None);
        var given = new GivenUp(Log);
        _ = task.ContinueWith(given.Observed, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        if (await Task.WhenAny(task, Task.Delay(Bound, ct)) == task)
        {
            return await AnswerOf(task);
        }

        given.Abandon(task);
        ct.ThrowIfCancellationRequested();

        return (false, default!);
    }

    private static async Task<(bool Answered, T Value)> AnswerOf<T>(Task<T> task)
    {
        try
        {
            return (true, await task);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (false, default!);
        }
    }

    /// <summary>Whether a look was given up on, and the one telling of its fault.</summary>
    private sealed class GivenUp(Serilog.ILogger? log)
    {
        private int told;

        private volatile bool abandoned;

        public void Observed(Task look)
        {
            var fault = look.Exception?.GetBaseException().Message; // reading it is what marks the fault observed
            if (abandoned)
            {
                Tell(fault);
            }
        }

        public void Abandon(Task look)
        {
            abandoned = true;
            if (look.IsFaulted)
            {
                Tell(look.Exception?.GetBaseException().Message);
            }
        }

        private void Tell(string? fault)
        {
            if (Interlocked.Exchange(ref told, 1) == 0)
            {
                log?.Warning("A look at the backup folder that had been given up on ended with: {Fault}", fault);
            }
        }
    }
}
