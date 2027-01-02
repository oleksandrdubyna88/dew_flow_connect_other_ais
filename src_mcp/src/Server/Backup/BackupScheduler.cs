using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>What one look at "is a backup due" did.</summary>
internal enum BackupCheck
{
    /// <summary>The due rule says nothing is due.</summary>
    NotDue,

    /// <summary>The schedule is off, no folder is chosen, or there is no data folder yet: nothing to run.</summary>
    NothingToRun,

    /// <summary>The settings are refused (an unknown schedule word, a folder that overlaps the data): no backup runs, and the status says why.</summary>
    Refused,

    /// <summary>A live run holds the lease.</summary>
    Held,

    /// <summary>A detached <c>--backup --if-due</c> was started.</summary>
    Launched,

    /// <summary>It was due, and the launcher could not start the run.</summary>
    LaunchFailed,
}

/// <param name="Launch">What starts the detached run; null is the product's launcher. A test puts its own.</param>
internal sealed record BackupSchedulerOptions(
    Func<string, string?> Env, TimeProvider Clock, BackupPace Pace, Serilog.ILogger Log, Func<DetachSpec, CancellationToken, Task<DetachResult>>? Launch = null);

/// <summary>
/// The scheduler of a serving process: after the start is READY and the delay, it decides whether a backup is due, probes the lease, and starts
/// <c>coai-mcp --backup --if-due</c> detached; then it looks again every 30 minutes until serving ends. Nothing is added before the transport.
/// </summary>
/// <remarks>
/// <para><b>It reads local files only</b> — the settings, <c>state.json</c> and one non-blocking probe of the lease — and opens no backup folder: a check of a network share can hang, and the
/// finding about the folder is the detached run's, written into the state file. It never passes a series flag: a home is made only by a person's press (D3).</para>
/// <para><b>Nobody trusts a <c>running</c> record</b> (D5): only a held lease stops a look, so a run its process left behind does not stop the next due one.</para>
/// <para>The detached edge never throws: a look that fails is a line in the log and the next look is on time.</para>
/// </remarks>
internal static class BackupScheduler
{
    private static readonly string[] ScheduledArguments = ["--backup", BackupArgs.IfDueFlag];

    /// <summary>Starts the job on the thread pool. <paramref name="ready"/> is the start's own signal; a start that fails, or serving ending first, ends the job before any look.</summary>
    public static Task RunInBackground(Task ready, BackupSchedulerOptions options, CancellationToken ct) =>
        Task.Run(() => RunAsync(ready, options, ct), CancellationToken.None);

    private static async Task RunAsync(Task ready, BackupSchedulerOptions options, CancellationToken ct)
    {
        try
        {
            await ready.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception failure)
        {
            // A start that did not succeed is recorded by Program as the crash it is; here it only means there is nothing to schedule.
            options.Log.Warning("backup schedule: not started, the server never became ready: {Why}", Redaction.SafeText(failure.Message, Redaction.TitleLimit));

            return;
        }

        try
        {
            var clock = options.Clock;
            await Task.Delay(options.Pace.FirstCheck, clock, ct).ConfigureAwait(false);
            using var beat = new PeriodicTimer(options.Pace.Every, clock);
            do
            {
                await LookSafelyAsync(options, ct).ConfigureAwait(false);
            }
            while (await beat.WaitForNextTickAsync(ct).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Serving ended; the next start looks again.
        }
    }

    private static async Task LookSafelyAsync(BackupSchedulerOptions options, CancellationToken ct)
    {
        try
        {
            await CheckOnceAsync(options, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            // The detached edge: a look that fails is a line in the log and a retry at the next look, never a server that stops serving.
            options.Log.Warning(failure, "backup schedule: a look at whether a backup is due failed");
        }
    }

    /// <summary>One look: the settings, the due rule over the state file, the lease probe, and the launch.</summary>
    internal static async Task<BackupCheck> CheckOnceAsync(BackupSchedulerOptions options, CancellationToken ct)
    {
        var env = BackupSettings.Layered(options.Env);
        if (BackupSettings.Read(env) is not BackupSettingsRead.Usable usable)
        {
            return BackupCheck.Refused;
        }

        return Skipped(usable.Settings, options) ?? await LaunchAsync(usable.Settings, options with { Env = env }, ct);
    }

    /// <summary>Why nothing is started now, or null when a backup is due and free to start.</summary>
    private static BackupCheck? Skipped(BackupSettings settings, BackupSchedulerOptions options)
    {
        if (!Runnable(settings))
        {
            return BackupCheck.NothingToRun;
        }

        var layout = new BackupLayout(settings.DataDir);
        if (!BackupDue.Of(settings.Schedule, BackupStateStore.ReadState(layout).History, options.Clock).Due)
        {
            return BackupCheck.NotDue;
        }

        return BackupLease.IsHeld(layout) ? BackupCheck.Held : null;
    }

    private static bool Runnable(BackupSettings settings) => settings.RunsBackups && settings.DataDir.Length > 0 && Directory.Exists(settings.DataDir);

    private static async Task<BackupCheck> LaunchAsync(BackupSettings settings, BackupSchedulerOptions options, CancellationToken ct)
    {
        var launched = await (options.Launch ?? Launcher)(BackupLaunch.SpecOf(ScheduledArguments, settings, options.Env), ct).ConfigureAwait(false);
        if (launched.Started)
        {
            options.Log.Information("backup schedule: a backup is due and was started ({Road})", launched.Launcher);

            return BackupCheck.Launched;
        }

        options.Log.Warning("backup schedule: a backup is due and could not be started: {Why}", Redaction.SafeText(launched.Detail, Redaction.TitleLimit));

        return BackupCheck.LaunchFailed;
    }

    private static Task<DetachResult> Launcher(DetachSpec spec, CancellationToken ct) => new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, ct: ct);
}
