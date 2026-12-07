using System.Globalization;
using System.Text.Json;
using CoaiMcp.Store;
using Microsoft.Data.Sqlite;

namespace CoaiMcp;

/// <summary>
/// The attributed events of ONE repository, as <c>--plan-tree</c> and <c>--plan-report</c> count them (coai code gate on E5, 2026-12-06, findings 3 and 4).
/// </summary>
/// <remarks>
/// <para>A <c>workItem</c> is a path relative to its repository, so two repositories that both hold <c>v2/epoch-1/e1-core</c> name the same item. Every record also holds the checkout it was made in
/// (a round through its session's <c>repo_path</c>, a consultation's and a question's <c>repo_path</c>, a role job's <c>repo</c>) and, for a round, a consultation and a question, the commit
/// (<c>head_sha</c>). <see cref="PlanRepository"/> places each checkout: one that still exists is this repository's when its git folder is this repository's (a linked worktree's <c>.git</c> file leads
/// there); one that is gone (a worktree removed after its merge) is this repository's when a commit recorded in it is an object of this repository. Everything else is LEFT OUT, and the answer says
/// how many events were (<see cref="LeftOut"/>): a number never disappears without a trace.</para>
/// <para>Reading never writes: the database is opened read-only and no git program is started; a checkout is placed by reading the small files git keeps (<c>.git</c>, <c>commondir</c>, a loose
/// object's file name, a pack index).</para>
/// </remarks>
internal static class PlanEvents
{
    /// <summary>How many events of the plan's items were left out: recorded in another repository, or in a checkout that nothing places in this one (gone, or never recorded).</summary>
    internal sealed record LeftOut(int AnotherRepository, int NotPlaced)
    {
        internal void Write(Utf8JsonWriter json)
        {
            json.WriteStartObject("leftOut");
            json.WriteNumber("anotherRepository", AnotherRepository);
            json.WriteNumber("notPlaced", NotPlaced);
            json.WriteEndObject();
        }
    }

    /// <summary>What was read: the events of this repository under the prefix, and how many under it were left out.</summary>
    internal sealed record Read(List<PlanReportMode.Event> Events, LeftOut Left);

    /// <summary>
    /// The events under <paramref name="prefix"/> (a work item path; empty is every item) recorded in the repository at <paramref name="repositoryRoot"/>. Every event <see cref="ReadAll"/> loads
    /// places its checkout, so an answer for one feature places a checkout the same way as an answer for the whole repository; only the events under the prefix are kept and counted.
    /// </summary>
    internal static Read Of(string dataDir, string repositoryRoot, string prefix) =>
        PlanRepository.At(repositoryRoot).Keep(ReadAll(dataDir), e => PlanTotals.IsUnder(e, prefix));

