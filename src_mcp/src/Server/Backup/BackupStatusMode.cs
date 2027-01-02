using System.Text.Json;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>--backup-status</c> prints: the schedule, the folder, the home, whether one is due, the last success and attempt, and whether a run is live or was interrupted.</summary>
/// <param name="Schedule">The word as it was given (or the default), shown even when it is not one of the legal words.</param>
/// <param name="Problem">The one sentence that stops a backup with these settings (an unknown schedule word, a folder that overlaps the data), or null.</param>
/// <param name="Run"><c>none</c>, <c>live</c> (the lease is held) or <c>interrupted</c> (a <c>running</c> record and the lease free: the process is gone).</param>
internal sealed record BackupStatusAnswer(
    string Schedule,
    string? Problem,
    string Folder,
    string Home,
    bool HasSeries,
    string? SeriesId,
    bool Due,
    string DueReason,
    BackupSuccess? LastSuccess,
    BackupAttempt? LastAttempt,
    string Run,
    BackupRunning? Running)
{
    public string ToJson() => JsonSerializer.Serialize(this, ServerJsonContext.Default.BackupStatusAnswer);
}

/// <summary>
/// <c>--backup-status</c> (D13): LOCAL files only — the settings, <c>state.json</c>, <c>identity.json</c> and one non-blocking probe of the lease. It never opens the backup folder, so it
/// answers at once whatever the share is doing, and it makes nothing on disk. Exit 0 always for a request it understands, 65 for an argument it does not; never 64.
/// </summary>
internal static class BackupStatusMode
{
    public const string None = "none";

    public const string Live = "live";

    public const string Interrupted = "interrupted";

    public static int Run(IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock)
    {
        var parsed = BackupArgs.Parse(args);
        if (Rejected(parsed) is { } why)
        {
            note(why);

            return BackupMode.BadArgument;
        }

        output.WriteLine(Of(BackupSettings.Layered(parsed.Value.Env(env)), clock).ToJson());

        return BackupMode.Done;
    }

    /// <summary>The sentence that refuses the arguments, or null when they are only <c>--data-dir</c> and <c>--to</c>.</summary>
    private static string? Rejected(Outcome<BackupArgs> parsed) =>
        !parsed.Ok ? parsed.Why : HasOtherFlags(parsed.Value) ? "--backup-status takes only --data-dir and --to." : null;

    private static bool HasOtherFlags(BackupArgs given) => given.IfDue || given.Detach || given.IsSeriesPress || given.Worker;

    internal static BackupStatusAnswer Of(Func<string, string?> env, TimeProvider clock)
    {
        var word = ScheduleWord(env);
        var read = BackupSettings.Read(env);

        return read is BackupSettingsRead.Usable usable ? OfSettings(word, usable.Settings, clock) : Unusable(word, ((BackupSettingsRead.Refused)read).Refusal, env);
    }

    private static string ScheduleWord(Func<string, string?> env) =>
        env(BackupKeys.Schedule) is { } given && given.Trim().Length > 0 ? given.Trim() : BackupSchedules.DailyWord;

    private static BackupStatusAnswer Unusable(string word, BackupRefusal refusal, Func<string, string?> env) =>
        Shown(word, refusal.Sentence, new BackupSettings { DataDir = DataDirOf(env), Folder = env(BackupKeys.Directory)?.Trim() ?? string.Empty }, false, "settings");

    private static BackupStatusAnswer OfSettings(string word, BackupSettings settings, TimeProvider clock)
    {
        var state = settings.DataDir.Length > 0 ? BackupStateStore.ReadState(new BackupLayout(settings.DataDir)) : BackupState.Empty;
        var due = settings.RunsBackups ? BackupDue.Of(settings.Schedule, state.History, clock) : new BackupDueAnswer(false, settings.HasFolder ? "off" : BackupHomeGuard.NoFolder);

        return Shown(word, null, settings, due.Due, due.Reason);
    }

    private static BackupStatusAnswer Shown(string word, string? problem, BackupSettings settings, bool due, string dueReason)
    {
        var layout = new BackupLayout(settings.DataDir);
        var known = IsKnown(settings);
        var (state, identity) = known ? (BackupStateStore.ReadState(layout), BackupStateStore.ReadIdentity(layout)) : (BackupState.Empty, null);
        var series = IsSeries(identity, settings);

        return new BackupStatusAnswer(
            word,
            problem,
            settings.Folder,
            settings.Home,
            series,
            series ? identity!.Id : null,
            due,
            dueReason,
            state.LastSuccess,
            state.LastAttempt,
            RunOf(layout, state, known),
            state.Running);
    }

    private static bool IsKnown(BackupSettings settings) => settings.DataDir.Length > 0 && Directory.Exists(settings.DataDir);

    private static bool IsSeries(BackupIdentity? identity, BackupSettings settings) => identity is not null && settings.HasFolder && BackupHomeGuard.SamePath(identity.Home, settings.Home);

    /// <summary>One non-blocking probe of the lease says who is running; a <c>running</c> record nobody holds the lease for is a run whose process is gone.</summary>
    private static string RunOf(BackupLayout layout, BackupState state, bool known) =>
        !known ? None : BackupLease.IsHeld(layout) ? Live : state.Running is not null ? Interrupted : None;

    private static string DataDirOf(Func<string, string?> env)
    {
        try
        {
            return PanelSettings.DataDirectoryFor(env).Path;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }
}
