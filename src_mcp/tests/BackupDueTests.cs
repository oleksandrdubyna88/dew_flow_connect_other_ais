using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S1.T1 of <c>research/PLAN_data_folder_backup.md</c> — the due rule of D4, as a table. It is one pure function over the schedule, the history and a clock, so
/// every row is a moment typed in local time of a zone the test builds: the rule is about the person's calendar, and a machine in another zone must not change a row.
/// </summary>
public sealed class BackupDueTests
{
    /// <summary>Kyiv's shape, built by hand so the table holds on a machine without that zone: UTC+2, +1 from the last Sunday of March 03:00 to the last Sunday of October 04:00.</summary>
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone(
        "backup-test-zone", TimeSpan.FromHours(2), "backup-test-zone", "backup-test-zone", "backup-test-zone-summer",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 3, 5, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 4, 0, 0), 10, 5, DayOfWeek.Sunday)),
        ]);

    private sealed class ZonedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();

        public override TimeZoneInfo LocalTimeZone => Zone;
    }

    /// <summary>A moment as a person on that wall clock reads it. The offset is the zone's own, so a winter and a summer moment differ in UTC.</summary>
    private static DateTimeOffset At(int year, int month, int day, int hour, int minute, int second = 0)
    {
        var wall = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);

        return new DateTimeOffset(wall, Zone.GetUtcOffset(wall));
    }

    private static BackupDueAnswer Ask(BackupSchedule schedule, DateTimeOffset now, DateTimeOffset? lastSuccess = null, DateTimeOffset? lastFailure = null) =>
        BackupDue.Of(schedule, new BackupHistory(lastSuccess, lastFailure), new ZonedClock(now));

    [Fact]
    public void Daily_AtFiveOhOneAfterAnEveningBackup_IsDue()
    {
        var answer = Ask(BackupSchedule.Daily, At(2026, 12, 11, 5, 1), lastSuccess: At(2026, 12, 10, 23, 0));

        answer.Due.Should().BeTrue();
        answer.Reason.Should().Be("new-backup-day");
    }

    // ---------- the clock goes wrong ----------

    [Fact]
    public void ABackupThatStartedAfterNow_MeansTheClockWasSetBack_AndIsNotTrusted()
    {
        var future = At(2026, 12, 20, 8, 0);

        var daily = Ask(BackupSchedule.Daily, At(2026, 12, 11, 8, 0), lastSuccess: future);
        var every12h = Ask(BackupSchedule.Every12Hours, At(2026, 12, 11, 8, 0), lastSuccess: future);

        daily.Due.Should().BeTrue("a clock set back must not hold every backup until the old date comes round again");
        daily.Reason.Should().Be("clock-set-back");
        every12h.Due.Should().BeTrue();
        every12h.Reason.Should().Be("clock-set-back");
    }
}
