using CoaiMcp.Core.Rounds;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>How often one stop of the map of the gates was used (issue #1274).</summary>
/// <param name="Key">A <see cref="Stage"/> by name, <c>cons</c> or <c>consask</c>.</param>
/// <param name="Unit">What is counted: <c>round</c>, <c>call</c> (several models asked at once are one) or <c>question</c>.</param>
/// <param name="Count">How many ran in the window; ABSENT when this database has no table for them, which is not a nought.</param>
/// <param name="Skipped">The rows of the window that say <c>skipped</c>: nobody was asked, so they are not in <paramref name="Count"/>.</param>
/// <param name="LastUtc">When the last one started, of ALL time; absent when there is none.</param>
public sealed record StopCount(string Key, string Unit, int? Count, int? Skipped, string? LastUtc);

/// <summary>The answer of <c>--gate-counts</c>.</summary>
/// <param name="Store">The folder that was read: there only with <c>--claude-folder</c> or <c>--given-folder</c>.</param>
public sealed record GateCountsAnswer(string FromUtc, string ToUtc, LoggedStore? Store, IReadOnlyList<StopCount> Stops);

/// <summary>Counts the rounds, the consultations and the questions of the trailing thirty days, from <c>coai.db</c> alone and read-only.</summary>
internal static class GateCounts
{
    internal static readonly TimeSpan Window = TimeSpan.FromDays(30);

    internal const string Consult = "cons";
    internal const string Question = "consask";

    /// <summary>One table's count. <c>$from</c> is in the window and <c>$to</c> is not.</summary>
    private sealed record Source(string Table, string Sql);

    private static readonly Source Rounds = new("rounds",
        """
        SELECT COUNT(CASE WHEN verdict <> $skipped AND started_utc >= $from AND started_utc < $to THEN 1 END),
               COUNT(CASE WHEN verdict =  $skipped AND started_utc >= $from AND started_utc < $to THEN 1 END),
               MAX(CASE WHEN verdict <> $skipped THEN started_utc END)
        FROM rounds WHERE stage = $stage
        """);

    // The models of one call are rows of their own, written with one caller and one start.
    private static readonly Source Consultations = new("consultations",
        """
        SELECT COUNT(DISTINCT CASE WHEN started_utc >= $from AND started_utc < $to THEN caller || ' ' || started_utc END), 0, MAX(started_utc)
        FROM consultations
        """);

    private static readonly Source Questions = new("question_consults",
        "SELECT COUNT(CASE WHEN started_utc >= $from AND started_utc < $to THEN 1 END), 0, MAX(started_utc) FROM question_consults");

    /// <summary>The stops that can be counted, each with its unit and its table.</summary>
    private static readonly (string Key, string Unit, Source Source)[] Counted =
    [
        .. Stages.All.Where(stage => stage.Stage != Stage.Done).Select(stage => (stage.Stage.ToString(), "round", Rounds)),
        (Consult, "call", Consultations),
        (Question, "question", Questions),
    ];

    /// <summary>A database that is not there is noughts: nothing ran on this machine yet. It is never made here.</summary>
    internal static GateCountsAnswer Read(string dataDir, LoggedStore? store, DateTime nowUtc)
    {
        var (from, to) = (RoundCounts.Stamp(nowUtc - Window), RoundCounts.Stamp(nowUtc));
        var file = Path.Combine(dataDir, RoundsDb.FileName);
        if (!File.Exists(file))
        {
            return new(from, to, store, [.. Counted.Select(one => new StopCount(one.Key, one.Unit, 0, 0, null))]);
        }

        using var db = RoundCounts.OpenReadOnly(file);

        return new(from, to, store, [.. Counted.Select(one => Of(db, one, from, to))]);
    }

    private static StopCount Of(SqliteConnection db, (string Key, string Unit, Source Source) stop, string from, string to)
    {
        if (!RoundsQuery.HasColumn(db, stop.Source.Table, "started_utc"))
        {
            return new(stop.Key, stop.Unit, null, null, null);
        }

        using var ask = db.CreateCommand();
        ask.CommandText = stop.Source.Sql;
        foreach (var (name, value) in new[] { ("$from", from), ("$to", to), ("$stage", stop.Key), ("$skipped", Server.RoundRecord.Skipped) })
        {
            ask.Parameters.AddWithValue(name, value);
        }

        using var row = ask.ExecuteReader();
        row.Read();

        return new(stop.Key, stop.Unit, row.GetInt32(0), row.GetInt32(1), LastOf(row));
    }

    private static string? LastOf(SqliteDataReader row) =>
        row.IsDBNull(2) || row.GetString(2).Length == 0 ? null : row.GetString(2);
}
