using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>What a test may put in place of the product's own parts of <c>--backup</c>: the worker host, the detached start, the limits, the wait of <c>--detach</c>, the folder bounds.</summary>
internal sealed record BackupModeSeams(
    IBackupWorkerHost? Host = null,
    Func<DetachSpec, CancellationToken, Task<DetachResult>>? Detach = null,
    BackupLimits? Limits = null,
    TimeSpan? DetachWait = null,
    BackupFolderSeams? Folder = null);

/// <summary>
/// <c>--backup</c> (D13 of <c>research/PLAN_data_folder_backup.md</c>): one supervised run in the foreground, the same detached, the two presses of D3 that copy no data, and the
/// worker the supervisor starts. Stdout is one JSON object; a sentence for a person goes to stderr.
/// </summary>
/// <remarks>
/// <para><b>Exit codes.</b> 0 done, nothing due, started or a series made; 65 an argument that is wrong; 74 the run failed or the folder could not be used; 75 another backup holds the
/// lease; 78 there is nothing to run with these settings (no folder, one that overlaps the data, an unknown schedule word, no series started in it). <b>Never 64</b>: a binary that
/// knows this mode never answers like an old one.</para>
/// <para>The mode reads the settings from the environment a server is started with and lets <c>--data-dir</c> and <c>--to</c> stand over it for this one run. It never makes the
/// backup folder; the only home it makes is a person's press, <c>--start-new-series</c>.</para>
/// </remarks>
internal static class BackupMode
{
    public const int Done = 0;

    public const int BadArgument = 65;

    public const int Failed = 74;

    public const int Held = 75;

    public const int Nothing = 78;

    private static readonly string[] SettingUpReasons =
    [
        BackupHomeGuard.NoFolder, BackupHomeGuard.NoSeries, BackupHomeGuard.FolderOverlapsData, BackupHomeGuard.OtherInstallation, BackupSeries.NoRestorePoint,
    ];