    /// <summary>Every attributed event of the database under <paramref name="dataDir"/>, of every repository; none when there is no database. Opens it read-only and never makes the folder.</summary>
    internal static List<PlanReportMode.Event> ReadAll(string dataDir)
    {
        var file = System.IO.Path.Combine(dataDir, RoundsDb.FileName);
        if (!File.Exists(file))
        {
            return [];
        }

        using var db = RoundCounts.OpenReadOnly(file);
        var events = new List<PlanReportMode.Event>();
        if (RoundsQuery.HasColumn(db, "rounds", "work_item"))
        {
            // When the caller resolved a round is the latest time one of its findings was decided; a round with no decided finding has only its end (the status rule's lower bound).
            var decided = RoundsQuery.HasColumn(db, "findings", "resolved_utc")
                ? "(SELECT COALESCE(MAX(f.resolved_utc), '') FROM findings f WHERE f.round_id = rounds.id AND f.resolved_utc <> '')"
                : "''";
            events.AddRange(Query(
                db, PlanReportMode.RoundKind,
                "SELECT work_item, session_id || '/' || stage AS grp, started_utc AS started, completed_utc AS ended, id, stage, verdict, accepted, tokens_in, tokens_out, "
                + decided + " AS decided, COALESCE((SELECT s.repo_path FROM sessions s WHERE s.id = rounds.session_id), '') AS checkout, head_sha AS commit_sha "
                + "FROM rounds WHERE work_item <> '' AND verdict <> 'skipped'",
                WithRound));
        }

        if (RoundsQuery.HasColumn(db, "consultations", "work_item"))
        {
            events.AddRange(Query(
                db, PlanReportMode.ConsKind,
                "SELECT work_item, id AS grp, started_utc AS started, ended_utc AS ended, repo_path AS checkout, head_sha AS commit_sha FROM consultations WHERE work_item <> ''"));
        }

        if (RoundsQuery.HasColumn(db, "question_consults", "work_item"))
        {
            events.AddRange(Query(
                db, PlanReportMode.ConsaskKind,
                "SELECT work_item, id AS grp, started_utc AS started, ended_utc AS ended, repo_path AS checkout, head_sha AS commit_sha FROM question_consults WHERE work_item <> ''"));
        }

        // A database an older server wrote has no role_jobs table (schema step 26): the reader asks the schema and answers no jobs, never a failed query.
        if (RoundsQuery.HasColumn(db, "role_jobs", "work_item"))
        {
            events.AddRange(Query(
                db, PlanReportMode.JobKind,
                "SELECT work_item, job_id AS grp, CASE WHEN started_utc <> '' THEN started_utc ELSE created_utc END AS started, ended_utc AS ended, job_id, role, state, "
                + "repo AS checkout, '' AS commit_sha FROM role_jobs WHERE work_item <> ''",
                (rows, e) => e with { RecordId = Columns.Text(rows, "job_id"), Role = Columns.Text(rows, "role"), State = Columns.Text(rows, "state") }));
        }

        return events;
    }

    /// <summary>The four literal queries above, run — nothing a caller sends reaches the SQL. <paramref name="more"/> adds what only that kind has.</summary>
    private static List<PlanReportMode.Event> Query(
        SqliteConnection db, string kind, string sql, Func<SqliteDataReader, PlanReportMode.Event, PlanReportMode.Event>? more = null)
    {
        using var read = db.CreateCommand();
        read.CommandText = sql;
        using var rows = read.ExecuteReader();
        var found = new List<PlanReportMode.Event>();
        while (rows.Read())
        {
            var one = new PlanReportMode.Event(Columns.Text(rows, "work_item"), kind, Columns.Text(rows, "grp"), Instant(Columns.Text(rows, "started")), Instant(Columns.Text(rows, "ended")))
            {
                Checkout = Columns.Text(rows, "checkout"),
                Commit = Columns.Text(rows, "commit_sha"),
            };
            found.Add(more is null ? one : more(rows, one));
        }

        return found;
    }

    /// <summary>
    /// What only a round has. <b>A round with both token columns nought recorded no size</b> (the writer's default), so its sizes are null — no number, not a zero; <c>accepted</c> stays -1 until the caller
    /// resolves the round, so a round is resolved when it is not negative.
    /// </summary>
    private static PlanReportMode.Event WithRound(SqliteDataReader rows, PlanReportMode.Event e)
    {
        var (tokensIn, tokensOut) = (Columns.Id(rows, "tokens_in"), Columns.Id(rows, "tokens_out"));
        var sized = tokensIn > 0 || tokensOut > 0;

        return e with
        {
            RecordId = Columns.Id(rows, "id").ToString("D20", CultureInfo.InvariantCulture),
            Stage = Columns.Text(rows, "stage"),
            Verdict = Columns.Text(rows, "verdict"),
            Resolved = Columns.Number(rows, "accepted") >= 0,
            DecidedAt = Instant(Columns.Text(rows, "decided")),
            TokensIn = sized ? tokensIn : null,
            TokensOut = sized ? tokensOut : null,
        };
    }

    private static DateTimeOffset? Instant(string text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
}
