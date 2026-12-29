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
}
