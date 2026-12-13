using System.Globalization;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Server;

/// <summary>What a copy of the database said when it was opened and checked.</summary>
/// <param name="Opened">The copy opens read-only and could be read.</param>
/// <param name="Integrity"><c>PRAGMA integrity_check</c> answers <c>ok</c> on the copy.</param>
/// <param name="UserVersion">The copy's <c>user_version</c> is the one that was expected.</param>
/// <param name="Rows">The row count of every table, or empty when the rows were not asked for.</param>
internal sealed record SnapshotInspection(bool Opened, bool Integrity, bool UserVersion, SortedDictionary<string, long> Rows)
{
    /// <summary>The copy opens, is whole and is the schema version that was asked for.</summary>
    public bool Sound => Opened && Integrity && UserVersion;

    public static SnapshotInspection Unreadable { get; } = new(false, false, false, []);
}

/// <summary>A snapshot taken to a file: the schema version of the source it came from, and what the copy said when it was checked.</summary>
internal sealed record DatabaseSnapshotResult(long SourceUserVersion, SnapshotInspection Inspection);

/// <summary>
/// The one online copy of <c>coai.db</c> (E1.S2 of <c>research/PLAN_data_folder_backup.md</c>, D8) — taken out of <see cref="BackfillBackup"/> so that
/// <c>--backfill-authors</c> and the scheduled backup call the same code, and a fix to one is a fix to both.
/// </summary>
/// <remarks>
/// <para><b>Online backup, not a file copy.</b> A copy of <c>coai.db</c> + <c>-wal</c> + <c>-shm</c> made while another server writes can catch them
/// mid-checkpoint — a copy that opens and is wrong. SQLite's backup API reads one consistent snapshot, uncheckpointed WAL rows included, while the
/// writers carry on: the source's read lock is held for the length of the copy, and a WAL writer is not blocked by a reader.</para>
/// <para><b>The copy is WAL-free.</b> The source is in WAL mode and a copy would be too; a read-only open of it would then make a <c>-wal</c> and a
/// <c>-shm</c> beside it. One file is what a backup should be, so the copy is switched to <c>journal_mode = DELETE</c>.</para>
/// <para><b>What is checked</b> (<see cref="Inspect"/>): the copy opens read-only, <c>integrity_check</c> says <c>ok</c>, its <c>user_version</c> is the
/// source's. Counting every table's rows is a second full scan, so it is asked for by the caller that compares counts and left out of the scheduled backup.</para>
/// </remarks>
internal static class DatabaseSnapshot
{
    // PRAGMAs take no bound parameter, so each one is a whole constant statement — nothing is ever joined onto a statement's text.
    public const string DataVersionSql = "PRAGMA data_version";
    public const string UserVersionSql = "PRAGMA user_version";
    private const string IntegritySql = "PRAGMA integrity_check";

    /// <summary>The count recorded for a table whose name was never put into SQL (see <see cref="IsPlainName"/>); no real count is negative, so it equals nothing.</summary>
    public const long NotCounted = -1;

    /// <summary>
    /// The whole snapshot as a backup run takes it: the source opened on a connection of its own, read-only; the online copy into
    /// <paramref name="destination"/>; the copy checked against the source's <c>user_version</c>. The caller names the destination and removes it — a
    /// refused copy is left where it is, because nothing here deletes.
    /// </summary>
    public static DatabaseSnapshotResult Take(string databaseFile, string destination) => TakeBound(databaseFile, destination, static () => true)!;

    /// <summary>
    /// <see cref="Take"/> with a check between the open and the copy: <paramref name="sourceIsVerified"/> is asked once the connection has read from its file, and when it says no
    /// nothing is copied and the answer is null. The caller that holds a verified handle to the file uses it to show SQLite did not follow a swapped-in link.
    /// </summary>
    public static DatabaseSnapshotResult? TakeBound(string databaseFile, string destination, Func<bool> sourceIsVerified)
    {
        using var source = OpenReadOnly(databaseFile);
        var userVersion = UserVersionOf(source);
        if (!sourceIsVerified())
        {
            return null;
        }

        Copy(source, destination);

        return new DatabaseSnapshotResult(userVersion, Inspect(destination, userVersion, countRows: false));
    }

