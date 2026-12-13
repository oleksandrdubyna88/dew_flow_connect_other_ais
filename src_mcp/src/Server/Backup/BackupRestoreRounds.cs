using CoaiMcp.Store;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Server;

/// <summary>What the pass of D8 did: the rounds it wrote, and a sentence when it could not do all it wanted (<paramref name="Failed"/> then).</summary>
internal sealed record BackupRoundsRepair(int Written, string Note, bool Failed = false);

/// <summary>
/// The pass of D8 (E3.S1.T5 of <c>research/PLAN_data_folder_backup.md</c>): a backup takes the snapshot of the database FIRST and copies the session files after it, so a restored session file can
/// hold a round the restored database never heard of, and <c>--log</c> would not list it. A start repairs that direction for consultations only; for review rounds nothing did, and the
/// restore's start scenario showed it. After the files are placed and before the folder is put in place, every settled round of every restored session file that the database lacks is
/// written with the server's own projection (<see cref="RoundsDb.RecordRound"/>), the same call the engine makes when a round ends. A round the database has is never touched.
/// </summary>
/// <remarks>
/// What a session file cannot give is not invented: the findings of a round are the file's <c>Pending</c> list for the session's last round and none for an earlier one, and the
/// round's cost, reviewers and size are the record's own, and the caller is the checkout (the identity of the AI that ran the round is not in the file). A file that is no session is passed
/// over — it is never a reason to refuse the restore.
/// </remarks>
internal static class BackupRestoreRounds
{
    public static BackupRoundsRepair Repair(string dataDir)
    {
        try
        {
            return Missing(dataDir) is { Count: > 0 } missing ? Written(dataDir, missing) : new BackupRoundsRepair(0, string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException)
        {
            return new BackupRoundsRepair(0, $" The rounds of the session files could not be compared with the restored database ({e.Message}); --log may miss rounds that were written after the snapshot.", Failed: true);
        }
    }

    private sealed record Wanted(PersistedSession Session, RoundRecord Round, bool IsLast);

    private static List<Wanted> Missing(string dataDir)
    {
        var sessions = Path.Combine(dataDir, "sessions");
        if (!Directory.Exists(sessions))
        {
            return [];
        }

        var known = KnownRounds(dataDir);
        var store = new SessionStore(dataDir);

        return [.. Directory.EnumerateFiles(sessions, "*.json").SelectMany(file => Unknown(store.LoadFile(file), known))];
    }

    private static IEnumerable<Wanted> Unknown(PersistedSession? session, HashSet<string> known) =>
        session is null
            ? []
            : session.Rounds
                .Where(round => round.Status == RoundRecord.Done && !known.Contains(Key(session.State.SessionId, round.Stage, round.Number)))
                .Select(round => new Wanted(session, round, ReferenceEquals(round, session.Rounds[^1])));

    private static string Key(string sessionId, string stage, int number) => $"{sessionId}\u0001{stage}\u0001{number}";

    private static HashSet<string> KnownRounds(string dataDir)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(dataDir, "coai.db")};Mode=ReadOnly;Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT session_id, stage, number FROM rounds";
        using var rows = read.ExecuteReader();
        var known = new HashSet<string>(StringComparer.Ordinal);
        while (rows.Read())
        {
            known.Add(Key(rows.GetString(0), rows.GetString(1), rows.GetInt32(2)));
        }

        return known;
    }

    private static BackupRoundsRepair Written(string dataDir, List<Wanted> missing)
    {
        using var db = RoundsDb.Open(dataDir, Serilog.Core.Logger.None);
        if (db is null)
        {
            return new BackupRoundsRepair(0, " The restored database could not be opened for writing, so the rounds of the session files that it lacks were not added; --log may miss them.", Failed: true);
        }

        foreach (var wanted in missing)
        {
            db.RecordRound(wanted.Session.State, wanted.Round, wanted.IsLast ? wanted.Session.Pending : [], new RoundContext(wanted.Session.PlanText, wanted.Round.Sha, $"repo:{wanted.Session.State.RepoPath}"));
        }

        return new BackupRoundsRepair(missing.Count, $" {missing.Count} round(s) that the session files hold and the database snapshot did not were written into the restored database.");
    }
}
