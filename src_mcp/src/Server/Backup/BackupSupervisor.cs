using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server;

/// <summary>The three limits of a run (D3, D5), each ended from OUTSIDE the worker: a timer inside a process cannot end a blocked network call; a kill from outside can.</summary>
/// <param name="Stalled">No byte finished for this long: <c>stalled</c>. 10 minutes in the product.</param>
/// <param name="TooLong">The whole run: <c>too-long</c>. 6 hours.</param>
/// <param name="Poll">How often the supervisor looks at the worker's progress file.</param>
/// <param name="KillGrace">After a limit, how long the supervisor waits for the worker's tree to be gone before it stops waiting for a worker the kernel will not end.</param>
internal sealed record BackupLimits(TimeSpan Stalled, TimeSpan TooLong, TimeSpan Poll, TimeSpan KillGrace)
{
    public static BackupLimits Default { get; } = new(TimeSpan.FromMinutes(10), TimeSpan.FromHours(6), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
}

/// <summary>What the supervisor needs. <paramref name="WriteNotice"/> answers whether a line was offered; the product writes to the notices file.</summary>
internal sealed record BackupSupervisorOptions(
    BackupSettings Settings,
    BackupLimits Limits,
    TimeProvider Clock,
    IBackupWorkerHost Host,
    Func<ServerNotice, bool> WriteNotice,
    IReadOnlyList<string> PassedFlags);

/// <summary>How a run ended, as the mode prints it. <see cref="Exit"/> is D13's: 0 done, 74 failed, 75 the lease is held, 78 nothing to do with these settings.</summary>
internal sealed record BackupRunOutcome(int Exit, string Result, string Reason, string Sentence, string RunId, BackupSuccess? Success)
{
    public const string Done = "done";

    public const string Failed = "failed";

    public const string Held = "held";

    public const string Refused = "refused";
}

/// <summary>
/// The supervisor of a backup run (D5 of <c>research/PLAN_data_folder_backup.md</c>): it takes the lease, writes a new run id, starts the worker, and enforces the three
/// limits. It touches only LOCAL files; every call on the backup folder is the worker's.
/// </summary>
/// <remarks>
/// <para><b>It does not wait for a worker the kernel will not end.</b> On a limit it cancels the host (the launcher kills the worker's tree), waits
/// <see cref="BackupLimits.KillGrace"/> and then writes the failed state and frees the lease whether the host answered or not. The launcher itself waits for the process
/// to exit without a bound after the kill, so the supervisor must never await it past the limit.</para>
/// <para><b>Nobody trusts a <c>running</c> record</b>: the lease, held while this run lives and freed by the kernel when it dies, says who is running. A record left by a run
/// whose lease is free is an interrupted run, and this run records it. Two in a row are <c>write-failed</c>, and a notice.</para>
/// <para>The stall limit reads one number, the worker's finished bytes. A worker that is blocked cannot raise it, whatever its beat says.</para>
/// </remarks>
internal static class BackupSupervisor
{
    public const string Stalled = "stalled";

    public const string TooLong = "too-long";

    public const string Cancelled = "cancelled";

    public static async Task<BackupRunOutcome> RunAsync(BackupSupervisorOptions options, CancellationToken ct)
    {
        var settings = options.Settings;
        var layout = new BackupLayout(settings.DataDir);
        if (PreconditionOf(settings) is { } refused)
        {
            return refused;
        }

        using var lease = BackupLease.TryTake(layout);
        if (lease is null)
        {
            return new BackupRunOutcome(75, BackupRunOutcome.Held, "lease-held", "Another backup of this data folder is running; this one wrote nothing.", string.Empty, null);
        }

        var state = RecordInterrupted(options, layout, BackupStateStore.ReadState(layout));
        var runId = BackupIds.Next(options.Clock.GetUtcNow(), NewestId(state));
        TidyLocal(layout, runId, options.Clock.GetUtcNow());

        return await Supervise(options, layout, state, runId, ct);
    }

    /// <summary>The refusals that need no lease: no folder chosen, no series started in it, or no data folder. D13's 78.</summary>
    internal static BackupRunOutcome? PreconditionOf(BackupSettings settings) =>
        !Directory.Exists(settings.DataDir) ? Refuse("no-data-folder", $"The data folder {settings.DataDir} is not there, so there is nothing to back up. coai never makes a named data folder.")
        : !settings.HasFolder ? Refuse(BackupHomeGuard.NoFolder, "No backup folder is chosen, so nothing is backed up. Choose one on the Setup page.")
        : InThisSeries(settings) ? null
        : Refuse(BackupHomeGuard.NoSeries, $"No backup series was started in {settings.Folder}. Start one there (\"Start a new series here\"), or continue the series that is already in it.");

