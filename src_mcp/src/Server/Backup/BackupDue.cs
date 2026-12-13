namespace CoaiMcp.Server;

/// <summary>What the state file says about the past: when the last successful backup STARTED, and when the newest attempt failed.</summary>
/// <param name="LastSuccessStartUtc">The start of the last successful backup; absent when there was none.</param>
/// <param name="LastFailureUtc">When the newest attempt failed — set only when that attempt is newer than the last success; absent otherwise.</param>
public sealed record BackupHistory(DateTimeOffset? LastSuccessStartUtc, DateTimeOffset? LastFailureUtc)
{
    public static BackupHistory Nothing { get; } = new(null, null);
}

/// <summary>Whether a backup is due, and the one word that says why.</summary>
public readonly record struct BackupDueAnswer(bool Due, string Reason);

/// <summary>
/// The due rule (D4 of <c>research/PLAN_data_folder_backup.md</c>): ONE pure function over the schedule, the history and a clock. It reads no file and asks no disk;
/// the caller reads the state file and passes what it says.
/// </summary>
/// <remarks>
/// <para><b>The backup day</b> is the local calendar date of the moment, minus five hours ON THE WALL CLOCK: 04:59 belongs to the day before, 05:00 to its own
/// day, midnight to the day before. The wall clock, so that on the two days a year the clock changes the day still begins at 05:00 on the clock a person reads;
/// counting real hours would move it by one.</para>
/// <para><b>Twelve hours</b> are real elapsed time, across a clock change.</para>
/// <para><b>A clock set back.</b> A last success, or a failure, that is AFTER now cannot be true: the clock was set back since. It is not trusted — a success
/// like that would otherwise hold every backup until the old date came round again — so it counts as no success (<c>clock-set-back</c>), and a failure like it as none.</para>
/// </remarks>
public static class BackupDue
{
    /// <summary>The first moment of the backup day, as hours before midnight: the day begins at 05:00.</summary>
    private const int DayBeginsAtHour = 5;

    /// <summary>After a failed attempt nothing is due for this long.</summary>
    public static readonly TimeSpan AfterFailure = TimeSpan.FromHours(1);

    /// <summary>For <see cref="BackupSchedule.Every12Hours"/>.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(12);

    public static BackupDueAnswer Of(BackupSchedule schedule, BackupHistory history, TimeProvider clock)
    {
        var now = clock.GetUtcNow();

        return NotAtAll(schedule, history, now) ?? Scheduled(schedule, history.LastSuccessStartUtc, now, clock.LocalTimeZone);
    }

    private static BackupDueAnswer? NotAtAll(BackupSchedule schedule, BackupHistory history, DateTimeOffset now) =>
        schedule == BackupSchedule.Off ? new BackupDueAnswer(false, "schedule-off")
        : FailedRecently(history, now) ? new BackupDueAnswer(false, "failed-recently")
        : null;

    private static bool FailedRecently(BackupHistory history, DateTimeOffset now) =>
        history.LastFailureUtc is { } failed && failed <= now && now - failed < AfterFailure;

    private static BackupDueAnswer Scheduled(BackupSchedule schedule, DateTimeOffset? lastStart, DateTimeOffset now, TimeZoneInfo zone) =>
        lastStart is not { } started ? new BackupDueAnswer(true, "no-backup-yet") : Since(schedule, started, now, zone);

    private static BackupDueAnswer Since(BackupSchedule schedule, DateTimeOffset started, DateTimeOffset now, TimeZoneInfo zone) =>
        started > now ? new BackupDueAnswer(true, "clock-set-back")
        : schedule == BackupSchedule.Daily ? DailyAnswer(started, now, zone)
        : EveryTwelveHoursAnswer(started, now);

    /// <summary>The local calendar date of the moment, five hours earlier on the wall clock, in <paramref name="zone"/>.</summary>
    public static DateOnly BackupDayOf(DateTimeOffset moment, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime.AddHours(-DayBeginsAtHour));

    private static BackupDueAnswer DailyAnswer(DateTimeOffset started, DateTimeOffset now, TimeZoneInfo zone) =>
        BackupDayOf(now, zone) > BackupDayOf(started, zone)
            ? new BackupDueAnswer(true, "new-backup-day")
            : new BackupDueAnswer(false, "already-this-backup-day");

    private static BackupDueAnswer EveryTwelveHoursAnswer(DateTimeOffset started, DateTimeOffset now) =>
        now - started >= Interval
            ? new BackupDueAnswer(true, "twelve-hours-passed")
            : new BackupDueAnswer(false, "less-than-twelve-hours");
}
