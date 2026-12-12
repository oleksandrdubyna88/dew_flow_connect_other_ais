namespace CoaiMcp.Server;

/// <summary>
/// What the supervisor knows while it waits for a worker: when the run began, when the worker last finished a byte, and the run record as it was last copied into <c>state.json</c>. Asked once a
/// poll, it follows the worker's progress file and says which limit, if any, has come (<see cref="BackupSupervisor.Stalled"/>, <see cref="BackupSupervisor.TooLong"/>). It touches local files only.
/// </summary>
internal sealed class BackupWatch
{
    private readonly BackupSupervisorOptions options;

    private readonly BackupLayout layout;

    private readonly string runId;

    private readonly TimeProvider clock;

    private readonly long begun;

    private long lastMove;

    private long lastBytes = -1;

    private BackupRunning running;

    public BackupWatch(BackupSupervisorOptions options, BackupLayout layout, BackupRunning first)
    {
        this.options = options;
        this.layout = layout;
        runId = first.RunId;
        running = first;
        clock = options.Clock;
        begun = clock.GetTimestamp();
        lastMove = begun;
    }

    /// <summary>Follows the progress file, then the limit that has come, or null.</summary>
    public string? Limit()
    {
        Follow();

        return clock.GetElapsedTime(lastMove) >= options.Limits.Stalled ? BackupSupervisor.Stalled
            : clock.GetElapsedTime(begun) >= options.Limits.TooLong ? BackupSupervisor.TooLong
            : null;
    }

    private void Follow()
    {
        if (BackupStateStore.ReadProgress(layout, runId) is not { } progress)
        {
            return;
        }

        running = BackupSupervisor.Moved(layout, running, progress);
        if (progress.BytesDone != lastBytes)
        {
            lastBytes = progress.BytesDone;
            lastMove = clock.GetTimestamp();
        }
    }
}
