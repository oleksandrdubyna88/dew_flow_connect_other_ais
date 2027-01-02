using CoaiMcp.Core.Consultation;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>
/// The counts behind the page that says at which step other models were asked, who answered and who did not (issue #1266).
/// </summary>
/// <remarks>
/// <para>Counted in the database and not over a page of rows: the counts are of the whole period whatever <c>--limit</c> is.</para>
/// <para>The period's calls are first put into two TEMPORARY tables of this connection — the file is opened read-only and stays so — from the
/// tables of step 30 and, for what an older version wrote, from <c>consultations</c> and <c>question_consults</c>: those read as the step
/// <c>before_version</c>, a whole conversation as one call, because that is all they kept.</para>
/// </remarks>
internal static class ConsultStatsQuery
{
    public const int MostWorks = 50;
    public const int MostCalls = 200;

    /// <summary>Nothing at all for a database from before step 30: absent is "this file cannot say", which is not a zero.</summary>
    public static ConsultStats? Read(SqliteConnection db, string since, ConsultAsked asked)
    {
        if (!RoundsQuery.HasColumn(db, "consult_calls", "id"))
        {
            return null;
        }

        Gather(db, since);
        AddUnasked(db, asked.Open?.Invoke(since) ?? []);
        var works = Works(db);

        return new ConsultStats(
            Steps(db),
            [.. works.Select(work => CellsOf(db, work, asked.Duties))],
            Number(db, "SELECT COUNT(*) FROM temp.works"),
            Consultants(db, since),
            Calls(db, asked.Calls, out var total),
            total);
    }

