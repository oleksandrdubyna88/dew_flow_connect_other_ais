using System.Security.Cryptography;
using CoaiMcp.Server;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Tests;

/// <summary>What the backup tests of E1.S4 to E1.S6 share: settings built the way the product reads them, a seeded data folder, a series, and a worker run in this process.</summary>
internal static class BackupKit
{
    public static readonly BackupVolume SharedVolume = new("linux", "/", "ext4", "1:1");

    public static readonly BackupVolume OtherVolume = new("linux", "/mnt/other", "ext4", "2:2");

    public static BackupFolderSeams Seams(Func<string, BackupVolume>? volumeOf = null, TimeSpan? bound = null) =>
        new(bound ?? TimeSpan.FromSeconds(10), volumeOf ?? (_ => SharedVolume));

    public static BackupSettings Settings(string data, string folder, int kbps = 0, string? schedule = null)
    {
        var env = new Dictionary<string, string?>
        {
            ["COAI_DATA_DIR"] = data,
            [BackupKeys.Directory] = folder.Length == 0 ? null : folder,
            [BackupKeys.MaxKbps] = kbps == 0 ? null : kbps.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [BackupKeys.Schedule] = schedule,
        };

        return BackupSettings.Read(name => env.GetValueOrDefault(name)) is BackupSettingsRead.Usable usable
            ? usable.Settings
            : throw new InvalidOperationException("the test settings were refused");
    }

    public static void Put(string data, string relative, string text)
    {
        var file = Path.Combine(data, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>A small data folder: a few sessions, a ledger, a prompt, a finished and a running role job, and things that are never in a backup.</summary>
    public static void Seed(string data, bool compressibleDatabase = true)
    {
        Put(data, "sessions/a.json", "{\"a\":1}");
        Put(data, "sessions/b.json", "{\"b\":2}");
        Put(data, "usage.jsonl", "{\"u\":1}\n");
        Put(data, "prompts/p.md", "prompt");
        Put(data, "roles/jobs/r20261201000000-0123abcd/job.json", "{\"state\":\"succeeded\"}");
        Put(data, "roles/jobs/r20261201000000-0123abcd/result.json", "{}");
        Put(data, "roles/jobs/r20261201000000-0123abcd/lease", "claim");
        Put(data, "roles/jobs/r20261201000001-0123abce/job.json", "{\"state\":\"running\"}");
        Put(data, "keys/claude/k1", "SECRET");
        Put(data, "servers/s", "SECRET");
        Put(data, "settings.json", "{}");
        MakeDatabase(Path.Combine(data, "coai.db"), compressibleDatabase);
    }

    public static void MakeDatabase(string file, bool compressible)
    {
        using var db = new SqliteConnection($"Data Source={file};Pooling=False;Default Timeout=30");
        db.Open();
        Run(db, "PRAGMA journal_mode = WAL");
        Run(db, "PRAGMA user_version = 7");
        Run(db, "CREATE TABLE rows (id INTEGER PRIMARY KEY, pad BLOB NOT NULL)");
        Run(db, "BEGIN");
        for (var i = 0; i < 40; i++)
        {
            Run(db, compressible ? "INSERT INTO rows (pad) VALUES (zeroblob(8000))" : "INSERT INTO rows (pad) VALUES (randomblob(8000))");
        }

        Run(db, "COMMIT");
        Run(db, "PRAGMA wal_checkpoint(TRUNCATE)");
    }

    private static void Run(SqliteConnection db, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>Starts a series in the folder of <paramref name="settings"/> (same-volume allowed: a test folder is on the data's own disk).</summary>
    public static async Task<string> StartSeries(BackupSettings settings, BackupFolderSeams? seams = null)
    {
        var answer = await BackupSeries.StartNewAsync(settings, new BackupLayout(settings.DataDir), true, seams ?? Seams(), TimeProvider.System, CancellationToken.None);

        return answer is BackupSeriesAnswer.Started started ? started.Id : throw new InvalidOperationException($"no series: {answer}");
    }

    public static BackupWorkerOptions Options(BackupSettings settings, string runId, BackupWorkerSeams? seams = null, BackupFolderSeams? folder = null) =>
        new(settings, runId, TimeProvider.System, folder ?? Seams(), TimeSpan.FromMilliseconds(200))
        {
            Seams = seams ?? new BackupWorkerSeams(IsCurrent: () => true, KnownDead: _ => true),
        };

    public static async Task<BackupWorkerResult> Work(BackupSettings settings, string runId, BackupWorkerSeams? seams = null) =>
        await BackupWorker.RunAsync(Options(settings, runId, seams), CancellationToken.None);

    public static string Id(int minute) => $"2026-12-01T10-{minute:00}-00Z";

    public static string Sha(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));

    public static string DatedFolder(BackupSettings settings, string id) => Path.Combine(settings.Home, id);

    /// <summary>The restore points of the home, newest first.</summary>
    public static IReadOnlyList<string> Points(BackupSettings settings) =>
        [.. BackupRestorePoints.Ids(settings.Home).Where(id => BackupRestorePoints.Read(settings.Home, id).Point is not null)];

    /// <summary>The files of a restore point with their paths relative to its <c>data</c> folder, <c>/</c> between parts.</summary>
    public static IReadOnlyList<string> FilesOf(BackupSettings settings, string id) =>
    [
        .. Directory.EnumerateFiles(Path.Combine(settings.Home, id, "data"), "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Path.Combine(settings.Home, id, "data"), file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal),
    ];

    /// <summary>The sound restore point <paramref name="id"/> of the home.</summary>
    public static BackupRestorePoint PointOf(BackupSettings settings, string id) =>
        BackupRestorePoints.Read(settings.Home, id).Point ?? throw new InvalidOperationException($"{id} is not a restore point");

    /// <summary>Waits, in small steps, until <paramref name="condition"/> holds; a test that never gets there fails with <paramref name="what"/>.</summary>
    public static async Task Eventually(Func<bool> condition, string what, int seconds = 30)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException($"gave up waiting for: {what}");
            }

            await Task.Delay(20);
        }
    }

    /// <summary>The environment a <c>--backup</c> invocation reads, as a function: the data folder, the backup folder and whatever else a test names.</summary>
    public static Func<string, string?> Env(string data, string folder, params (string Name, string Value)[] more)
    {
        var values = new Dictionary<string, string?> { ["COAI_DATA_DIR"] = data };
        if (folder.Length > 0)
        {
            values[BackupKeys.Directory] = folder;
        }

        foreach (var (name, value) in more)
        {
            values[name] = value;
        }

        return name => values.GetValueOrDefault(name);
    }

    /// <summary>A worker host that runs the real worker in this process.</summary>
    public sealed class InProcessHost(BackupSettings settings, BackupWorkerSeams? seams = null) : IBackupWorkerHost
    {
        public int Starts { get; private set; }

        public async Task<int> RunAsync(BackupWorkerLaunch launch, CancellationToken ct)
        {
            Starts++;
            var result = await BackupWorker.RunAsync(Options(settings, launch.RunId, seams ?? new BackupWorkerSeams(KnownDead: _ => true)), ct);

            return result.Ok ? 0 : 74;
        }
    }
}