    /// <summary>A read-only connection: it cannot migrate and cannot write; a reader that held a snapshot open would pin the write-ahead log, so none is left open.</summary>
    public static SqliteConnection OpenReadOnly(string databaseFile)
    {
        var connection = new SqliteConnection($"Data Source={databaseFile};Mode=ReadOnly;Pooling=False;Default Timeout=5");
        connection.Open();

        return connection;
    }

    /// <summary>SQLite's online backup of <paramref name="source"/> into a NEW file, and the copy left in <c>journal_mode = DELETE</c>.</summary>
    public static void Copy(SqliteConnection source, string destination)
    {
        using var copy = new SqliteConnection($"Data Source={destination};Pooling=False");
        copy.Open();
        source.BackupDatabase(copy);

        using var mode = copy.CreateCommand();
        mode.CommandText = "PRAGMA journal_mode = DELETE";
        mode.ExecuteNonQuery();
    }

    /// <summary>
    /// Opens the copy read-only and checks it. Never throws for a copy that is damaged or is no database at all — that is an answer
    /// (<see cref="SnapshotInspection.Unreadable"/>), not a fault.
    /// </summary>
    public static SnapshotInspection Inspect(string copy, long expectedUserVersion, bool countRows = true)
    {
        try
        {
            using var db = new SqliteConnection($"Data Source={copy};Mode=ReadOnly;Pooling=False");
            db.Open();

            return new SnapshotInspection(true, Text(db, IntegritySql) == "ok", Number(db, UserVersionSql) == expectedUserVersion, countRows ? TableRows(db) : []);
        }
        catch (SqliteException)
        {
            return SnapshotInspection.Unreadable;
        }
    }

    /// <summary>Whether the file opens read-only as a database and its <c>integrity_check</c> says <c>ok</c>. A file that is no database is an answer (false), not a fault.</summary>
    public static bool IsWhole(string file)
    {
        try
        {
            using var db = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");
            db.Open();

            return Text(db, IntegritySql) == "ok";
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    public static long UserVersionOf(SqliteConnection db) => Number(db, UserVersionSql);

    public static long Number(SqliteConnection db, string sql)
    {
        using var read = db.CreateCommand();
        read.CommandText = sql;

        return Convert.ToInt64(read.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string Text(SqliteConnection db, string sql)
    {
        using var read = db.CreateCommand();
        read.CommandText = sql;

        return Convert.ToString(read.ExecuteScalar(), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>The row count of every table; the list is <c>sqlite_master</c>'s, never a hand-kept one.</summary>
    public static SortedDictionary<string, long> TableRows(SqliteConnection db)
    {
        var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var table in Tables(db))
        {
            counts[table] = IsPlainName(table) ? CountOf(db, table) : NotCounted;
        }

        return counts;
    }

    /// <summary>
    /// A table name that is safe to put between double quotes without thinking: ASCII letters, digits and underscores, not starting with a digit. Every
    /// table of the store is one. A name that is not — one an attacker or a bug put into <c>sqlite_master</c> — is never put into SQL.
    /// </summary>
    private static bool IsPlainName(string name) =>
        name.Length > 0 && !char.IsAsciiDigit(name[0]) && name.All(letter => letter == '_' || char.IsAsciiLetterOrDigit(letter));

    /// <summary>The one statement here that carries a name. Callers pass only a name <see cref="IsPlainName"/> accepted.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security", "S2077:Formatting SQL queries is security-sensitive",
        Justification = "The identifier comes from sqlite_master of the store being backed up, has passed the strict identifier check (ASCII letters, digits, underscore; no leading digit), and is quoted per SQLite rules; SQLite cannot bind an identifier as a parameter")]
    private static long CountOf(SqliteConnection db, string plainTable)
    {
        using var count = db.CreateCommand();
        count.CommandText = $"SELECT COUNT(*) FROM \"{plainTable}\"";

        return Convert.ToInt64(count.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static List<string> Tables(SqliteConnection db)
    {
        using var read = db.CreateCommand();
        read.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        using var rows = read.ExecuteReader();
        var names = new List<string>();
        while (rows.Read())
        {
            names.Add(rows.GetString(0));
        }

        return names;
    }
}
