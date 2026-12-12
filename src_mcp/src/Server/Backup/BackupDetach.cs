using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>
/// <c>--backup --detach</c> (D13): reads the settings, evaluates D4 first when <c>--if-due</c> is given (nothing due is exit 0 at once: no spawn, no wait), then starts the supervisor
/// detached and waits up to five seconds until it holds the lease and has written its <c>running</c> record, or has ended. It never touches the backup folder itself.
/// </summary>
/// <remarks>
/// What it can tell from LOCAL files only: a lease held before it started is another run (75, nothing spawned); a new run id in <c>running</c> with the lease held is a start (0); a new
/// attempt in the state with the lease free is a run that already ended (0 when it was done, 74 when it failed); nothing in five seconds is an outcome that is not known from here (74, <c>outcome-unknown</c>, naming <c>--backup-status</c>): the child may only be slow.
/// </remarks>
internal static class BackupDetach
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    public static async Task<int> RunAsync(
        BackupArgs given, BackupSettings settings, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
    {
        if (BackupSupervisor.PreconditionOf(settings) is { } refused)
        {
            return BackupMode.Answer(output, note, BackupModeAnswer.Of(refused), BackupMode.Nothing);
        }

        var layout = new BackupLayout(settings.DataDir);
        if (BackupLease.IsHeld(layout))
        {
            return BackupMode.Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Held, "lease-held", "Another backup of this data folder is running; none was started."), BackupMode.Held);
        }

        var before = BackupStateStore.ReadState(layout);
        var launched = await DetachOf(seams)(SpecOf(given, settings, env), ct);
        if (!launched.Started)
        {
            return BackupMode.Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Failed, "not-started", $"The backup could not be started: {launched.Detail}"), BackupMode.Failed);
        }

        var (answer, exit) = await WaitAsync(layout, before, clock, WaitOf(seams), ct);

        return BackupMode.Answer(output, note, answer, exit);
    }

    private static Func<DetachSpec, CancellationToken, Task<DetachResult>> DetachOf(BackupModeSeams? seams) => seams?.Detach ?? Launch;

    private static TimeSpan WaitOf(BackupModeSeams? seams) => seams?.DetachWait ?? Wait;

    /// <summary>The word of a wait that ended with no answer: what the run came to is not known from here.</summary>
    public const string OutcomeUnknown = "outcome-unknown";

    private static async Task<(BackupModeAnswer Answer, int Exit)> WaitAsync(BackupLayout layout, BackupState before, TimeProvider clock, TimeSpan wait, CancellationToken ct)
    {
        var begun = clock.GetTimestamp();
        while (clock.GetElapsedTime(begun) < wait)
        {
            if (Seen(layout, before) is { } seen)
            {
                return seen;
            }

            await Task.Delay(Poll, clock, ct);
        }

        return (Unknown(wait), BackupMode.Failed);
    }

    /// <summary>
    /// A start that was not seen in time is NOT a run that never started: the child may be slow (a loaded machine, a share that is slow to answer) and take its lease after this process
    /// has gone. So the answer says the outcome is unknown and where to look, and never "nothing is running".
    /// </summary>
    private static BackupModeAnswer Unknown(TimeSpan wait) =>
        new(BackupRunOutcome.Failed, OutcomeUnknown, $"The backup was started, but it had not taken its lease after {wait.TotalSeconds:0} seconds, so what became of it is not known here. Run coai-mcp --backup-status to see whether a backup is running or how the last one ended.");

    private static (BackupModeAnswer Answer, int Exit)? Seen(BackupLayout layout, BackupState before)
    {
        var state = BackupStateStore.ReadState(layout);

        return BackupLease.IsHeld(layout) ? Started(state, before) : Ended(state, before);
    }

    private static (BackupModeAnswer Answer, int Exit)? Started(BackupState state, BackupState before) =>
        state.Running is { } running && running.RunId != before.Running?.RunId ? (new BackupModeAnswer(BackupModeAnswer.Started, RunId: running.RunId), BackupMode.Done) : null;

    private static (BackupModeAnswer Answer, int Exit)? Ended(BackupState state, BackupState before) =>
        NewAttempt(before, state) is { } attempt ? (AnswerOf(attempt), attempt.Result == BackupAttempt.Done ? BackupMode.Done : BackupMode.Failed) : null;

    private static BackupModeAnswer AnswerOf(BackupAttempt attempt) =>
        attempt.Result == BackupAttempt.Done
            ? new BackupModeAnswer(BackupRunOutcome.Done, RunId: attempt.RunId)
            : new BackupModeAnswer(BackupRunOutcome.Failed, attempt.Reason, attempt.Sentence, attempt.RunId);

    private static BackupAttempt? NewAttempt(BackupState before, BackupState now) =>
        now.LastAttempt is { } attempt && attempt.RunId != before.LastAttempt?.RunId ? attempt : null;

    private static DetachSpec SpecOf(BackupArgs given, BackupSettings settings, Func<string, string?> env) =>
        BackupLaunch.SpecOf(["--backup", .. given.IfDue ? new[] { BackupArgs.IfDueFlag } : [], .. given.PassedFlags], settings, env);

    private static Task<DetachResult> Launch(DetachSpec spec, CancellationToken ct) => new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, ct: ct);
}