    private const string Gathering = """
        CREATE TEMP TABLE calls (
            id TEXT, src TEXT, tool TEXT, step TEXT, mandatory INTEGER, session_id TEXT, repo_path TEXT, branch TEXT, caller_kind TEXT,
            caller_model TEXT, started_utc TEXT, ended_utc TEXT, consultation_id TEXT, kind TEXT, plan TEXT, epics TEXT, turn INTEGER,
            outcome TEXT, outcome_by TEXT, problem_row INTEGER, came TEXT);
        CREATE TEMP TABLE models (
            call_id TEXT, ordinal INTEGER, consultant TEXT, model TEXT, outcome TEXT, reason TEXT, since_utc TEXT, reset_utc TEXT,
            tokens_in INTEGER, tokens_out INTEGER, cost_usd REAL, src TEXT, advice_row INTEGER);

        INSERT INTO calls
        SELECT c.id, 'call', c.tool, c.step, c.mandatory, c.session_id, c.repo_path, c.branch, c.caller_kind, c.caller_model, c.started_utc,
               c.ended_utc, c.consultation_id, c.kind, c.plan, c.epics, c.turn,
               CASE c.tool WHEN 'consask' THEN coalesce((SELECT q.outcome FROM question_consults q WHERE q.id = c.id), '')
                    ELSE coalesce((SELECT max(o.outcome) FROM consult_call_models m JOIN consultations o ON o.id = m.record_id WHERE m.call_id = c.id AND m.record_id <> ''), '') END,
               CASE c.tool WHEN 'consask' THEN ''
                    ELSE coalesce((SELECT max(o.outcome_by) FROM consult_call_models m JOIN consultations o ON o.id = m.record_id WHERE m.call_id = c.id AND m.record_id <> ''), '') END,
               c.rowid, ''
        FROM consult_calls c WHERE c.started_utc >= $since;

        INSERT INTO models
        SELECT m.call_id, m.ordinal, m.consultant, m.model, m.outcome, m.reason, m.since_utc, m.reset_utc, m.tokens_in, m.tokens_out, m.cost_usd, 'call', m.rowid
        FROM consult_call_models m JOIN consult_calls c ON c.id = m.call_id WHERE c.started_utc >= $since;

        -- What an older version wrote: a conversation no call names. Several consultants of one question were written with one start, and while
        -- one of them is still asking the call is not over: its own line in the log comes when it is.
        INSERT INTO calls
        SELECT min(o.id), 'cons', 'cons', 'before_version', 0, '', o.repo_path, o.branch, o.caller_kind, '', o.started_utc, max(o.ended_utc), min(o.id),
               max(o.kind), max(o.plan), max(o.epics), max(o.turns), max(o.outcome), max(o.outcome_by), min(o.rowid), ''
        FROM consultations o
        WHERE o.started_utc >= $since AND o.status <> 'asking' AND NOT EXISTS (SELECT 1 FROM consult_call_models m WHERE m.record_id = o.id)
          AND NOT EXISTS (SELECT 1 FROM consultations s WHERE s.status = 'asking' AND s.started_utc = o.started_utc AND s.caller = o.caller
                          AND s.repo_path = o.repo_path AND s.branch = o.branch)
        GROUP BY o.caller, o.caller_kind, o.repo_path, o.branch, o.started_utc;

        INSERT INTO models
        SELECT c.id, o.rowid, o.vendor, o.model,
               CASE WHEN o.advice <> '' AND o.failure_kind = '' THEN 'answered'
                    WHEN o.failure_kind IN ('timeout', 'deadline') THEN 'timed_out'
                    WHEN o.failure_kind = 'tree-changed' THEN 'withheld'
                    WHEN o.failure_kind = 'vendor-refused' THEN 'refused'
                    ELSE 'failed' END,
               CASE WHEN o.advice <> '' AND o.failure_kind = '' THEN ''
                    WHEN o.failure_kind IN ('quota', 'rate-limited') THEN 'quota'
                    WHEN o.failure_kind = 'cli-not-found' THEN 'missing program'
                    WHEN o.failure_kind IN ('timeout', 'deadline') THEN 'time limit'
                    WHEN o.failure_kind IN ('empty', 'command-denied', 'read-denied') THEN 'no answer'
                    ELSE 'error' END,
               '', '', o.tokens_in, o.tokens_out, o.cost_usd, 'cons', o.rowid
        FROM calls c JOIN consultations f ON f.rowid = c.problem_row
        JOIN consultations o ON o.caller = f.caller AND o.caller_kind = f.caller_kind AND o.repo_path = f.repo_path AND o.branch = f.branch AND o.started_utc = f.started_utc
        WHERE c.src = 'cons' AND o.status <> 'asking' AND NOT EXISTS (SELECT 1 FROM consult_call_models m WHERE m.record_id = o.id);

        INSERT INTO calls
        SELECT q.id, 'ask', 'consask', 'before_version', 0, q.session_id, q.repo_path, q.branch, q.caller_kind, '', q.started_utc, q.ended_utc, '',
               '', '', '', 1, q.outcome, '', q.rowid, ''
        FROM question_consults q
        WHERE q.started_utc >= $since AND q.status <> 'consulting' AND NOT EXISTS (SELECT 1 FROM consult_calls c WHERE c.id = q.id);

        INSERT INTO models
        SELECT r.consult_id, r.rowid, r.vendor, r.model,
               CASE WHEN r.status IN ('answered', 'timed_out', 'refused') THEN r.status WHEN r.status = 'blocked' THEN 'refused' ELSE 'failed' END,
               CASE r.status WHEN 'answered' THEN '' WHEN 'timed_out' THEN 'time limit' ELSE 'error' END,
               '', '', r.tokens_in, r.tokens_out, r.cost_usd, 'ask', r.rowid
        FROM question_consult_rows r JOIN calls c ON c.id = r.consult_id WHERE c.src = 'ask' AND r.status <> 'disabled';

        CREATE INDEX temp.models_of_a_call ON models (call_id, outcome);
        CREATE INDEX temp.calls_of_a_work ON calls (repo_path, branch, step);

        -- What the call as a whole came to. Cancelled or withheld with no answer at all is neither "nobody answered" nor an answer.
        UPDATE calls SET came = CASE
            WHEN EXISTS (SELECT 1 FROM models m WHERE m.call_id = calls.id AND m.outcome = 'answered')
                 THEN CASE WHEN EXISTS (SELECT 1 FROM models m WHERE m.call_id = calls.id AND m.outcome <> 'answered') THEN 'partly' ELSE 'all' END
            WHEN EXISTS (SELECT 1 FROM models m WHERE m.call_id = calls.id AND m.outcome IN ('cancelled', 'withheld')) THEN 'not_counted'
            ELSE 'nobody' END;

        CREATE TEMP TABLE works (repo_path TEXT, branch TEXT, newest TEXT, PRIMARY KEY (repo_path, branch));
        INSERT INTO works SELECT repo_path, branch, max(started_utc) FROM calls GROUP BY repo_path, branch;
        """;

    private static void Gather(SqliteConnection db, string since)
    {
        using var write = db.CreateCommand();
        write.CommandText = Gathering;
        write.Parameters.AddWithValue("$since", since);
        write.ExecuteNonQuery();
    }

    /// <summary>The works that owe a consultation and asked nobody: no call names them, and they are what the page is for.</summary>
    private static void AddUnasked(SqliteConnection db, IReadOnlyList<OpenWork> open)
    {
        foreach (var work in open)
        {
            using var write = db.CreateCommand();
            write.CommandText = "INSERT OR IGNORE INTO temp.works VALUES ($repo, $branch, $newest)";
            write.Parameters.AddWithValue("$repo", work.RepoPath);
            write.Parameters.AddWithValue("$branch", work.Branch);
            write.Parameters.AddWithValue("$newest", work.NewestUtc);
            write.ExecuteNonQuery();
        }
    }

