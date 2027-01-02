using CoaiMcp.Core.Rounds;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>How often one stop of the map of the gates was used (issue #1274).</summary>
/// <param name="Key">A <see cref="Stage"/> by name, <c>ManualTests</c>, <c>cons</c> or <c>consask</c>.</param>
/// <param name="Unit">What is counted: <c>round</c>, <c>call</c> (several models asked at once are one) or <c>question</c>.</param>
/// <param name="Count">How many ran in the window; ABSENT when this database has no table for them, or one without their start: that is not a nought.</param>
/// <param name="Skipped">The rows of the window that say <c>skipped</c>: nobody was asked, so they are not in <paramref name="Count"/>.</param>
/// <param name="LastUtc">When the last one started, of ALL time; absent when there is none.</param>
public sealed record StopCount(string Key, string Unit, int? Count, int? Skipped, string? LastUtc);

/// <summary>The answer of <c>--gate-counts</c>.</summary>
/// <param name="Store">The folder that was read: there only with <c>--claude-folder</c> or <c>--given-folder</c>.</param>
public sealed record GateCountsAnswer(string FromUtc, string ToUtc, LoggedStore? Store, IReadOnlyList<StopCount> Stops);

/// <summary>Counts the rounds, the manual tests, the consultations and the questions of the trailing thirty days, from <c>coai.db</c> alone and read-only.</summary>
internal static class GateCounts
{
    internal static readonly TimeSpan Window = TimeSpan.FromDays(30);

    internal const string Manual = "ManualTests";
    internal const string Consult = "cons";
    internal const string Question = "consask";

    /// <summary>One table, read once: a row per stop with its count, its skips and its last start. <c>$from</c> is in the window and <c>$to</c> is not.</summary>
    private sealed record Source(string Table, string Unit, IReadOnlyList<string> Keys, string Sql, string Started = "started_utc");

    private static readonly Source[] Sources =
    [
        new("rounds", "round", [.. Stages.All.Where(stage => stage.Stage != Stage.Done).Select(stage => stage.Stage.ToString())],
            """
            SELECT stage,
                   COUNT(CASE WHEN verdict <> $skipped AND started_utc >= $from AND started_utc < $to THEN 1 END),
                   COUNT(CASE WHEN verdict =  $skipped AND started_utc >= $from AND started_utc < $to THEN 1 END),
                   MAX(CASE WHEN verdict <> $skipped THEN started_utc END)
            FROM rounds GROUP BY stage
            """),
        // A round that took the place of another was shown as well. Nobody decides to skip a round: only its tests can be skipped.
        new("manual_rounds", "round", [Manual],
            "SELECT 'ManualTests', COUNT(CASE WHEN shown_utc >= $from AND shown_utc < $to THEN 1 END), 0, MAX(shown_utc) FROM manual_rounds", "shown_utc"),
        // The models of one call are rows of their own, written with one caller and one start.
        new("consultations", "call", [Consult],
            """
            SELECT 'cons', COUNT(DISTINCT CASE WHEN started_utc >= $from AND started_utc < $to THEN caller || ' ' || started_utc END), 0, MAX(started_utc)
            FROM consultations
            """),
        new("question_consults", "question", [Question],
            "SELECT 'consask', COUNT(CASE WHEN started_utc >= $from AND started_utc < $to THEN 1 END), 0, MAX(started_utc) FROM question_consults"),
    ];

    /// <summary>A database that is not there is noughts: nothing ran on this machine yet. It is never made here.</summary>
    internal static GateCountsAnswer Read(string dataDir, LoggedStore? store, DateTime nowUtc)
    {
        var (from, to) = (RoundCounts.Stamp(nowUtc - Window), RoundCounts.Stamp(nowUtc));
        var file = Path.Combine(dataDir, RoundsDb.FileName);
        if (!IsThere(file))
        {
            return new(from, to, store, [.. Sources.SelectMany(source => source.Keys.Select(key => NoneOf(source, key)))]);
        }

        using var db = RoundCounts.OpenReadOnly(file);

        return new(from, to, store, [.. Sources.SelectMany(source => Of(db, source, from, to))]);
    }

    /// <summary><c>File.Exists</c> also says no to a file that this process may not look at, which would read as noughts.</summary>
    private static bool IsThere(string file)
    {
        try
        {
            File.GetAttributes(file);

            return true;
        }
        catch (Exception absent) when (absent is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static StopCount NoneOf(Source source, string key) => new(key, source.Unit, 0, 0, null);

    private static IEnumerable<StopCount> Of(SqliteConnection db, Source source, string from, string to)
    {
        if (!RoundsQuery.HasColumn(db, source.Table, source.Started))
        {
            return source.Keys.Select(key => new StopCount(key, source.Unit, null, null, null));
        }

        var found = Found(db, source, from, to);

        return source.Keys.Select(key => found.GetValueOrDefault(key) ?? NoneOf(source, key));
    }

    private static Dictionary<string, StopCount> Found(SqliteConnection db, Source source, string from, string to)
    {
        using var ask = db.CreateCommand();
        ask.CommandText = source.Sql;
        foreach (var (name, value) in new[] { ("$from", from), ("$to", to), ("$skipped", Server.RoundRecord.Skipped) })
        {
            ask.Parameters.AddWithValue(name, value);
        }

        var found = new Dictionary<string, StopCount>(StringComparer.Ordinal);
        using var rows = ask.ExecuteReader();
        while (rows.Read())
        {
            found[rows.GetString(0)] = new(rows.GetString(0), source.Unit, rows.GetInt32(1), rows.GetInt32(2), LastOf(rows));
        }

        return found;
    }

    private static string? LastOf(SqliteDataReader row) =>
        row.IsDBNull(3) || row.GetString(3).Length == 0 ? null : row.GetString(3);
}
