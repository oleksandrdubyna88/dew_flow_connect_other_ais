using System.Collections.Immutable;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Tests that redirect <c>Console.Out</c>, which is one object for the whole process.
/// </summary>
/// <remarks>
/// <para>A test that captures stdout replaces it globally, so two of them running at once read each
/// other's output: the second JSON document lands in the first one's writer and the second writer
/// gets nothing at all. Measured the moment this file's mode tests joined
/// <see cref="ABatchFindingsReadTests"/> — one run failed here with "'{' is invalid after a single
/// JSON value", the next failed THERE with "the input does not contain any JSON tokens", which is
/// the same defect seen from each end.</para>
/// <para>The classes in it also share <c>COAI_DATA_DIR</c>, so serialising them settles both.</para>
/// </remarks>
[CollectionDefinition("console-out", DisableParallelization = true)]
public sealed class ConsoleOutCollection;

/// <summary>
/// The accepted findings read back as material for a corpus, rather than as a log.
/// </summary>
/// <remarks>
/// <para>An accepted finding is, by definition, a defect somebody confirmed — the blind-spot corpus
/// the rounds database was built for on 2026-09-05. Nothing read it back that way until this: the
/// log page shows what happened in a round, which is a different question from which defects are
/// worth keeping.</para>
/// <para>Real SQLite over a temp directory, as <see cref="RoundsDbTests"/> does and for the same
/// reason: the thing under test is the SQL.</para>
/// </remarks>
[Collection("console-out")]
public sealed class BugsQueryTests : IDisposable
{
    private readonly string _dir = Path.Combine(TempDir.Root, "coai-bugs-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    private static readonly SessionState Session =
        new("s1", "D:/repo", "feat/x", new PanelConfig()) { Stage = Stage.CodeReview };

    private static Finding Found(
        string title,
        Category category = Category.Reliability,
        Severity severity = Severity.Major,
        string file = "src/Panel.cs",
        int line = 40) =>
        new(severity, category, file, line, title, title + ", and here is why", "the fix for " + title, ["codex"])
        {
            Role = "SecurityReliability",
        };

    private static RoundRecord Round(string stage = "CodeReview", int number = 1) =>
        new(stage, number, "revise", 2, "all 3 reviewers answered", DateTime.UtcNow)
        {
            StartedUtc = DateTime.UtcNow.AddMinutes(-4),
            Subject = "SCOPE — the cost column",
        };

    /// <summary>Record a round and accept every finding in it, in the order given.</summary>
    private static void AcceptAll(RoundsDb db, RoundRecord round, params Finding[] findings)
    {
        db.RecordRound(Session, round, findings, new RoundContext("SCOPE", "7133c2f", "claude-code"));
        db.RecordDecisions(Session.SessionId, round.Stage, round.Number,
            [.. findings.Select((_, i) => Decisions.Accept(findings, i))]);
    }

    /// <summary>Mark one finding as a collector run would, by its title.</summary>
    private void Handled(string title, string state, string reason)
    {
        using var write = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        write.Open();
        using var command = write.CreateCommand();
        command.CommandText =
            "UPDATE findings SET collect_state = $state, collect_reason = $reason WHERE title = $title";
        command.Parameters.AddWithValue("$state", state);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$title", title);
        command.ExecuteNonQuery().Should().Be(1, "the fixture must mark exactly the finding it meant to");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