    private const string Counted = """
        step,
        coalesce(sum(tool = 'cons'), 0), coalesce(sum(tool = 'cons' AND mandatory = 1), 0), coalesce(sum(tool = 'cons' AND came = 'all'), 0),
        coalesce(sum(tool = 'cons' AND came = 'partly'), 0), coalesce(sum(tool = 'cons' AND came = 'nobody'), 0), coalesce(sum(tool = 'consask'), 0),
        coalesce(sum(tool = 'cons' AND came = 'not_counted'), 0)
        """;

    private static List<ConsultStepCount> Steps(SqliteConnection db) =>
        InOrder(Rows(db, $"SELECT {Counted} FROM temp.calls GROUP BY step", CountOf));

    private static ConsultStepCount CountOf(SqliteDataReader row) => new(
        row.GetString(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6), row.GetInt32(7));

    private static List<ConsultStepCount> InOrder(IEnumerable<ConsultStepCount> counts) => [.. counts.OrderBy(count => Place(count.Step)).ThenBy(count => count.Step, StringComparer.Ordinal)];

    /// <summary>A step a newer version wrote goes last, and is shown.</summary>
    private static int Place(string step) => ConsultSteps.All.ToList().IndexOf(step) is >= 0 and var at ? at : int.MaxValue;

    private sealed record Work(string RepoPath, string Branch, string NewestUtc);

    private static List<Work> Works(SqliteConnection db) => Rows(
        db,
        $"SELECT repo_path, branch, newest FROM temp.works ORDER BY newest DESC, repo_path, branch LIMIT {MostWorks}",
        row => new Work(row.GetString(0), row.GetString(1), row.GetString(2)));

    private static ConsultWork CellsOf(SqliteConnection db, Work work, ConsultDutiesOf? duties)
    {
        var counts = Rows(
            db, $"SELECT {Counted} FROM temp.calls WHERE repo_path = $repo AND branch = $branch GROUP BY step", CountOf, ("$repo", work.RepoPath), ("$branch", work.Branch));
        var standing = duties?.Invoke(work.RepoPath, work.Branch) ?? new Dictionary<string, string>();
        // A step that is owed and was never asked at has no call to count, and is exactly what the page has to show.
        var owed = standing.Keys.Where(step => counts.TrueForAll(count => count.Step != step)).Select(step => new ConsultStepCount(step, 0, 0, 0, 0, 0, 0, 0));

        return new ConsultWork(
            ConsultWork.KeyOf(work.RepoPath, work.Branch), work.RepoPath, RepoOf(work.RepoPath), work.Branch, work.NewestUtc,
            [.. InOrder(counts.Concat(owed)).Select(count => new ConsultCell(
                count.Step, count.Cons, count.Mandatory, count.AllAnswered, count.Partly, count.Nobody, count.Consask, count.NotCounted,
                standing.GetValueOrDefault(count.Step, string.Empty)))]);
    }

    /// <summary>The folder's own name, for a path of either side: this process may read what the other one wrote.</summary>
    private static string RepoOf(string repoPath) => repoPath.TrimEnd('/', '\\').Split('/', '\\')[^1];

    private static List<ConsultantCount> Consultants(SqliteConnection db, string since)
    {
        var whys = Rows(
            db,
            """
            SELECT consultant, model, CASE WHEN outcome IN ('refused', 'not_called') THEN 'refused' ELSE 'failed' END AS how, reason, count(*) AS n
            FROM temp.models WHERE outcome IN ('refused', 'not_called', 'failed', 'timed_out') GROUP BY consultant, model, how, reason ORDER BY n DESC, reason
            """,
            row => (Who: (row.GetString(0), row.GetString(1)), How: row.GetString(2), Why: new ConsultWhy(row.GetString(3), row.GetInt32(4))));

        return Rows(
            db,
            """
            SELECT consultant, model, sum(asked), sum(answered), sum(refused), sum(failed), sum(checks), sum(checks_failed) FROM (
                SELECT consultant, model, 1 AS asked, outcome = 'answered' AS answered, outcome IN ('refused', 'not_called') AS refused,
                       outcome IN ('failed', 'timed_out') AS failed, 0 AS checks, 0 AS checks_failed
                FROM temp.models
                UNION ALL
                SELECT consultant, model, 0, 0, 0, 0, checks, failed FROM consult_hellos WHERE day >= substr($since, 1, 10))
            GROUP BY consultant, model ORDER BY 3 DESC, consultant, model
            """,
            row =>
            {
                var who = (row.GetString(0), row.GetString(1));

                return new ConsultantCount(
                    who.Item1, who.Item2, row.GetInt32(2), row.GetInt32(3),
                    row.GetInt32(4), [.. whys.Where(why => why.Who == who && why.How == "refused").Select(why => why.Why)],
                    row.GetInt32(5), [.. whys.Where(why => why.Who == who && why.How == "failed").Select(why => why.Why)],
                    row.GetInt32(6), row.GetInt32(7));
            },
            ("$since", since));
    }

