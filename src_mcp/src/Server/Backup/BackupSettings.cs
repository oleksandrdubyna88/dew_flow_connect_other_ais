using System.Globalization;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>Why a backup setting was refused: a word that never changes, and the sentence a person reads.</summary>
public sealed record BackupRefusal(string Reason, string Sentence);

/// <summary>The keys, spelled once.</summary>
public static class BackupKeys
{
    public const string Schedule = "COAI_BACKUP_SCHEDULE";
    public const string Directory = "COAI_BACKUP_DIR";
    public const string MaxKbps = "COAI_BACKUP_MAX_KBPS";
}

/// <summary>
/// The backup settings, read from the layered settings — the environment a server is started with, which
/// the extension's settings file becomes. <b>Nothing here asks the disk</b>: the folder is often a network share, and a check of one can hang. What the
/// disk says is the business of the last backup attempt.
/// </summary>
public sealed record BackupSettings
{
    /// <summary>The largest speed cap: 10 GB a second is no cap in practice, and a larger number is a typo.</summary>
    public const int MaxKbpsLimit = 10_000_000;

    public BackupSchedule Schedule { get; init; } = BackupSchedule.Daily;

    /// <summary>The folder a person named, as a full path with no trailing separator; empty when there is none.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>The speed cap in kilobytes (1024 bytes) a second; zero is no cap.</summary>
    public int MaxKbps { get; init; }

    /// <summary>This side's data folder (<see cref="PanelSettings.DataDirectoryFor"/>).</summary>
    public string DataDir { get; init; } = string.Empty;

    /// <summary>The name of this installation's home: the data side, or <see cref="BackupHome.DefaultName"/>.</summary>
    public string Name { get; init; } = BackupHome.DefaultName;

    /// <summary>The home path inside <see cref="Folder"/>; empty when there is no folder.</summary>
    public string Home { get; init; } = string.Empty;

    public bool HasFolder => Folder.Length > 0;

    /// <summary>With no folder nothing is backed up, whatever the schedule says.</summary>
    public bool RunsBackups => Schedule != BackupSchedule.Off && HasFolder;

    /// <summary>
    /// What every road of a backup reads its settings through: the environment over the settings file of the data folder, which is where a person's choice in the extension is written.
    /// The file is read each time, so a folder chosen now is used by the next look; it is never written.
    /// </summary>
    internal static Func<string, string?> Layered(Func<string, string?> env)
    {
        try
        {
            return Roles.RolesMode.Layered(env);
        }
        catch (InvalidOperationException)
        {
            // A data side that is refused names no file; Read says so in its own sentence.
            return env;
        }
    }

    /// <summary>The settings, or the one refusal that stops a backup. The schedule word is checked first: an unknown word runs no backup.</summary>
    public static BackupSettingsRead Read(Func<string, string?> env)
    {
        var schedule = BackupSchedules.Parse(ScheduleWord(env));
        if (!schedule.Ok)
        {
            return BackupSettingsRead.Refuse("unknown-schedule", schedule.Why);
        }

        var speed = SpeedOf(SpeedWord(env));

        return speed.Ok ? Resolved(env, schedule.Value, speed.Value) : BackupSettingsRead.Refuse("bad-speed-cap", speed.Why);
    }

    private static string SpeedWord(Func<string, string?> env) => env(BackupKeys.MaxKbps)?.Trim() ?? string.Empty;

    private static string ScheduleWord(Func<string, string?> env) => env(BackupKeys.Schedule) is { } word && word.Trim().Length > 0 ? word : BackupSchedules.DailyWord;

    private static BackupSettingsRead Resolved(Func<string, string?> env, BackupSchedule schedule, int maxKbps)
    {
        try
        {
            var side = PanelSettings.DataSide(env);
            var settings = new BackupSettings
            {
                Schedule = schedule,
                MaxKbps = maxKbps,
                DataDir = PanelSettings.DataDirectoryFor(env).Path,
                Name = BackupHome.NameOf(side),
            };

            return WithOptionalFolder(settings, env(BackupKeys.Directory)?.Trim() ?? string.Empty, side);
        }
        catch (InvalidOperationException e)
        {
            // The data side is refused by the one rule that resolves the data folder; its sentence is the answer.
            return BackupSettingsRead.Refuse("bad-data-side", e.Message);
        }
    }

    private static BackupSettingsRead WithOptionalFolder(BackupSettings settings, string named, string side) =>
        named.Length > 0 ? WithFolder(settings, named, side) : BackupSettingsRead.Of(settings);

    private static Outcome<int> SpeedOf(string text) =>
        text.Length == 0
            ? Outcome<int>.Of(0)
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var kbps) && kbps <= MaxKbpsLimit
                ? Outcome<int>.Of(kbps)
                : Outcome<int>.Refuse($"{BackupKeys.MaxKbps}='{text}' is not a speed. Use a whole number of kilobytes a second from 0 (no cap) to {MaxKbpsLimit}.");

    private static BackupSettingsRead WithFolder(BackupSettings settings, string named, string side)
    {
        if (!Path.IsPathFullyQualified(named))
        {
            return BackupSettingsRead.Refuse("folder-not-absolute", $"{BackupKeys.Directory}='{named}' is not a full path. Name the backup folder by its whole path.");
        }

        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(named));

        return Overlaps(folder, settings.DataDir, CaseInsensitivePlatform)
            ? BackupSettingsRead.Refuse("folder-overlaps-data", $"The backup folder {folder} is the data folder {settings.DataDir}, is inside it, or holds it. Name a folder that is somewhere else, on another disk if you can.")
            : BackupSettingsRead.Of(settings with { Folder = folder, Home = BackupHome.Of(folder, side).Location });
    }

    /// <summary>Windows and macOS file systems do not tell <c>Data</c> from <c>data</c> by default; a refusal of too much is safer than a miss.</summary>
    internal static bool CaseInsensitivePlatform => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    /// <summary>
    /// Whether the two folders are the same, one is inside the other, or one holds the other — on the SPELLED paths, normalised, with no disk asked.
    /// <c>/data-backup</c> is not inside <c>/data</c>: the comparison is by whole path parts.
    /// </summary>
    public static bool Overlaps(string folder, string dataDir, bool ignoreCase)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var a = WithSeparator(folder);
        var b = WithSeparator(dataDir);

        return a.StartsWith(b, comparison) || b.StartsWith(a, comparison);
    }

    private static string WithSeparator(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
}

/// <summary>The answer of <see cref="BackupSettings.Read"/>: usable settings, or the refusal.</summary>
public abstract record BackupSettingsRead
{
    private BackupSettingsRead()
    {
    }

    public sealed record Usable(BackupSettings Settings) : BackupSettingsRead;

    public sealed record Refused(BackupRefusal Refusal) : BackupSettingsRead;

    public static BackupSettingsRead Of(BackupSettings settings) => new Usable(settings);

    public static BackupSettingsRead Refuse(string reason, string sentence) => new Refused(new BackupRefusal(reason, sentence));
}
