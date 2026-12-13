using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using CoaiMcp.Server;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S2 of <c>research/PLAN_data_folder_backup.md</c> — the one online copy of <c>coai.db</c> (D8): its inspection, the writer that commits while it is taken, the
/// scan that says there is ONE implementation, and the measurement the plan asks for (skipped unless it is given a COPY of a real database).
/// </summary>
public sealed class DatabaseSnapshotTests
{
    private const int BatchRows = 10;

    private static string Open(TempDir dir) => dir.At("coai.db");

    private static SqliteConnection Connect(string file, bool wal = false)
    {
        var db = new SqliteConnection($"Data Source={file};Pooling=False;Default Timeout=30");
        db.Open();
        if (wal)
        {
            Run(db, "PRAGMA journal_mode = WAL");
        }

        return db;
    }

    private static void Run(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Count(string file, string sql)
    {
        using var db = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;

        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A WAL database of about <paramref name="megabytes"/>, schema step 7, every row in batch 0 — the way a store looks before a writer starts.</summary>
    private static string Make(TempDir dir, int megabytes)
    {
        var file = Open(dir);
        using var db = Connect(file, wal: true);
        Run(db, "PRAGMA user_version = 7");
        Run(db, "CREATE TABLE rows (id INTEGER PRIMARY KEY, batch INTEGER NOT NULL, pad BLOB NOT NULL)");
        Run(db, "BEGIN");
        for (var i = 0; i < megabytes * 100; i++)
        {
            Run(db, "INSERT INTO rows (batch, pad) VALUES (0, zeroblob(10000))");
        }

        Run(db, "COMMIT");

        return file;
    }

    // ---------- what the copy says ----------

    [Fact]
    public void ACopyOfAHealthyDatabase_OpensIsWholeAndHasTheSourcesSchemaStep_WithNoSidecarsBesideIt()
    {
        using var dir = TempDir.For("snapshot-");
        var file = Make(dir, 2);
        var destination = dir.At("staging-coai.db");

        var outcome = DatabaseSnapshot.Take(file, destination);

        outcome.SourceUserVersion.Should().Be(7);
        outcome.Inspection.Opened.Should().BeTrue();
        outcome.Inspection.Integrity.Should().BeTrue();
        outcome.Inspection.UserVersion.Should().BeTrue();
        outcome.Inspection.Sound.Should().BeTrue();
        Count(destination, "SELECT COUNT(*) FROM rows").Should().Be(200);
        File.Exists(destination + "-wal").Should().BeFalse("the copy is in journal_mode DELETE: one file");
        File.Exists(destination + "-shm").Should().BeFalse();
        Count(destination, "PRAGMA user_version").Should().Be(7);
    }

    [Fact]
    public void TakingASnapshot_NeverChangesTheSourceFile()
    {
        using var dir = TempDir.For("snapshot-");
        var file = Make(dir, 2);
        SqliteConnection.ClearAllPools();
        var before = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));

        _ = DatabaseSnapshot.Take(file, dir.At("staging-coai.db"));

        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).Should().Be(before, "the source is opened read-only");
    }

    [Fact]
    public void ACopyWhoseSchemaStepIsNotTheExpectedOne_SaysSo()
    {
        using var dir = TempDir.For("snapshot-");
        var file = Make(dir, 1);
        var destination = dir.At("staging-coai.db");
        _ = DatabaseSnapshot.Take(file, destination);

        DatabaseSnapshot.Inspect(destination, expectedUserVersion: 8).UserVersion.Should().BeFalse();
        DatabaseSnapshot.Inspect(destination, expectedUserVersion: 7).UserVersion.Should().BeTrue();
    }

    [Fact]
    public void AFileThatIsNoDatabase_IsAnAnswer_NotAFault()
    {
        using var dir = TempDir.For("snapshot-");
        File.WriteAllText(dir.At("garbage.db"), new string('x', 5000));

        var inspection = DatabaseSnapshot.Inspect(dir.At("garbage.db"), expectedUserVersion: 7);

        inspection.Sound.Should().BeFalse();
        inspection.Opened.Should().BeFalse();
    }

    [Fact]
    public void ADamagedCopy_IsNotSound()
    {
        using var dir = TempDir.For("snapshot-");
        var file = Make(dir, 2);
        var destination = dir.At("staging-coai.db");
        _ = DatabaseSnapshot.Take(file, destination);
        var bytes = File.ReadAllBytes(destination);
        for (var at = 4096 * 3; at < 4096 * 6; at++)
        {
            bytes[at] = (byte)(bytes[at] ^ 0x5A);
        }

        File.WriteAllBytes(destination, bytes);

        DatabaseSnapshot.Inspect(destination, expectedUserVersion: 7, countRows: false).Sound.Should().BeFalse("a damaged page must not read as a verified snapshot");
    }

    // ---------- E1.S2.T3: a writer commits during the snapshot ----------

    [Fact]
    public async Task AWriterThatCommitsDuringTheSnapshot_NeverShowsInTheCopyAsAHalfTransaction()
    {
        using var dir = TempDir.For("snapshot-");
        var file = Make(dir, 60);
        var destination = dir.At("staging-coai.db");
        long committed = 0;
        using var stop = new CancellationTokenSource();
        var writer = Task.Run(() =>
        {
            using var db = Connect(file);
            for (var batch = 1; !stop.IsCancellationRequested; batch++)
            {
                Run(db, "BEGIN");
                for (var row = 0; row < BatchRows; row++)
                {
                    Run(db, $"INSERT INTO rows (batch, pad) VALUES ({batch}, zeroblob(100))");
                }

                Run(db, "COMMIT");
                Interlocked.Increment(ref committed);
            }
        });
        SpinWait.SpinUntil(() => Interlocked.Read(ref committed) >= 3, TimeSpan.FromSeconds(30)).Should().BeTrue("the writer must be running before the snapshot starts");
        var before = Interlocked.Read(ref committed);

        var outcome = DatabaseSnapshot.Take(file, destination);

        var after = Interlocked.Read(ref committed);
        stop.Cancel();
        await writer.WaitAsync(TimeSpan.FromSeconds(30));
        after.Should().BeGreaterThan(before, "the fixture proves nothing unless the writer really committed while the snapshot was being taken");
        outcome.Inspection.Opened.Should().BeTrue();
        outcome.Inspection.Integrity.Should().BeTrue("integrity_check says ok on a copy taken under a writer");
        outcome.Inspection.UserVersion.Should().BeTrue();
        var copiedBatches = Count(destination, "SELECT COUNT(DISTINCT batch) FROM rows WHERE batch > 0");
        Count(destination, "SELECT COUNT(*) FROM (SELECT batch FROM rows WHERE batch > 0 GROUP BY batch HAVING COUNT(*) <> " + BatchRows + ")")
            .Should().Be(0, "a transaction is in the copy whole or not at all");
        Count(destination, "SELECT COUNT(*) FROM rows").Should().Be(6000 + (BatchRows * copiedBatches), "the count is the rows that existed plus whole batches");
        copiedBatches.Should().BeGreaterThanOrEqualTo(before, "everything committed before the snapshot began is in it");
        // One more than the counter: a batch can be committed, and so in the snapshot, a moment before the writer counts it.
        copiedBatches.Should().BeLessThanOrEqualTo(after + 1, "nothing that was never committed is in it");
    }

    // ---------- E1.S2.T2: one implementation ----------

    [Fact]
    public void TheOnlineCopyAndTheIntegrityCheckHaveOneImplementation_InDatabaseSnapshot()
    {
        ProductionSources.FilesMentioning("BackupDatabase(").Should().BeEquivalentTo(new Dictionary<string, int> { ["src_mcp/src/Server/Backup/DatabaseSnapshot.cs"] = 1 });
        ProductionSources.FilesSpelling("integrity_check").Keys.Should().Equal("src_mcp/src/Server/Backup/DatabaseSnapshot.cs");
        ProductionSources.FilesSpelling("journal_mode = DELETE").Keys.Should().Equal("src_mcp/src/Server/Backup/DatabaseSnapshot.cs");
    }

    [Fact]
    public void TheBackfillBackupCallsTheSharedUnit_AndHasNoCopyOfItsOwn()
    {
        var backfill = ProductionSources.CodeOf("src_mcp/src/Server/Backfill/BackfillBackup.cs");

        backfill.Should().Contain("DatabaseSnapshot.Copy(").And.Contain("DatabaseSnapshot.Inspect(");
        backfill.Should().NotContain("BackupDatabase(");
    }

    [Fact]
    public void TheOneImplementationScanStillFindsAKnownCase()
    {
        ProductionSources.Joined("class A { void M(Microsoft.Data.Sqlite.SqliteConnection a, Microsoft.Data.Sqlite.SqliteConnection b) { a.BackupDatabase(b); } }")
            .Should().Contain("BackupDatabase(");
    }

    // ---------- E1.S2.T1: the measurement ----------

    /// <summary>
    /// The plan's measurement (E1.S2.T1): give it a COPY of a real <c>coai.db</c> in <c>COAI_BACKUP_MEASURE_DB</c> and it writes how long the shared unit's snapshot,
    /// its <c>integrity_check</c> and the compression took, and the compression ratio, to <c>COAI_BACKUP_MEASURE_OUT</c>. It never opens the given file for writing; it
    /// is skipped when nothing is given, so the ordinary suite measures nothing.
    /// </summary>
    [Fact]
    public void Measure_TheSnapshotOfACopyOfARealDatabase()
    {
        var given = Environment.GetEnvironmentVariable("COAI_BACKUP_MEASURE_DB") ?? string.Empty;
        var report = Environment.GetEnvironmentVariable("COAI_BACKUP_MEASURE_OUT") ?? string.Empty;
        Assert.SkipWhen(given.Length == 0 || report.Length == 0, "COAI_BACKUP_MEASURE_DB (a copy of a database) and COAI_BACKUP_MEASURE_OUT are not set");
        using var dir = TempDir.For("snapshot-measure-");
        var destination = dir.At("staging-coai.db");
        var lines = new List<string> { $"database: {new FileInfo(given).Length} bytes" };

        var watch = Stopwatch.StartNew();
        using (var source = DatabaseSnapshot.OpenReadOnly(given))
        {
            lines.Add($"open read-only: {watch.Elapsed.TotalSeconds:F3} s");
            watch.Restart();
            DatabaseSnapshot.Copy(source, destination);
            lines.Add($"BackupDatabase to a local file (journal_mode DELETE included): {watch.Elapsed.TotalSeconds:F3} s");
            watch.Restart();
            var userVersion = DatabaseSnapshot.UserVersionOf(source);
            var inspection = DatabaseSnapshot.Inspect(destination, userVersion, countRows: false);
            lines.Add($"integrity_check + user_version of the copy: {watch.Elapsed.TotalSeconds:F3} s, sound: {inspection.Sound}");
        }

        watch.Restart();
        var plainHash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(destination)));
        lines.Add($"SHA-256 of the plain copy: {watch.Elapsed.TotalSeconds:F3} s ({plainHash[..12]}…)");
        var plain = new FileInfo(destination).Length;
        foreach (var level in new[] { CompressionLevel.Fastest, CompressionLevel.Optimal, CompressionLevel.SmallestSize })
        {
            watch.Restart();
            var packed = dir.At($"coai.db.{level}.gz");
            using (var input = File.OpenRead(destination))
            using (var output = File.Create(packed))
            using (var gzip = new GZipStream(output, level))
            {
                input.CopyTo(gzip);
            }

            var size = new FileInfo(packed).Length;
            lines.Add($"gzip {level}: {watch.Elapsed.TotalSeconds:F3} s, {plain} -> {size} bytes, ratio {(double)plain / size:F2} to 1");
        }

        File.WriteAllLines(report, lines);
        lines.Should().HaveCountGreaterThan(5);
    }
}
