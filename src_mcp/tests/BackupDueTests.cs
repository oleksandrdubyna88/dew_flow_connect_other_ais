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

    // ---------- the backup day ----------

    [Theory]
    [InlineData(4, 59, 10)]
    [InlineData(5, 0, 11)]
    [InlineData(5, 1, 11)]
    [InlineData(23, 59, 11)]
    public void TheBackupDayBeginsAtFiveInTheMorning_OnTheWallClock(int hour, int minute, int expectedDay)
    {
        var moment = At(2026, 12, 11, hour, minute);

        BackupDue.BackupDayOf(moment, Zone).Should().Be(new DateOnly(2026, 12, expectedDay));
    }

    [Fact]
    public void MidnightStillBelongsToTheDayBefore()
    {
        BackupDue.BackupDayOf(At(2026, 12, 11, 0, 0), Zone).Should().Be(new DateOnly(2026, 12, 10));
    }

    [Fact]
    public void TheBackupDayIsTheDayOfTheZoneGiven_NotOfTheOffsetTheMomentCarries()
    {
        var sameInstantInUtc = At(2026, 12, 11, 5, 1).ToUniversalTime();

        BackupDue.BackupDayOf(sameInstantInUtc, Zone).Should().Be(new DateOnly(2026, 12, 11));
    }

    // ---------- daily ----------

    [Fact]
    public void Daily_NoBackupYet_IsDue()
    {
        var answer = Ask(BackupSchedule.Daily, At(2026, 12, 11, 8, 0));

        answer.Due.Should().BeTrue();
        answer.Reason.Should().Be("no-backup-yet");
    }

    [Fact]
    public void Daily_AtFiveOhOneAfterAnEveningBackup_IsDue()
    {
        var answer = Ask(BackupSchedule.Daily, At(2026, 12, 11, 5, 1), lastSuccess: At(2026, 12, 10, 23, 0));

        answer.Due.Should().BeTrue();
        answer.Reason.Should().Be("new-backup-day");
    }

    [Fact]
    public void Daily_AtFourFiftyNineAfterAnEveningBackup_IsNotDueYet()
    {
        var answer = Ask(BackupSchedule.Daily, At(2026, 12, 11, 4, 59), lastSuccess: At(2026, 12, 10, 23, 0));

        answer.Due.Should().BeFalse();
        answer.Reason.Should().Be("already-this-backup-day");
    }

    [Fact]
    public void Daily_ABackupThatStartedAtFourInTheMorningBelongsToTheDayBefore_SoFiveOhOneIsDue()
    {
        Ask(BackupSchedule.Daily, At(2026, 12, 11, 5, 1), lastSuccess: At(2026, 12, 11, 4, 0)).Due.Should().BeTrue();
    }

    [Fact]
    public void Daily_ABackupAfterFiveBlocksTheRestOfTheBackupDay_UntilTheNextFive()
    {
        var started = At(2026, 12, 11, 5, 30);

        Ask(BackupSchedule.Daily, At(2026, 12, 11, 23, 0), lastSuccess: started).Due.Should().BeFalse();
        Ask(BackupSchedule.Daily, At(2026, 12, 12, 4, 59), lastSuccess: started).Due.Should().BeFalse();
        Ask(BackupSchedule.Daily, At(2026, 12, 12, 5, 0), lastSuccess: started).Due.Should().BeTrue();
    }

    [Fact]
    public void Daily_ASevenDayGapIsDue_NotOnlyTheNextDay()
    {
        Ask(BackupSchedule.Daily, At(2026, 12, 11, 9, 0), lastSuccess: At(2026, 12, 4, 9, 0)).Due.Should().BeTrue();
    }

    // ---------- every 12 hours ----------

    [Fact]
    public void Every12h_NoBackupYet_IsDue()
    {
        var answer = Ask(BackupSchedule.Every12Hours, At(2026, 12, 11, 8, 0));

        answer.Due.Should().BeTrue();
        answer.Reason.Should().Be("no-backup-yet");
    }

    [Fact]
    public void Every12h_TheEdgeIsExactlyTwelveHoursSinceTheStart()
    {
        var started = At(2026, 12, 11, 1, 0, 0);

        Ask(BackupSchedule.Every12Hours, started.AddHours(12).AddSeconds(-1), lastSuccess: started).Due.Should().BeFalse("one second short");
        var atTheEdge = Ask(BackupSchedule.Every12Hours, started.AddHours(12), lastSuccess: started);

        atTheEdge.Due.Should().BeTrue("exactly twelve hours is 'twelve hours ago or more'");
        atTheEdge.Reason.Should().Be("twelve-hours-passed");
    }

    [Fact]
    public void Every12h_DoesNotCareWhichBackupDayItIs()
    {
        var started = At(2026, 12, 11, 4, 0);

        Ask(BackupSchedule.Every12Hours, At(2026, 12, 11, 5, 1), lastSuccess: started).Due.Should().BeFalse("a new backup day started, but twelve hours did not pass");
    }

    // ---------- off, and a failure ----------

    [Fact]
    public void Off_IsNeverDue_WhateverTheHistory()
    {
        const BackupSchedule schedule = BackupSchedule.Off;
        var answer = Ask(schedule, At(2026, 12, 11, 8, 0), lastSuccess: At(2026, 11, 1, 8, 0));

        answer.Due.Should().BeFalse();
        answer.Reason.Should().Be("schedule-off");
        Ask(schedule, At(2026, 12, 11, 8, 0)).Due.Should().BeFalse("not even with no backup at all");
    }

    [Theory]
    [InlineData(BackupSchedule.Daily)]
    [InlineData(BackupSchedule.Every12Hours)]
    public void AfterAFailedAttempt_NothingIsDueForAnHour_EvenWithNoBackupAtAll(BackupSchedule schedule)
    {
        var failed = At(2026, 12, 11, 8, 0);

        var justBefore = Ask(schedule, failed.AddMinutes(59).AddSeconds(59), lastFailure: failed);

        justBefore.Due.Should().BeFalse();
        justBefore.Reason.Should().Be("failed-recently");
        Ask(schedule, failed.AddHours(1), lastFailure: failed).Due.Should().BeTrue("an hour after the failure the schedule decides again");
    }

    [Fact]
    public void TheHourAfterAFailureHoldsBackAnOverdueBackupToo()
    {
        var failed = At(2026, 12, 11, 8, 0);

        Ask(BackupSchedule.Daily, failed.AddMinutes(10), lastSuccess: At(2026, 12, 1, 8, 0), lastFailure: failed).Due.Should().BeFalse();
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

    [Fact]
    public void AFailureThatIsAfterNow_IsIgnored_ForTheSameReason()
    {
        var answer = Ask(BackupSchedule.Daily, At(2026, 12, 11, 8, 0), lastFailure: At(2026, 12, 20, 8, 0));

        answer.Due.Should().BeTrue();
        answer.Reason.Should().Be("no-backup-yet");
    }

    // ---------- the day a clock change happens ----------

    [Fact]
    public void OnTheDayTheClockJumpsForward_TheBackupDayStillBeginsAtFiveOnTheWall()
    {
        // 2026-03-29: 03:00 becomes 04:00, so the night is one hour shorter. 05:00 on the wall is four hours of the day, not five.
        var yesterday = At(2026, 3, 28, 6, 0);

        Ask(BackupSchedule.Daily, At(2026, 3, 29, 4, 59), lastSuccess: yesterday).Due.Should().BeFalse();
        Ask(BackupSchedule.Daily, At(2026, 3, 29, 5, 0), lastSuccess: yesterday).Due.Should().BeTrue();
    }

    [Fact]
    public void OnTheDayTheClockFallsBack_TheBackupDayStillBeginsAtFiveOnTheWall()
    {
        // 2026-10-25: 04:00 becomes 03:00, so the night is one hour longer.
        var yesterday = At(2026, 10, 24, 6, 0);

        Ask(BackupSchedule.Daily, At(2026, 10, 25, 4, 59), lastSuccess: yesterday).Due.Should().BeFalse();
        Ask(BackupSchedule.Daily, At(2026, 10, 25, 5, 0), lastSuccess: yesterday).Due.Should().BeTrue();
    }

    [Fact]
    public void TheTwelveHourEdgeCountsRealHours_AcrossAClockChange()
    {
        // Started at 00:30 on the day the clock falls back (UTC+3 then); twelve real hours later the wall says 11:30 (UTC+2): eleven wall-clock hours.
        var started = At(2026, 10, 25, 0, 30);

        Ask(BackupSchedule.Every12Hours, started.AddHours(12).AddSeconds(-1), lastSuccess: started).Due.Should().BeFalse();
        Ask(BackupSchedule.Every12Hours, started.AddHours(12), lastSuccess: started).Due.Should().BeTrue();
        started.AddHours(12).ToUniversalTime().Should().Be(new DateTimeOffset(2026, 10, 25, 9, 30, 0, TimeSpan.Zero), "the table row means what it says: 09:30 UTC");
    }
}
