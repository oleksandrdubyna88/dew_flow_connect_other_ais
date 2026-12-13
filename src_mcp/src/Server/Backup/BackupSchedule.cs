using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>When a backup is due (D2 of <c>research/PLAN_data_folder_backup.md</c>).</summary>
public enum BackupSchedule
{
    /// <summary>No scheduled backup.</summary>
    Off,

    /// <summary>The first check of each backup day (<see cref="BackupDue.BackupDayOf"/>), which begins at 05:00 local time.</summary>
    Daily,

    /// <summary>Twelve hours after the last successful backup started.</summary>
    Every12Hours,
}

/// <summary>The three words a person may give <c>COAI_BACKUP_SCHEDULE</c>, and the one road from a word to a <see cref="BackupSchedule"/>.</summary>
public static class BackupSchedules
{
    public const string OffWord = "off";
    public const string DailyWord = "daily";
    public const string Every12HoursWord = "every12h";

    /// <summary>The legal words, in the order a sentence lists them.</summary>
    public static IReadOnlyList<string> LegalWords { get; } = [OffWord, DailyWord, Every12HoursWord];

    /// <summary>The schedule a word names, without regard to case or the spaces round it. An unknown word is a refusal that lists the legal ones — never <see cref="BackupSchedule.Daily"/>.</summary>
    public static Outcome<BackupSchedule> Parse(string word) =>
        word.Trim().ToLowerInvariant() switch
        {
            OffWord => Outcome<BackupSchedule>.Of(BackupSchedule.Off),
            DailyWord => Outcome<BackupSchedule>.Of(BackupSchedule.Daily),
            Every12HoursWord => Outcome<BackupSchedule>.Of(BackupSchedule.Every12Hours),
            _ => Outcome<BackupSchedule>.Refuse($"COAI_BACKUP_SCHEDULE='{word.Trim()}' is not a backup schedule. Use one of: {string.Join(", ", LegalWords)}."),
        };
}