    private static List<ConsultCall> Calls(SqliteConnection db, ConsultCallsAsked asked, out int total)
    {
        total = 0;
        if (!Chosen(db, asked, out var where, out var values))
        {
            return [];
        }

        total = Number(db, $"SELECT count(*) FROM temp.calls WHERE {where}", values);
        // The page reads this every few seconds: up to 200 whole answers of 16 KB are not what a list needs. A chosen work is a handful of calls, and has them whole.
        var shown = asked.Work.Length > 0 ? int.MaxValue : QuestionConsultLog.AdviceShown;

        return Rows(
            db,
            $"""
            SELECT id, tool, step, mandatory, session_id, repo_path, branch, caller_kind, caller_model, started_utc, ended_utc,
                   coalesce(CASE src WHEN 'call' THEN (SELECT problem FROM consult_calls WHERE rowid = problem_row)
                                     WHEN 'cons' THEN (SELECT problem FROM consultations WHERE rowid = problem_row)
                                     ELSE (SELECT question FROM question_consults WHERE rowid = problem_row) END, ''),
                   outcome, outcome_by, consultation_id, kind, plan, epics, turn
            FROM temp.calls WHERE {where} ORDER BY started_utc DESC, id DESC LIMIT {MostCalls}
            """,
            row => new ConsultCall(
                row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3) != 0, row.GetString(4), row.GetString(5), RepoOf(row.GetString(5)),
                row.GetString(6), row.GetString(7), row.GetString(8), row.GetString(9), row.GetString(10), row.GetString(11), row.GetString(12),
                row.GetString(13), row.GetString(14), row.GetString(15), row.GetString(16), row.GetString(17), row.GetInt32(18),
                ModelsOf(db, row.GetString(0), shown)),
            values);
    }

    /// <summary>The condition of the chosen work and step; false for a work this period does not have, which is an empty list and no error.</summary>
    private static bool Chosen(SqliteConnection db, ConsultCallsAsked asked, out string where, out (string, object)[] values)
    {
        where = "($step = '' OR step = $step)";
        values = [("$step", asked.Step)];
        if (asked.Work.Length == 0)
        {
            return true;
        }

        var work = Rows(db, "SELECT DISTINCT repo_path, branch FROM temp.calls", row => (Repo: row.GetString(0), Branch: row.GetString(1)))
            .Where(one => ConsultWork.KeyOf(one.Repo, one.Branch) == asked.Work)
            .Take(1).ToList();
        if (work.Count == 0)
        {
            return false;
        }

        where += " AND repo_path = $repo AND branch = $branch";
        values = [.. values, ("$repo", work[0].Repo), ("$branch", work[0].Branch)];

        return true;
    }

    private static List<ConsultCallConsultant> ModelsOf(SqliteConnection db, string callId, int shown) => Rows(
        db,
        """
        SELECT consultant, model, outcome, reason, since_utc, reset_utc, tokens_in, tokens_out, cost_usd,
               substr(coalesce(CASE src WHEN 'call' THEN (SELECT advice FROM consult_call_models WHERE rowid = advice_row)
                                 WHEN 'cons' THEN (SELECT advice FROM consultations WHERE rowid = advice_row)
                                 ELSE (SELECT advice FROM question_consult_rows WHERE rowid = advice_row) END, ''), 1, $shown)
        FROM temp.models WHERE call_id = $call ORDER BY ordinal
        """,
        row => new ConsultCallConsultant(
            row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), row.GetString(5), row.GetInt64(6), row.GetInt64(7),
            row.IsDBNull(8) ? null : row.GetDouble(8), row.GetString(9)),
        ("$call", callId), ("$shown", shown));

    private static int Number(SqliteConnection db, string sql, params (string Name, object Value)[] values) => Rows(db, sql, row => row.GetInt32(0), values)[0];

    private static List<T> Rows<T>(SqliteConnection db, string sql, Func<SqliteDataReader, T> read, params (string Name, object Value)[] values)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var rows = command.ExecuteReader();
        var all = new List<T>();
        while (rows.Read())
        {
            all.Add(read(rows));
        }

        return all;
    }
}