    private static bool InThisSeries(BackupSettings settings) =>
        BackupStateStore.ReadIdentity(new BackupLayout(settings.DataDir)) is { } identity && BackupHomeGuard.SamePath(identity.Home, settings.Home);

    private static async Task<BackupRunOutcome> Supervise(BackupSupervisorOptions options, BackupLayout layout, BackupState before, string runId, CancellationToken ct)
    {
        var clock = options.Clock;
        var started = clock.GetUtcNow();
        var running = new BackupRunning(runId, Environment.ProcessId, BackupProgressReporter.StartOf(Environment.ProcessId, clock), 0, default, "starting", 0, 0, started, started);
        BackupStateStore.WriteState(layout, before with { Running = running });
        BackupStateStore.WriteRun(layout, running);

        using var workerEnd = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var host = Task.Run(() => options.Host.RunAsync(new BackupWorkerLaunch(runId, options.PassedFlags), workerEnd.Token), CancellationToken.None);
        var limit = await Watch(options, layout, running, host, ct);
        if (limit.Length > 0)
        {
            await workerEnd.CancelAsync();
            await Task.WhenAny(host, Task.Delay(options.Limits.KillGrace, clock, CancellationToken.None));
        }

        var attempt = Finish(options, layout, before, running, host, limit);
        BackupStateStore.WriteState(layout, attempt.State);
        Notify(options, before.LastAttempt, attempt.Outcome);

        return attempt.Outcome;
    }

    /// <summary>Watches the worker until it ends or a limit comes. Returns the limit's word, or empty when the host ended by itself.</summary>
    private static async Task<string> Watch(BackupSupervisorOptions options, BackupLayout layout, BackupRunning first, Task<int> host, CancellationToken ct)
    {
        var watch = new BackupWatch(options, layout, first);
        while (!host.IsCompleted)
        {
            await Task.WhenAny(host, Task.Delay(options.Limits.Poll, options.Clock, CancellationToken.None));
            if (ct.IsCancellationRequested)
            {
                return Cancelled;
            }

            if (Reached(watch, host) is { } limit)
            {
                return limit;
            }
        }

        return string.Empty;
    }

    /// <summary>The limit that has come while the worker still runs, or null.</summary>
    private static string? Reached(BackupWatch watch, Task<int> host) => host.IsCompleted ? null : watch.Limit();

    /// <summary>Copies the worker's progress into <c>state.json</c> (the supervisor's file) and the run record, when it changed.</summary>
    internal static BackupRunning Moved(BackupLayout layout, BackupRunning now, BackupProgress progress)
    {
        var next = now with
        {
            WorkerPid = progress.WorkerPid,
            WorkerStartedUtc = progress.WorkerStartedUtc,
            Phase = progress.Phase,
            Files = progress.Files,
            Bytes = progress.BytesDone,
            BeatUtc = progress.BeatUtc,
        };
        if (next == now)
        {
            return now;
        }

        BackupStateStore.WriteRun(layout, next);
        BackupStateStore.WriteState(layout, BackupStateStore.ReadState(layout) with { Running = next });

        return next;
    }

    private sealed record Attempt(BackupState State, BackupRunOutcome Outcome);

    private static Attempt Finish(BackupSupervisorOptions options, BackupLayout layout, BackupState before, BackupRunning running, Task<int> host, string limit)
    {
        var ended = options.Clock.GetUtcNow();
        var (result, reason, sentence) = Judge(options, layout, running.RunId, host, limit);
        var previous = before.LastAttempt;
        if (result is { Ok: true, Success: { } success })
        {
            var done = new BackupAttempt(running.RunId, BackupAttempt.Done, string.Empty, string.Empty, running.StartedUtc, ended, 0);

            return new Attempt(new BackupState(BackupState.CurrentFormat, success, done, null), new BackupRunOutcome(0, BackupRunOutcome.Done, string.Empty, string.Empty, running.RunId, success));
        }

        var failures = (previous is { Result: not BackupAttempt.Done } last ? last.FailuresInARow : 0) + 1;
        var failed = new BackupAttempt(running.RunId, BackupAttempt.Failed, reason, sentence, running.StartedUtc, ended, failures);

        return new Attempt(before with { LastAttempt = failed, Running = null }, new BackupRunOutcome(74, BackupRunOutcome.Failed, reason, sentence, running.RunId, null));
    }

    private static (BackupWorkerResult? Result, string Reason, string Sentence) Judge(BackupSupervisorOptions options, BackupLayout layout, string runId, Task<int> host, string limit) =>
        LimitSentence(options.Limits, limit) is { } sentence ? (null, limit, sentence) : Reported(BackupStateStore.ReadProgress(layout, runId)?.Result, host);

