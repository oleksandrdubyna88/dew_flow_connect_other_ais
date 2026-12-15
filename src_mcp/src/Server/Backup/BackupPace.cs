namespace CoaiMcp.Server;

/// <summary>
/// How often a serving process looks at whether a backup is due (D4 of <c>research/PLAN_data_folder_backup.md</c>): once, 2 to 3 minutes after the start is ready — the random minute keeps seven
/// sessions that start together from launching together — and then every 30 minutes while the server lives.
/// </summary>
/// <remarks>
/// <c>COAI_BACKUP_FIRST_CHECK_SECONDS</c> fixes the first delay (1 to 3600 seconds; zero or junk is the default) and <c>COAI_BACKUP_CHECK_SECONDS</c> the cadence (10 to 86400). A test uses them
/// to make a real server look a second after it is ready; read once per start, like <see cref="ServerPace"/>.
/// </remarks>
internal sealed record BackupPace(TimeSpan FirstCheck, TimeSpan Every)
{
    public const string FirstKey = "COAI_BACKUP_FIRST_CHECK_SECONDS";

    public const string EveryKey = "COAI_BACKUP_CHECK_SECONDS";

    /// <summary>The least of the first delay and the width of the random part added to it, in seconds: 2 minutes plus 0 to 60 seconds.</summary>
    private const int FirstFloorSeconds = 120;

    private const int JitterSeconds = 60;

    private const int LongestFirstSeconds = 3_600;

    private const int DefaultEverySeconds = 1_800;

    private const int ShortestEverySeconds = 10;

    private const int LongestEverySeconds = 86_400;

    /// <param name="jitterSeconds">The draw of the random part; called only when nothing fixes the delay.</param>
    public static BackupPace From(Func<string, string?> env, Func<int> jitterSeconds)
    {
        var fixedFirst = PanelSettings.IntVar(env, FirstKey, 0);
        var first = fixedFirst > 0 ? Math.Min(fixedFirst, LongestFirstSeconds) : FirstFloorSeconds + Math.Clamp(jitterSeconds(), 0, JitterSeconds);
        var every = Math.Clamp(PanelSettings.IntVar(env, EveryKey, DefaultEverySeconds), ShortestEverySeconds, LongestEverySeconds);

        return new BackupPace(TimeSpan.FromSeconds(first), TimeSpan.FromSeconds(every));
    }

    /// <summary>The pace of this process: the environment, and a draw from the shared random source.</summary>
    public static BackupPace Of(Func<string, string?> env) => From(env, () => Random.Shared.Next(0, JitterSeconds + 1));
}
