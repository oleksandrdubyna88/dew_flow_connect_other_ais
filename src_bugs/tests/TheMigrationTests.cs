using System.Diagnostics;
using System.Globalization;
using CoaiMcp.Storage;
using CoaiMcp.Tests;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// A database written by step 1 ONLY — the shape the first host has — is carried forward.
/// </summary>
/// <remarks>
/// <para><b>A fresh file proves nothing.</b> Every step runs on it in order and the result looks
/// right whether or not the migration can handle a file that already has the tables. The file the
/// field has was made by a build that ran the schema as one statement and never stamped it:
/// tables present, <c>user_version = 0</c>. That is what these tests migrate.</para>
/// <para>The fixture that writes that shape is the frozen step 1 (<see cref="TheSchemaIsFrozenTests"/>),
/// through a plain connection that runs no migration on its way in.</para>
/// </remarks>
public sealed class TheMigrationTests : IDisposable
{
    private readonly string _dir =
        TempDir.For("coai-migrate-").Path;

    private const string TheOldBuildsKeyValue = "deadbeefcafef00d";

    private static readonly KeyId TheOldBuildsKey = new(TheOldBuildsKeyValue);

    public TheMigrationTests() => Directory.CreateDirectory(_dir);

    private string DbPath => Path.Combine(_dir, "coai-bugs.db");

    /// <summary>
    /// Writes a file exactly as the deployed <c>bugs-v0.1.0</c> left it: the released tables, one key
    /// that build issued, and <c>user_version = 0</c>.
    /// </summary>
    /// <remarks>Shared with the scenario over the real binary, which migrates the same shape.</remarks>
    internal static void WriteAFileFromStepOneOnly(string path)
    {
        TestSql.Run(path, File.ReadAllText(TheSchemaIsFrozenTests.FixturePath));
        TestSql.Run(
            path,
            $"INSERT INTO api_keys (id, key_hash, created_utc, note) VALUES ('{TheOldBuildsKeyValue}', "
            + "'a-hash-the-old-build-wrote', '2026-09-17T00:00:00Z', 'issued before the migration')");
        TestSql.Scalar(path, "PRAGMA user_version").Should().Be(
            "0", "the fixture must reproduce the field: the released build never stamped the file");
    }

    /// <summary>
    /// Step 5 reaches BOTH tables, and a pair written before it reads back as having no comment.
    /// </summary>
    /// <remarks>
    /// <para>The two halves of the promise that makes this column safe to add to a running host.
    /// <c>ADD COLUMN</c> with a constant default rewrites no rows in SQLite, so every pair already
    /// in quarantine answers the empty string — which is exactly <i>no comment</i>, indistinguishable
    /// from a new pair nobody wrote about, and no reader anywhere needs a null check.</para>
    /// <para>And on BOTH tables in one step: a comment that survived quarantine and vanished at
    /// promotion would be the corpus losing the only words a person wrote, at the very moment
    /// somebody decided the pair was worth keeping.</para>
    /// </remarks>
    [Fact]
    public void StepFiveGivesBothTablesAComment_AndTheRowsAlreadyThereReadAsHavingNone()
    {
        WriteAFileFromStepOneOnly(DbPath);
        TestSql.Run(
            DbPath,
            "INSERT INTO quarantine (entry_id, language, skeleton_before, skeleton_after, "
            + "received_utc, key_id) VALUES ('older-than-comments', 'CSharp', 'method_1() { }', "
            + $"'method_1() {{ lock (var_1) {{ }} }}', '2026-09-17T00:00:00Z', '{TheOldBuildsKeyValue}')");
        TestSql.Run(
            DbPath,
            "INSERT INTO corpus (entry_id, language, skeleton_before, skeleton_after, promoted_utc) "
            + "VALUES ('promoted-before-comments', 'CSharp', 'method_2() { }', "
            + "'method_2() { lock (var_1) { } }', '2026-09-17T00:00:00Z')");

        using (Corpus.Open(DbPath))
        {
            // Opened and closed: the migration is the open.
        }

        foreach (var table in (string[])["quarantine", "corpus"])
        {
            TestSql.Column(DbPath, $"SELECT name FROM pragma_table_info('{table}')")
                .Should().Contain("comment", $"a comment must survive being promoted, so {table} holds one");
        }

        TestSql.Scalar(DbPath, "SELECT comment FROM quarantine WHERE entry_id = 'older-than-comments'")
            .Should().BeEmpty("no row is rewritten, and an absent comment is the empty string");
        TestSql.Scalar(DbPath, "SELECT comment FROM corpus WHERE entry_id = 'promoted-before-comments'")
            .Should().BeEmpty("and the same holds for what the corpus was already keeping");
        TestSql.Scalar(DbPath, "SELECT COUNT(*) FROM quarantine").Should().Be(
            "1", "an ALTER with a constant default rewrites no rows, so nothing is lost or doubled");
    }