    /// <summary>The sentence for a limit that ended the run, or null when the worker ended by itself.</summary>
    private static string? LimitSentence(BackupLimits limits, string limit) => limit switch
    {
        Stalled => $"The backup wrote no byte for {limits.Stalled.TotalMinutes:0.##} minutes, so it was ended. The earlier restore points are untouched; the next backup tries again.",
        TooLong => $"The backup ran for {limits.TooLong.TotalHours:0.##} hours, so it was ended. The earlier restore points are untouched; the next backup tries again.",
        Cancelled => "The backup was stopped before it ended. Nothing was marked complete.",
        _ => null,
    };

    private static (BackupWorkerResult? Result, string Reason, string Sentence) Reported(BackupWorkerResult? answer, Task<int> host) =>
        answer is null ? (null, BackupWorker.WriteFailed, $"The backup worker ended (exit {(host.IsCompletedSuccessfully ? host.Result : -1)}) without saying how, so nothing was marked complete.")
        : answer.Ok ? (answer, string.Empty, string.Empty)
        : (answer, answer.Reason, answer.Sentence);

    private static void Notify(BackupSupervisorOptions options, BackupAttempt? previous, BackupRunOutcome outcome)
    {
        var now = options.Clock.GetUtcNow();
        if (outcome.Exit == 74 && BackupNotices.IsDue(outcome.Reason, previous, now, options.Clock.LocalTimeZone))
        {
            options.WriteNotice(BackupNotices.Of(outcome.Reason, outcome.Sentence, now));
        }
    }

    /// <summary>
    /// The lease is ours, so a <c>running</c> record in the state belongs to a run that is gone: record it as interrupted. The second interrupted run in a row is a failure,
    /// <c>write-failed</c>, with its notice (D14).
    /// </summary>
    private static BackupState RecordInterrupted(BackupSupervisorOptions options, BackupLayout layout, BackupState state)
    {
        if (state.Running is not { } gone)
        {
            return state;
        }

        var now = options.Clock.GetUtcNow();
        var twice = state.LastAttempt is { Result: BackupAttempt.Interrupted };
        var attempt = InterruptedAttempt(gone, state.LastAttempt, twice, now);
        var recorded = state with { LastAttempt = attempt, Running = null };
        BackupStateStore.WriteState(layout, recorded);
        if (twice && BackupNotices.IsDue(attempt.Reason, state.LastAttempt, now, options.Clock.LocalTimeZone))
        {
            options.WriteNotice(BackupNotices.Of(attempt.Reason, attempt.Sentence, now));
        }

        return recorded;
    }

    private static BackupAttempt InterruptedAttempt(BackupRunning gone, BackupAttempt? last, bool twice, DateTimeOffset now) =>
        twice
            ? new BackupAttempt(gone.RunId, BackupAttempt.Failed, BackupWorker.WriteFailed, "Two backups in a row ended without finishing and without saying why (the process was gone). Nothing was marked complete.", gone.StartedUtc, now, FailuresAfter(last))
            : new BackupAttempt(gone.RunId, BackupAttempt.Interrupted, "interrupted", "The last backup ended without finishing (its process was gone). Nothing was marked complete.", gone.StartedUtc, now, FailuresAfter(last));

    /// <summary>How many failures in a row there are once one more is counted: the last attempt's count plus one, or one when it was a success or there was none.</summary>
    private static int FailuresAfter(BackupAttempt? last) => (last is { Result: not BackupAttempt.Done } failed ? failed.FailuresInARow : 0) + 1;

    private static string NewestId(BackupState state) => Later(state.LastSuccess?.Id, state.LastAttempt?.RunId);

    private static string Later(string? first, string? second) => new[] { first ?? string.Empty, second ?? string.Empty }.Max(StringComparer.Ordinal)!;

    /// <summary>Removes the local progress and run records of runs older than a week, never the current one.</summary>
    private static void TidyLocal(BackupLayout layout, string currentRunId, DateTimeOffset now)
    {
        foreach (var file in new[] { layout.Progress, layout.Runs }.SelectMany(JsonFilesIn).Where(file => IsOldRecord(file, currentRunId, now)))
        {
            TryDelete(file);
        }
    }

    /// <summary>The records of a local folder. A folder that is not there has none; one that cannot be read fails the run (<c>write-failed</c>).</summary>
    private static List<string> JsonFilesIn(string folder)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder, "*.json")];
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }

    private static bool IsOldRecord(string file, string currentRunId, DateTimeOffset now)
    {
        var id = Path.GetFileNameWithoutExtension(file);

        return id != currentRunId && BackupIds.MomentOf(id) is { } moment && now - moment > BackupHousekeeping.QuarantineKeeps;
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
            // left for the next run
        }
    }

    private static BackupRunOutcome Refuse(string reason, string sentence) => new(78, BackupRunOutcome.Refused, reason, sentence, string.Empty, null);
}
