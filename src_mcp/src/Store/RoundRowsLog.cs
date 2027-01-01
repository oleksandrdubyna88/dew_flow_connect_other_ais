using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>
/// Which data folder an answer of <c>--log</c> was read from (issue #1256): there only with <c>--claude-folder</c> or <c>--given-folder</c>, so a caller tells a server that understood the flag from an older one that passed it over.
/// </summary>
/// <param name="Id">The start of the SHA-256 of the folder's real path: what the reads after this one are bound to.</param>
/// <param name="Client"><c>claude</c>, or <c>none</c> when Claude Code has no <c>coai</c> entry here (then the folder is the one a server without any entry would use) or was not asked about.</param>
/// <param name="NewestRound">When the newest round of the folder started, in UTC; absent when it has none.</param>
public sealed record LoggedStore(string Id, string DataDir, string Client, string? NewestRound = null);

/// <summary>One reviewer of a round, as the log page draws it.</summary>
public sealed record LoggedReviewer(string Provider, string Role, string Status, int Findings, double Seconds, string Note, string? Model, string? Effort);

/// <summary>What a row of the log page shows of a round besides its key and its counts.</summary>
public sealed record LoggedRow(
    string Subject,
    string Status,
    string Verdict,
    int Gating,
    string CompletedUtc,
    long TokensIn,
    long TokensOut,
    double? CostUsd,
    IReadOnlyList<LoggedReviewer> Reviewers);

/// <summary>
/// The whole row of each round of a page, for a window that cannot read the session files (issue #1256): they are on another side, or in a folder that is not the window's own. Two queries for the page, never one per round.
/// </summary>
public static class RoundRowsLog
{
    /// <summary>The rounds, each with its row, correlated by the round's own id (<see cref="PageIds.Of"/>).</summary>
    public static IReadOnlyList<LoggedRound> Attach(SqliteConnection db, IReadOnlyList<LoggedRound> rounds)
    {
        if (rounds.Count == 0)
        {
            return rounds;
        }

        long[] ids = [.. rounds.Select(PageIds.Of)];
        var rows = Rows(db, ids, Reviewers(db, ids));

        return [.. rounds.Select(round => round with { Row = rows.GetValueOrDefault(PageIds.Of(round)) })];
    }

    private static Dictionary<long, LoggedRow> Rows(SqliteConnection db, IReadOnlyCollection<long> ids, ILookup<long, LoggedReviewer> reviewers)
    {
        using var read = db.CreateCommand();
        read.CommandText = """
            SELECT id, subject, status, verdict, gating, completed_utc, tokens_in, tokens_out, cost_usd
            FROM rounds
            WHERE id IN (SELECT value FROM json_each($ids))
            """;
        PageIds.Bind(read, ids);
        using var row = read.ExecuteReader();
        var rows = new Dictionary<long, LoggedRow>();
        while (row.Read())
        {
            rows[row.GetInt64(0)] = new LoggedRow(
                row.GetString(1), row.GetString(2), row.GetString(3), row.GetInt32(4), row.GetString(5), row.GetInt64(6), row.GetInt64(7),
                row.IsDBNull(8) ? null : row.GetDouble(8), [.. reviewers[row.GetInt64(0)]]);
        }

        return rows;
    }

    private static ILookup<long, LoggedReviewer> Reviewers(SqliteConnection db, IReadOnlyCollection<long> ids)
    {
        // The model and the effort came with later schema steps; a file from before them answers neither.
        var model = RoundsQuery.HasColumn(db, "reviewers", "model") ? "model" : "''";
        var effort = RoundsQuery.HasColumn(db, "reviewers", "effort") ? "effort" : "''";
        using var read = db.CreateCommand();
        read.CommandText = $"""
            SELECT round_id, provider, role, status, findings, seconds, note, {model}, {effort}
            FROM reviewers
            WHERE round_id IN (SELECT value FROM json_each($ids))
            ORDER BY rowid
            """;
        PageIds.Bind(read, ids);
        using var row = read.ExecuteReader();
        var reviewers = new List<(long Round, LoggedReviewer One)>();
        while (row.Read())
        {
            reviewers.Add((row.GetInt64(0), new LoggedReviewer(
                row.GetString(1), row.GetString(2), row.GetString(3), row.GetInt32(4), row.GetDouble(5), row.GetString(6), Recorded(row.GetString(7)), Recorded(row.GetString(8)))));
        }

        return reviewers.ToLookup(each => each.Round, each => each.One);
    }

    private static string? Recorded(string value) => value is "" or "not recorded" ? null : value;
}
