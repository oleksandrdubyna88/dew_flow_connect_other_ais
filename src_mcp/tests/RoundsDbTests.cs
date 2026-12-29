using System.Collections.Immutable;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Storage;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every finding, and what was decided about it, survives the round that produced it.
/// </summary>
/// <remarks>
/// <para>Until this existed, nothing on the machine kept a finding's text. The session file records
/// that codex produced four findings; the four sentences went into the reply and then nowhere. So
/// the log page could only ever show counts, and the operator's question on 2026-09-05 — "мы тут
/// пишем сами находки в бд?" — had the honest answer "no, and there is no database".</para>
/// <para>Real SQLite over a temp directory, no fakes: the point of the test is that the SQL runs.</para>
/// </remarks>
public sealed class RoundsDbTests : IDisposable
{
    private readonly string _dir = Path.Combine(TempDir.Root, "coai-db-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    private static readonly SessionState Session =
        new("s1", "D:/repo", "feat/x", new PanelConfig()) { Stage = Stage.CodeReview };

    // The `why` follows the title unless a test says otherwise: findings that all say the same
    // thing would make a search for one of them find all of them, which is a test that proves
    // nothing about the index.
    private static Finding Found(string title, string why = "", Severity severity = Severity.Major) =>
        new(severity, Category.Reliability, "src/Panel.cs", 40, title,
            why.Length > 0 ? why : title + ", and here is why", "and here is the fix for " + title, ["codex"])
        {
            Role = "SecurityReliability",
        };

    private static RoundRecord Round(int number = 1) =>
        new("CodeReview", number, "proceed", 2, "all 3 reviewers answered", DateTime.UtcNow)
        {
            StartedUtc = DateTime.UtcNow.AddMinutes(-4),
            Subject = "SCOPE — the cost column",
            TokensIn = 48_397,
            TokensOut = 3_296,
            ReviewerStates =
            [
                new ReviewerState("codex", "Architecture", ReviewerState.Done, 2, "", 23.4),
                new ReviewerState("gemini", "SecurityReliability", ReviewerState.Done, 1, "", 41.0),
            ],
        };

    /// <summary>
    /// The same guarantee as the test above, for a caller that does not resolve top to bottom.
    /// </summary>
    /// <remarks>
    /// <para>`resolve` takes entries carrying a finding INDEX — <c>[{"finding": 2, ...}]</c> — and
    /// nothing anywhere requires them to arrive in the order the round listed them.
    /// <c>RoundMachine.Resolve</c> checks that rejections carry reasons and counts nothing, so an
    /// out-of-order set reaches the database exactly as an in-order one does.</para>
    /// <para>The test above passes them in order, which is why this went unnoticed: the loop index
    /// and the finding's ordinal are the same number for as long as nobody does anything else.</para>
    /// </remarks>
    [Fact]
    public void ADecisionSentOutOfOrder_StillLandsOnItsOwnFinding()
    {
        using var db = RoundsDb.Open(_dir, _log)!;
        var findings = new[] { Found("first"), Found("second"), Found("third") };
        db.RecordRound(Session, Round(), findings);

        // Finding 2 decided FIRST, and finding 1 not decided at all: the position in this list and
        // the number the decision was made by disagree, which is the whole point.
        db.RecordDecisions("s1", "CodeReview", 1,
        [
            Decisions.Reject(findings, 2, "the third one reads the base ref, which this branch never moved"),
            Decisions.Accept(findings, 0),
        ]);

        var rows = Query("SELECT title, resolution FROM findings ORDER BY ordinal");
        rows[0]["resolution"].Should().Be("accept", "the caller accepted 'first', whichever order it said so in");
        rows[1]["resolution"].Should().Be("", "the caller said nothing at all about 'second'");
        rows[2]["resolution"].Should().Be("reject", "the caller rejected 'third', whichever order it said so in");
    }

    [Fact]
    public async Task AWriterThatMeetsAnother_WaitsInsteadOfLosingTheRound()
    {
        // The five-window case, made to happen on purpose. Another server holds a write transaction;
        // without a busy timeout SQLite answers SQLITE_BUSY at once, and a best-effort write swallows
        // it — the record then silently loses exactly the rounds that were busiest.
        using (var first = RoundsDb.Open(_dir, _log)!)
        {
            first.RecordRound(Session, Round(), [Found("already here")]);
        }

        using var holder = new SqliteConnection($"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        holder.Open();
        Execute(holder, "BEGIN IMMEDIATE");

        var waiting = Task.Run(() =>
        {
            using var second = RoundsDb.Open(_dir, _log)!;
            second.RecordRound(Session, Round(2), [Found("written while the other held the file")]);
        });
        await Task.Delay(400, TestContext.Current.CancellationToken);
        Execute(holder, "COMMIT");

        await waiting; // it must have waited, not thrown
        Query("SELECT number FROM rounds ORDER BY number").Should().HaveCount(2);
    }

    private static void Execute(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// A database written by a build that had never heard of these columns keeps working.
    /// </summary>
    /// <remarks>
    /// <para>Raised as Blocking by codex on the plan round, and it is the one thing about this
    /// change that could be silently wrong: <c>CREATE TABLE IF NOT EXISTS</c> creates nothing when
    /// the table is already there, so four columns added to that statement would be missing on
    /// every file an older build made — and the writer is best-effort, so it would swallow the
    /// error every round for ever.</para>
    /// <para>The file here is built from the DDL an older build actually wrote, spelled out rather
    /// than taken from <c>Schema</c>: a migration test that reads the current constant would follow
    /// it forward and stop testing the thing it was written for.</para>
    /// </remarks>
    [Fact]
    public void ADatabaseFromBeforeTheseColumns_GainsThem_AndItsOwnRoundsStillRead()
    {
        Directory.CreateDirectory(_dir);
        using (var older = new SqliteConnection($"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False"))
        {
            older.Open();
            Execute(older, OldSchema);
            Execute(older,
                """
                INSERT INTO sessions (id, repo_path, branch, opened_utc)
                VALUES ('s0', 'D:/repo', 'feat/old', '2026-09-01T00:00:00Z');
                INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc)
                VALUES ('s0', 'CodeReview', 1, 'done', 'proceed', '2026-09-01T00:00:00Z', '2026-09-01T00:04:00Z');
                """);
            Execute(older, "PRAGMA user_version=2");
        }

        using var db = RoundsDb.Open(_dir, _log);

        db.Should().NotBeNull("a file this build cannot open is a log nobody can read again");
        db!.RecordRound(
            Session,
            Round(2) with { Caller = new CallerDeclaration("claude", "claude-code", "7.3.1", "claude-opus-5") },
            [Found("written by the new build")]);

        var rows = Query("SELECT number, caller_vendor, caller_model FROM rounds ORDER BY number");
        rows.Should().HaveCount(2);
        rows[0]["caller_vendor"].Should().BeEmpty("the old round never had one, and inventing it would be a lie about it");
        rows[0]["caller_model"].Should().BeEmpty();
        rows[1]["caller_model"].Should().Be("claude-opus-5");
    }

    /// <summary>
    /// A step that fails part-way leaves NEITHER its schema change nor its version bump behind.
    /// </summary>
    /// <remarks>
    /// <para>The defect-reproducing test CodeRabbit asked for on the pull request, and it was right
    /// that <c>TheMigrationRunsOnce…</c> does not detect a missing transaction — that one passes
    /// whether or not the step and the bump are atomic.</para>
    /// <para>What it protects: an <c>ALTER TABLE ADD COLUMN</c> is not idempotent the way
    /// <c>CREATE TABLE IF NOT EXISTS</c> is, and <see cref="RoundsDb.Open"/> answers null to ANY
    /// exception. A half-applied step would therefore re-run on the next open, answer
    /// <c>duplicate column name</c>, and leave a database that never opens again — with nothing in
    /// this process able to repair it.</para>
    /// <para>Proved by INJECTING a step that cannot exist in the real schema: a good alter followed
    /// by a statement that does not parse. Every real step succeeds, so the property cannot be
    /// observed any other way.</para>
    /// </remarks>
    [Fact]
    public void AStepThatFailsPartWay_LeavesNothingOfItselfBehind()
    {
        Directory.CreateDirectory(_dir);
        using var db = new SqliteConnection($"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        db.Open();

        var halfBad = new[]
        {
            "CREATE TABLE IF NOT EXISTS t (a TEXT);",
            "ALTER TABLE t ADD COLUMN b TEXT; THIS IS NOT SQL;",
        };
        // The runner itself, through the same step seam `RoundsDb.Migrate(db, steps)` used to
        // expose: it moved to `CoaiMcp.Storage` when `coai-bugs.db` needed it too, and this test
        // moved its call rather than keeping a second overload alive for its own sake.
        var migrating = () => SqliteMigrator.Migrate(db, halfBad);

        migrating.Should().Throw<SqliteException>("the step is broken, and a broken step must be loud");
        Query("PRAGMA user_version").Single().Values.Single().Should().Be(
            "1", "the first step committed; the second must have left the version exactly where it was");
        Query("SELECT name FROM pragma_table_info('t')").Select(r => r["name"])
            .Should().Equal(["a"], "the column its first statement added is rolled back with it");
    }

    /// <summary>The `rounds` and `sessions` tables exactly as the build before #174 wrote them.</summary>
    private const string OldSchema = """
        CREATE TABLE sessions (
            id          TEXT PRIMARY KEY,
            repo_path   TEXT NOT NULL,
            branch      TEXT NOT NULL,
            opened_utc  TEXT NOT NULL
        );

        CREATE TABLE rounds (
            id            INTEGER PRIMARY KEY AUTOINCREMENT,
            session_id    TEXT NOT NULL REFERENCES sessions(id),
            stage         TEXT NOT NULL,
            number        INTEGER NOT NULL,
            subject       TEXT NOT NULL DEFAULT '',
            status        TEXT NOT NULL,
            verdict       TEXT NOT NULL,
            gating        INTEGER NOT NULL DEFAULT 0,
            started_utc   TEXT NOT NULL,
            completed_utc TEXT NOT NULL,
            tokens_in     INTEGER NOT NULL DEFAULT 0,
            tokens_out    INTEGER NOT NULL DEFAULT 0,
            cost_usd      REAL,
            plan_text     TEXT NOT NULL DEFAULT '',
            head_sha      TEXT NOT NULL DEFAULT '',
            caller        TEXT NOT NULL DEFAULT '',
            accepted      INTEGER NOT NULL DEFAULT -1,
            rejected      INTEGER NOT NULL DEFAULT -1,
            agent_log     TEXT NOT NULL DEFAULT '',
            UNIQUE (session_id, stage, number)
        );

        CREATE TABLE reviewers (
            round_id  INTEGER NOT NULL REFERENCES rounds(id),
            provider  TEXT NOT NULL,
            role      TEXT NOT NULL,
            status    TEXT NOT NULL,
            findings  INTEGER NOT NULL DEFAULT 0,
            seconds   REAL NOT NULL DEFAULT 0,
            note      TEXT NOT NULL DEFAULT ''
        );

        CREATE TABLE findings (
            id           INTEGER PRIMARY KEY AUTOINCREMENT,
            round_id     INTEGER NOT NULL REFERENCES rounds(id),
            ordinal      INTEGER NOT NULL,
            severity     TEXT NOT NULL DEFAULT '',
            category     TEXT NOT NULL DEFAULT '',
            file         TEXT NOT NULL DEFAULT '',
            line         INTEGER NOT NULL DEFAULT 0,
            title        TEXT NOT NULL DEFAULT '',
            why          TEXT NOT NULL DEFAULT '',
            fix          TEXT NOT NULL DEFAULT '',
            role         TEXT NOT NULL DEFAULT '',
            is_gating    INTEGER NOT NULL DEFAULT 0,
            providers    TEXT NOT NULL DEFAULT '',
            resolution   TEXT NOT NULL DEFAULT '',
            reason       TEXT NOT NULL DEFAULT '',
            resolved_utc TEXT NOT NULL DEFAULT '',
            re_raised    INTEGER NOT NULL DEFAULT 0,
            UNIQUE (round_id, ordinal)
        );

        CREATE INDEX rounds_by_time        ON rounds (started_utc DESC);
        CREATE INDEX findings_by_round     ON findings (round_id);
        CREATE INDEX findings_re_raised    ON findings (re_raised, resolution);

        CREATE VIRTUAL TABLE findings_fts USING fts5 (
            title, why, fix, file, content='findings', content_rowid='id'
        );

        CREATE TRIGGER findings_ai AFTER INSERT ON findings BEGIN
            INSERT INTO findings_fts (rowid, title, why, fix, file)
            VALUES (new.id, new.title, new.why, new.fix, new.file);
        END;

        CREATE TRIGGER findings_ad AFTER DELETE ON findings BEGIN
            INSERT INTO findings_fts (findings_fts, rowid, title, why, fix, file)
            VALUES ('delete', old.id, old.title, old.why, old.fix, old.file);
        END;

        CREATE TRIGGER findings_au AFTER UPDATE ON findings BEGIN
            INSERT INTO findings_fts (findings_fts, rowid, title, why, fix, file)
            VALUES ('delete', old.id, old.title, old.why, old.fix, old.file);
            INSERT INTO findings_fts (rowid, title, why, fix, file)
            VALUES (new.id, new.title, new.why, new.fix, new.file);
        END;
        """;

    [Fact]
    public void ADecisionFollowsTheDEFECT_NotThePositionItHadInOneReply()
    {
        // An ordinal is where a finding stood in one reply. If a re-run puts a different finding
        // there, the previous decision must not stay attached to it: a rejection shown against a
        // defect nobody rejected is worse than losing the record of it. Raised by the code gate.
        using var db = RoundsDb.Open(_dir, _log)!;
        var first = new[] { Found("session file opened without FileShare"), Found("the retry never gives up") };
        db.RecordRound(Session, Round(), first);
        db.RecordDecisions("s1", "CodeReview", 1, [Decisions.Reject(first, 0, "already handled"), Decisions.Accept(first, 1)]);

        // The same round, run again, with a different finding first.
        db.RecordRound(Session, Round(), [Found("something else entirely"), first[1]]);

        var rows = Query("SELECT title, resolution, reason FROM findings ORDER BY ordinal");
        rows[0]["resolution"].Should().BeEmpty("this is not the finding that was rejected");
        rows[0]["reason"].Should().BeEmpty();
        rows[1]["resolution"].Should().Be("accept", "and this one is still the same defect");
    }

    [Fact]
    public void ADatabaseThatCannotBeOpenedIsNotAnException()
    {
        // Every caller's correct behaviour is to carry on without one: a round is what somebody is
        // waiting for, and this is only a record of it.
        var file = Path.Combine(_dir, "in-the-way");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(file, "not a directory");

        RoundsDb.Open(Path.Combine(file, "nested"), _log).Should().BeNull();
    }

    private List<Dictionary<string, string>> Query(string sql)
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(_dir, RoundsDb.FileName)}");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = sql;
        using var reader = read.ExecuteReader();
        var rows = new List<Dictionary<string, string>>();
        while (reader.Read())
        {
            var row = new Dictionary<string, string>();
            for (var column = 0; column < reader.FieldCount; column++)
            {
                row[reader.GetName(column)] = reader.IsDBNull(column) ? string.Empty : reader.GetValue(column).ToString() ?? string.Empty;
            }

            rows.Add(row);
        }

        return rows;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is not a failing test.
        }
    }
}
