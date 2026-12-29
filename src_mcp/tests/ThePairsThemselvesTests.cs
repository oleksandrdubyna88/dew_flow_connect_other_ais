using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The pairs: the artefact the whole plan exists to produce, and the decisions made about them.
/// </summary>
/// <remarks>
/// The collector computed both skeletons and threw them away until story 5 — it has to compute them,
/// because comparing them is how it decides the method changed at all. What shipped was a corpus of
/// pointers, and both the review page and the upload would have had to rebuild every pair from git.
/// </remarks>
public sealed class ThePairsThemselvesTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(TempDir.Root, "coai-pairs-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    private static readonly SessionState Session =
        new("s1", "D:/repo", "feat/x", new PanelConfig()) { Stage = Stage.CodeReview };

    private static readonly CollectedPair Pair =
        new("GetOrAdd", "CSharp", "method_1(var_1) { }", "method_1(var_1) { lock { } }");

    private RoundsDb Db() => RoundsDb.Open(_dir, _log)!;

    /// <summary>Seeds one accepted, gating, runtime finding and hands back its row id.</summary>
    private long Seed()
    {
        using var db = Db();
        var found = new Finding(
            Severity.Major, Category.Reliability, "src/Totals.cs", 5, "a race", "it races",
            "hold the lock", ["codex"]);
        db.RecordRound(
            Session,
            new RoundRecord("CodeReview", 1, "revise", 1, "all answered", new DateTime(2026, 9, 16)),
            [found],
            new RoundContext("SCOPE", "aaaa111", "claude-code"));
        db.RecordDecisions("s1", "CodeReview", 1, [Decisions.Accept([found], 0)]);

        using var read = new SqliteConnection(
            $"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        read.Open();
        using var one = read.CreateCommand();
        one.CommandText = "SELECT id FROM findings";

        return (long)one.ExecuteScalar()!;
    }

    /// <summary>Statements against the file, on a connection of its own — the shell's, not the product's.</summary>
    private void Execute(string sql)
    {
        using var db = new SqliteConnection(
            $"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var write = db.CreateCommand();
        write.CommandText = sql;
        write.ExecuteNonQuery();
    }

    /// <summary>
    /// `--all` rewrites the pair and does NOT touch a decision somebody already made.
    /// </summary>
    /// <remarks>
    /// The sharpest failure the plan round found, and two reviewers found it independently: a person
    /// reviews two hundred pairs, reruns `--all` to pick up a repaired walk, and an ordinary upsert
    /// takes every decision back to `-1` without a word. Asserted for a KEPT row and a DROPPED one,
    /// because both are decisions — a guard written `WHERE keep = -1` would preserve the first and
    /// quietly un-drop the second.
    /// </remarks>
    [Theory]
    [InlineData(Keep.Kept)]
    [InlineData(Keep.Dropped)]
    public void ARewrittenPairKeepsTheDecisionSomebodyMade(int decided)
    {
        var id = Seed();
        using var db = Db();
        db.RecordCollect(id, "", "collected", "", "bbbb222", "run-1", Pair);
        db.RecordKeep([new KeepDecision(id, decided)]).Should().Be(1);

        // A later run, with a repaired walk, producing a better skeleton for the same finding.
        var better = Pair with { SkeletonAfter = "method_1(var_1) { lock { var_2 = 0; } }" };
        db.RecordCollect(id, "collected", "collected", "", "cccc333", "run-2", better);

        var stored = db.Pairs(50).Should().ContainSingle().Subject;
        stored.SkeletonAfter.Should().Contain("var_2", "the pair itself is rewritten");
        stored.Keep.Should().Be(decided, "a person's decision is not the collector's to forget");
    }

    /// <summary>The finding's own collect_state, straight out of SQLite.</summary>
    private string Collected(long id)
    {
        using var db = new SqliteConnection(
            $"Data Source={Path.Combine(_dir, RoundsDb.FileName)};Pooling=False");
        db.Open();
        using var read = db.CreateCommand();
        read.CommandText = "SELECT collect_state FROM findings WHERE id = $id";
        read.Parameters.AddWithValue("$id", id);

        return (string)read.ExecuteScalar()!;
    }

    // ------------------------------------------------------------------------------------------
    // What a person wrote about a pair (story 4.2 of PLAN_a_comment_crosses_the_machine_boundary.md).
    // ------------------------------------------------------------------------------------------

    /// <summary>A collected pair, kept, carrying the given words — the ordinary starting point.</summary>
    private long KeptWith(string comment)
    {
        var id = Seed();
        using var db = Db();
        db.RecordCollect(id, "", "collected", "", "bbbb222", "run-1", Pair);
        db.RecordDecide([new CommentedDecision(id, Keep.Kept, comment)]).Refusal.Should().BeEmpty();

        return id;
    }

    /// <summary>One write carries the keep AND the words, and both read back — by name and by ordinal.</summary>
    /// <remarks>
    /// <c>Sendable</c> reads by ORDINAL, and its own docblock warns what that costs the day the SELECT
    /// is reordered: the wrong column, silently. So the comment is asserted there BY VALUE — an
    /// ordinal off by one answers the finding's title, which is text too and would pass a check that
    /// asked only whether something came back.
    /// </remarks>
    [Fact]
    public void ADecisionWritesTheKeepAndTheWordsTogether()
    {
        KeptWith("it races on the second call");
        using var db = Db();

        var page = db.Pairs(50).Should().ContainSingle().Subject;
        page.Keep.Should().Be(Keep.Kept);
        page.Comment.Should().Be("it races on the second call");
        db.Sendable(10).Should().ContainSingle().Which.Comment.Should().Be(
            "it races on the second call", "the send reads the words by ordinal, and must read THESE");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
