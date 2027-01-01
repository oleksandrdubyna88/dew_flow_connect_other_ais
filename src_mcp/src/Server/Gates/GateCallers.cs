using System.Text.Json;
using CoaiMcp.Server;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Server.Gates;

/// <summary>The conversation behind a gate file that was drawn before the file said it itself (issue #1254): the caller of its session's newest round that has one.</summary>
internal static class GateCallers
{
    private const string Newest = """
        SELECT session_id, caller FROM rounds WHERE id IN (
            SELECT MAX(id) FROM rounds WHERE caller <> '' AND session_id IN (SELECT value FROM json_each($ids)) GROUP BY session_id)
        """;

    /// <summary>The rows, each with its caller where the database knows one. A database that cannot answer leaves them as they are.</summary>
    public static IReadOnlyList<GateRow> Fill(string dataDir, IReadOnlyList<GateRow> rows)
    {
        var missing = rows.Where(row => row.Caller is null).Select(SessionOf).Distinct().ToList();
        if (missing.Count == 0)
        {
            return rows;
        }

        var known = Of(dataDir, missing);
        return known.Count == 0 ? rows : [.. rows.Select(row => row with { Caller = row.Caller ?? known.GetValueOrDefault(SessionOf(row)) })];
    }

    private static string SessionOf(GateRow row) => GateFiles.Parse(row.FileId)?.SessionId ?? string.Empty;

    private static Dictionary<string, string> Of(string dataDir, IReadOnlyList<string> sessions)
    {
        var callers = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var db = AuthorPeers.OpenReadOnly(dataDir);
            using var read = db?.CreateCommand();
            if (read is null)
            {
                return callers;
            }

            read.CommandText = Newest;
            read.Parameters.AddWithValue("$ids", "[" + string.Join(",", sessions.Select(id => "\"" + JsonEncodedText.Encode(id) + "\"")) + "]");
            using var found = read.ExecuteReader();
            while (found.Read())
            {
                callers[found.GetString(0)] = found.GetString(1);
            }
        }
        catch (SqliteException)
        {
            // An older or a busy database: the files are listed all the same, without a caller.
        }

        return callers;
    }
}