    [Fact]
    public void TheKeyTheOldBuildIssuedSurvivesReadsAsNeverUsedAndCanBeRevoked()
    {
        WriteAFileFromStepOneOnly(DbPath);
        var clock = new FrozenClock(new DateTimeOffset(2026, 9, 17, 12, 0, 0, TimeSpan.Zero));

        using var corpus = Corpus.Open(DbPath);

        corpus.UsageOf(TheOldBuildsKey).Should().Be(
            new Usage.Known(new SubmissionCount(0), new LastSeen.Never()), "a row the old build wrote reads as never used, not as a blank");
        corpus.Revoke(TheOldBuildsKey, Audit.By(AdminId.Cli, clock)).Should().BeOfType<Revoked.Now>();
        corpus.AuditTrail(10).Should().ContainSingle().Which.Target.Should().Be(TheOldBuildsKey);
    }

    /// <summary>
    /// Two openers racing on the field's file both succeed, and the file is whole.
    /// </summary>
    /// <remarks>
    /// <para>The defect a code round traced: two openers both read <c>user_version = 0</c>, both run
    /// step 1, and the second then fails step 2's <c>ALTER</c> with <c>duplicate column name</c> —
    /// and because its own step-1 transaction had already set the version BACK to 1, the file is left
    /// at version 1 with the column present, so every later open fails the same way and the service
    /// cannot start on the field's database. The service and a one-shot starting together is exactly
    /// how it happens.</para>
    /// <para>Serialised by the runner taking an IMMEDIATE transaction and reading the version while
    /// holding it, so the second opener waits and then sees the version the first one left. Ten
    /// rounds on ten fresh files, released by a barrier: a race the scheduler is left to arrange is a
    /// race the scheduler may hide.</para>
    /// </remarks>
    [Fact]
    public void TwoOpenersRacingOnTheFieldsFile_BothSucceedAndTheFileIsWhole()
    {
        for (var round = 0; round < 10; round++)
        {
            var path = Path.Combine(_dir, $"race-{round}.db");
            WriteAFileFromStepOneOnly(path);
            var failures = new System.Collections.Concurrent.ConcurrentBag<Exception>();
            using var gate = new Barrier(2);
            var openers = Enumerable.Range(0, 2).Select(_ => new Thread(() =>
            {
                gate.SignalAndWait();
                try
                {
                    Corpus.Open(path).Dispose();
                }
                catch (Exception e)
                {
                    failures.Add(e);
                }
            })).ToList();
            openers.ForEach(opener => opener.Start());
            openers.ForEach(opener => opener.Join());

            failures.Should().BeEmpty(
                $"round {round}: both openers must migrate or wait, never fail — "
                + $"got: {string.Join(" | ", failures.Select(failure => failure.Message))}");
            TestSql.Scalar(path, "PRAGMA user_version").Should().Be(
                CorpusSchema.Steps.Length.ToString(CultureInfo.InvariantCulture), $"round {round}");
            TestSql.Column(path, "SELECT name FROM pragma_table_info('api_keys')")
                .Count(column => column == "last_seen_month")
                .Should().Be(1, $"round {round}: the column exists exactly once");
        }
    }

    public void Dispose() => Scratch.Delete(_dir);
}
