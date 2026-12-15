using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>
/// <c>--backup-restore … --detach --status-file &lt;file&gt;</c>: the restore as durable background work, started the way a backup is (<see cref="BackupDetach"/>) — this same program detached through the shared
/// launcher (<c>systemd-run</c>, <c>setsid</c> or <c>CreateProcess</c>), so closing the window that asked does not end it and no caller holds a clock on it. This process judges the target first (a refusal is
/// answered at once and nothing is spawned), starts the child with <c>--status-file</c>, and waits up to five seconds until the child's file shows a NEW run: <c>started</c> when it is running, or what the child came
/// to when it already ended. The child's file is the durable answer afterwards (<see cref="BackupRestoreStatusFile"/>).
/// </summary>
internal static class BackupRestoreDetach
{
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);

    public const string OutcomeUnknown = "outcome-unknown";

    public const string NotStarted = "not-started";

    public static async Task<int> RunAsync(
        BackupRestoreArgs given, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams)
    {
        var live = PanelSettings.DataDirectoryFor(given.Env(env)).Path;

        return BackupRestoreTarget.Refusal(new BackupRestoreRequest(given.From, given.Id, given.To, live, false)) is { } refused
            ? BackupRestoreMode.Answer(output, note, BackupRestoreAnswer.Of(refused), BackupRestoreMode.Failed)
            : await StartedAsync(given, env, output, note, clock, ct, seams);
    }

    private static async Task<int> StartedAsync(
        BackupRestoreArgs given, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupRestoreSeams? seams)
    {
        var path = Path.GetFullPath(given.StatusFile);
        var before = RunOf(path);
        var launched = await DetachOf(seams)(SpecOf(given, path, env), ct);
        if (!launched.Started)
        {
            return BackupRestoreMode.Answer(output, note, new BackupRestoreAnswer(BackupRestoreResult.Failed, NotStarted, $"The restore could not be started: {launched.Detail}"), BackupRestoreMode.Failed);
        }

        var (answer, exit) = await WaitAsync(path, before, clock, WaitOf(seams), ct);

        return BackupRestoreMode.Answer(output, note, answer, exit);
    }

    private static string RunOf(string path) => BackupRestoreStatusFile.Read(path)?.RunId ?? string.Empty;

    private static Func<DetachSpec, CancellationToken, Task<DetachResult>> DetachOf(BackupRestoreSeams? seams) => seams?.Detach ?? Launch;

    private static TimeSpan WaitOf(BackupRestoreSeams? seams) => seams?.DetachWait ?? Wait;

    private static async Task<(BackupRestoreAnswer Answer, int Exit)> WaitAsync(string path, string before, TimeProvider clock, TimeSpan wait, CancellationToken ct)
    {
        var begun = clock.GetTimestamp();
        while (clock.GetElapsedTime(begun) < wait)
        {
            if (Seen(path, before) is { } seen)
            {
                return seen;
            }

            await Task.Delay(Poll, clock, ct);
        }

        return (Unknown(wait), BackupRestoreMode.Failed);
    }

    /// <summary>A start that was not seen in time is not a restore that never started: the child may be slow. The answer says so and where to look.</summary>
    private static BackupRestoreAnswer Unknown(TimeSpan wait) =>
        new(BackupRestoreResult.Failed, OutcomeUnknown, $"The restore was started, but its status file showed nothing after {wait.TotalSeconds:0} seconds, so what became of it is not known here. Read the status file again in a moment.");

    private static (BackupRestoreAnswer Answer, int Exit)? Seen(string path, string before) =>
        BackupRestoreStatusFile.Read(path) is { } read && read.RunId != before ? Reported(read.RunId, read.Ended) : null;

    private static (BackupRestoreAnswer Answer, int Exit) Reported(string runId, BackupRestoreAnswer? ended) =>
        ended is null
            ? (new BackupRestoreAnswer(BackupRestoreAnswer.StartedResult, RunId: runId), BackupRestoreMode.Done)
            : (ended, ended.Result == BackupRestoreResult.Restored ? BackupRestoreMode.Done : BackupRestoreMode.Failed);

    /// <summary>The child: the same restore without <c>--detach</c>, the status file as given, and the data folder named as this one named it.</summary>
    private static DetachSpec SpecOf(BackupRestoreArgs given, string statusFile, Func<string, string?> env) =>
        BackupLaunch.SpecFor(
            ["--backup-restore", BackupRestoreArgs.FromFlag, given.From, .. given.Id.Length > 0 ? new[] { BackupRestoreArgs.IdFlag, given.Id } : [], BackupRestoreArgs.ToFlag, given.To, BackupRestoreArgs.StatusFileFlag, statusFile, .. given.DataDir.Length > 0 ? new[] { BackupRestoreArgs.DataDirFlag, given.DataDir } : []],
            Path.GetDirectoryName(statusFile)!,
            env,
            "coai-restore");

    private static Task<DetachResult> Launch(DetachSpec spec, CancellationToken ct) => new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, ct: ct);
}
