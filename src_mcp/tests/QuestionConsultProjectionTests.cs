using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Schema step 17 (PLAN_question_consultant.md, S2 acceptance 4): a database at the step before gains the two
/// tables on open; a question reaches them and every state updates the same rows; the startup reprojection
/// rebuilds them from the files. Real SQLite over a temp directory, no fakes — the point is that the SQL runs.
/// </summary>
public sealed class QuestionConsultProjectionTests : IDisposable
{
    private readonly string _dir = Path.Combine(TempDir.Root, "coai-qproj-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DirectoryNotFoundException) { }
    }

    private QuestionConsultStore Store() => new(
        _dir,
        warn: null,
        projected: record => new Projection(_dir, _log)
            .Write(db => QuestionConsultTable.Record(db, QuestionConsultRows.Head(record), QuestionConsultRows.Entries(record)), "the question"));

    private static QuestionConsultRecord Record() => new(
        "b8f1c2d3e4a5b6c7d8e9f0a1b2c3d4e5", "claude:session-1", "claude", "no-session", "D:/repo", "feat/x", "abc1234",
        "Which retry shape?", DateTime.UtcNow.AddMinutes(-3).ToString("O"))
    {
        Context = "I tried a fixed wait; the options are a ladder or a breaker.",
        RunnerPid = 4242,
        Rows =
        [
            new QuestionRowRecord("astra-web", "codex", "gpt-6-astra", "codex", "question-web", "The internet", "web", "unconfined"),
            new QuestionRowRecord("grok", "grok-openrouter", "x-ai/grok-4.7", "api", "question-opinion", "The best developer's opinion", "none", ""),
        ],
    };

    private string Database => Path.Combine(_dir, RoundsDb.FileName);

    private long Count(string sql)
    {
        using var db = new SqliteConnection($"Data Source={Database};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var ask = db.CreateCommand();
        ask.CommandText = sql;

        return (long)ask.ExecuteScalar()!;
    }

    private string Text(string sql)
    {
        using var db = new SqliteConnection($"Data Source={Database};Pooling=False;Mode=ReadOnly");
        db.Open();
        using var ask = db.CreateCommand();
        ask.CommandText = sql;

        return ask.ExecuteScalar()?.ToString() ?? string.Empty;
    }

    [Fact]
    public void TheStepIsAppendedLast_AndADatabaseAtTheStepBefore_GainsTheTwoTablesOnOpen()
    {
        // By POSITION, not as the last step: the security lane appended 18 after it on 2026-10-03.
        Schema.Steps[16].Should().Be(Schema.TheQuestionsAsked, "appended after WhyARoundDidNotRun, never inserted");
        Directory.CreateDirectory(_dir);
        using (var db = new SqliteConnection($"Data Source={Database};Pooling=False"))
        {
            db.Open();
            using var make = db.CreateCommand();
            // Every step BEFORE the one that creates the tables, found by asking which step that is.
            var creates = Array.FindIndex(Schema.Steps, step => step.Contains("question_consults", StringComparison.Ordinal));
            creates.Should().Be(16);
            var before = Schema.Steps[..creates];
            make.CommandText = string.Join(";\n", before) + $"; PRAGMA user_version={before.Length}";
            make.ExecuteNonQuery();
        }

        Count("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('question_consults', 'question_consult_rows')").Should().Be(0);

        // Opening is what steps it.
        using (var stepped = RoundsDb.Open(_dir, _log))
        {
            stepped.Should().NotBeNull();
        }

        Count("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('question_consults', 'question_consult_rows')").Should().Be(2);
        Text("PRAGMA user_version").Should().Be(Schema.Steps.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
