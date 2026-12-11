using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// <c>--backup --detach</c> (D13): reads the settings, evaluates D4 first when <c>--if-due</c> is given (nothing due is exit 0 at once: no spawn, no wait), then starts the supervisor
/// detached and waits up to five seconds until it holds the lease and has written its <c>running</c> record, or has ended. It never touches the backup folder itself.
/// </summary>
/// <remarks>
/// What it can tell from LOCAL files only: a lease held before it started is another run (75, nothing spawned); a new run id in <c>running</c> with the lease held is a start (0); a new
/// attempt in the state with the lease free is a run that already ended (0 when it was done, 74 when it failed); nothing in five seconds is a child that never took the lease (74).
/// </remarks>
internal static class BackupDetach
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    public const int Megabytes = 1024;

    public static async Task<int> RunAsync(
        BackupArgs given, BackupSettings settings, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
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
        var launched = await (seams?.Detach ?? Launch)(SpecOf(given, settings), ct);
        if (!launched.Started)
        {
            return BackupMode.Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Failed, "not-started", $"The backup could not be started: {launched.Detail}"), BackupMode.Failed);
        }

        return await WaitAsync(layout, before, output, note, clock, seams?.DetachWait ?? Wait, ct);
    }

    private static async Task<int> WaitAsync(BackupLayout layout, BackupState before, TextWriter output, Action<string> note, TimeProvider clock, TimeSpan wait, CancellationToken ct)
    {
        var begun = clock.GetTimestamp();
        while (clock.GetElapsedTime(begun) < wait)
        {
            var state = BackupStateStore.ReadState(layout);
            var held = BackupLease.IsHeld(layout);
            if (held && state.Running is { } running && running.RunId != before.Running?.RunId)
            {
                return BackupMode.Answer(output, note, new BackupModeAnswer(BackupModeAnswer.Started, RunId: running.RunId), BackupMode.Done);
            }

            if (!held && NewAttempt(before, state) is { } attempt)
            {
                return attempt.Result == BackupAttempt.Done
                    ? BackupMode.Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Done, RunId: attempt.RunId), BackupMode.Done)
                    : BackupMode.Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Failed, attempt.Reason, attempt.Sentence, attempt.RunId), BackupMode.Failed);
            }

            await Task.Delay(Poll, clock, ct);
        }

        return BackupMode.Answer(
            output,
            note,
            new BackupModeAnswer(BackupRunOutcome.Failed, "not-started", $"The backup was started but did not take its lease in {wait.TotalSeconds:0} seconds, so nothing is running."),
            BackupMode.Failed);
    }

    private static BackupAttempt? NewAttempt(BackupState before, BackupState now) =>
        now.LastAttempt is { } attempt && attempt.RunId != before.LastAttempt?.RunId ? attempt : null;

    private static DetachSpec SpecOf(BackupArgs given, BackupSettings settings)
    {
        var (executable, prefix) = LocalRuntime.SelfInvocation();
        List<string> arguments = [.. prefix, "--backup", .. given.IfDue ? new[] { BackupArgs.IfDueFlag } : [], .. given.PassedFlags];

        return new DetachSpec(executable, arguments, settings.DataDir, $"coai-backup-{Guid.NewGuid().ToString("N")[..12]}", Megabytes);
    }

    private static Task<DetachResult> Launch(DetachSpec spec, CancellationToken ct) => new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, ct: ct);
}