    /// <param name="args">The arguments AFTER <c>--backup</c>.</param>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams = null)
    {
        var parsed = BackupArgs.Parse(args);
        if (!parsed.Ok)
        {
            note(parsed.Why);

            return BadArgument;
        }

        var effective = parsed.Value.Env(env);
        var read = BackupSettings.Read(effective);
        if (read is BackupSettingsRead.Refused { Refusal: var refusal })
        {
            return Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Refused, refusal.Reason, refusal.Sentence), Nothing);
        }

        return await DispatchAsync(parsed.Value, ((BackupSettingsRead.Usable)read).Settings, effective, output, note, clock, ct, seams);
    }

    private static async Task<int> DispatchAsync(
        BackupArgs given, BackupSettings settings, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
    {
        if (given.Worker)
        {
            return await WorkerAsync(given, settings, output, clock, ct, seams);
        }

        if (given.IsSeriesPress)
        {
            return await PressAsync(given, settings, output, note, clock, ct, seams);
        }

        return Quiet(given, settings, clock) is { } quiet ? Answer(output, note, quiet, Done) : await RunOnceAsync(given, settings, env, output, note, clock, ct, seams);
    }

    /// <summary>With <c>--if-due</c>, the answer of a run that is not due; else none.</summary>
    private static BackupModeAnswer? Quiet(BackupArgs given, BackupSettings settings, TimeProvider clock) => given.IfDue ? NotDue(settings, clock) : null;

    private static async Task<int> RunOnceAsync(
        BackupArgs given, BackupSettings settings, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams) =>
        given.Detach
            ? await BackupDetach.RunAsync(given, settings, env, output, note, clock, ct, seams)
            : await SuperviseAsync(given, settings, env, output, note, clock, ct, seams);

    /// <summary>Why a scheduled run has nothing to do, or null when one is due. A schedule that is off or no folder chosen is a quiet answer, not a failure.</summary>
    internal static BackupModeAnswer? NotDue(BackupSettings settings, TimeProvider clock)
    {
        if (!settings.RunsBackups)
        {
            return new BackupModeAnswer(BackupModeAnswer.NothingDue, settings.HasFolder ? "off" : BackupHomeGuard.NoFolder);
        }

        var due = BackupDue.Of(settings.Schedule, BackupStateStore.ReadState(new BackupLayout(settings.DataDir)).History, clock);

        return due.Due ? null : new BackupModeAnswer(BackupModeAnswer.NothingDue, due.Reason);
    }

    private static async Task<int> SuperviseAsync(
        BackupArgs given, BackupSettings settings, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
    {
        var limits = seams?.Limits ?? BackupLimits.Default;
        var dir = PanelSettings.DataDirectoryFor(env);
        var options = new BackupSupervisorOptions(settings, limits, clock, HostOf(seams, settings, limits), notice => ServerNotices.Append(dir, notice), given.PassedFlags);
        var outcome = await BackupSupervisor.RunAsync(options, ct);

        return Answer(output, note, BackupModeAnswer.Of(outcome), outcome.Exit);
    }

    private static IBackupWorkerHost HostOf(BackupModeSeams? seams, BackupSettings settings, BackupLimits limits) => seams?.Host ?? ProductHost(settings, limits);

    private static BackupFolderSeams FolderOf(BackupModeSeams? seams) => seams?.Folder ?? BackupFolderSeams.Real;

    private static BackupProcessHost ProductHost(BackupSettings settings, BackupLimits limits)
    {
        var (executable, prefix) = LocalRuntime.SelfInvocation();

        return new BackupProcessHost(new ProcessLauncher(), executable, prefix, settings.DataDir, limits.TooLong + TimeSpan.FromMinutes(2));
    }

    private static async Task<int> WorkerAsync(BackupArgs given, BackupSettings settings, TextWriter output, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
    {
        var options = new BackupWorkerOptions(settings, given.RunId, clock, FolderOf(seams), TimeSpan.FromSeconds(5));
        var result = await BackupWorker.RunAsync(options, ct);
        await output.WriteLineAsync(WorkerAnswer(result, given.RunId).ToJson());

        return result.Ok ? Done : Failed;
    }

    private static BackupModeAnswer WorkerAnswer(BackupWorkerResult result, string runId) =>
        result.Ok ? new BackupModeAnswer(BackupRunOutcome.Done, RunId: runId) : new BackupModeAnswer(BackupRunOutcome.Failed, result.Reason, result.Sentence, runId);

    /// <summary>The two presses of D3, under the lease so no backup runs while the home is made or checked. They copy no data.</summary>
    private static async Task<int> PressAsync(BackupArgs given, BackupSettings settings, TextWriter output, Action<string> note, TimeProvider clock, CancellationToken ct, BackupModeSeams? seams)
    {
        if (!Directory.Exists(settings.DataDir))
        {
            return Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Refused, "no-data-folder", $"The data folder {settings.DataDir} is not there. coai never makes a named data folder."), Nothing);
        }

        var layout = new BackupLayout(settings.DataDir);
        using var lease = BackupLease.TryTake(layout);
        if (lease is null)
        {
            return Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Held, "lease-held", "Another backup of this data folder is running; nothing was changed."), Held);
        }

        return Report(output, note, await SeriesAsync(given, settings, layout, FolderOf(seams), clock, ct));
    }

    private static async Task<BackupSeriesAnswer> SeriesAsync(BackupArgs given, BackupSettings settings, BackupLayout layout, BackupFolderSeams folder, TimeProvider clock, CancellationToken ct) =>
        given.StartNew
            ? await BackupSeries.StartNewAsync(settings, layout, given.AllowSameVolume, folder, clock, ct)
            : await BackupSeries.AdoptAsync(settings, layout, folder, clock, ct);

    private static int Report(TextWriter output, Action<string> note, BackupSeriesAnswer answer) => answer switch
    {
        BackupSeriesAnswer.Started started => Answer(output, note, new BackupModeAnswer(BackupModeAnswer.Series, SeriesId: started.Id, Home: started.Home), Done),
        BackupSeriesAnswer.SameVolume same => Answer(output, note, new BackupModeAnswer(BackupModeAnswer.SameVolume, BackupSeries.SameVolumeWord, same.Sentence), Nothing),
        BackupSeriesAnswer.Refused refused => Answer(output, note, new BackupModeAnswer(BackupRunOutcome.Refused, refused.Refusal.Reason, refused.Refusal.Sentence), ExitOf(refused.Refusal.Reason)),
        _ => Failed,
    };

    /// <summary>78 for a refusal that is about how this is set up (nothing was tried), 74 for one the disk gave.</summary>
    internal static int ExitOf(string reason) => SettingUpReasons.Contains(reason, StringComparer.Ordinal) ? Nothing : Failed;

    internal static int Answer(TextWriter output, Action<string> note, BackupModeAnswer answer, int exit)
    {
        output.WriteLine(answer.ToJson());
        if (exit != Done && answer.Sentence is { Length: > 0 } sentence)
        {
            note(sentence);
        }

        return exit;
    }
}
