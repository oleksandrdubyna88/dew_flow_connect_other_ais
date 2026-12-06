using System.Globalization;
using System.Text.Json;
using CoaiMcp.Store;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Tests;

/// <summary>
/// A checkout (a folder with <c>.git</c>) that holds one small plan, and a data folder of its own: what <c>--plan-tree</c> and <c>--plan-report</c> are run over. Rounds, role jobs, consultations and
/// questions are written into the data folder's database, so the modes read what the real writers' tables hold. Temp folders only; the real home and the real data folder are never touched.
/// <para>Each event is recorded with the checkout it was made in (<c>sessions.repo_path</c>, <c>consultations.repo_path</c>, <c>role_jobs.repo</c>): this rig's own folder unless a test names
/// another, and with a commit (<c>head_sha</c>) when a test gives one. A rig made with <c>shareDataWith</c> is a second repository over the first one's data folder.</para>
/// </summary>
internal sealed class PlanTreeRig : IDisposable
{
    internal const string Feature = "plan";
    internal const string Epoch = Feature + "/epoch-1";
    internal const string Epic = Epoch + "/e1-core";
    internal const string Story = Epic + "/stories/s1-first";
    internal const string TaskOne = Story + "/tasks/t1-one";
    internal const string TaskTwo = Story + "/tasks/t2-two";
    internal const string StoryTwo = Epic + "/stories/s2-second";
    internal const string TaskThree = StoryTwo + "/tasks/t1-three";

    private readonly TempDir _repo = TempDir.For("coai-plan-tree-repo-");
    private readonly TempDir? _data;
    private readonly PlanTreeRig? _sharing;
    private int _round;

    internal PlanTreeRig(bool withSecondStory = true, PlanTreeRig? shareDataWith = null)
    {
        _sharing = shareDataWith;
        _data = shareDataWith is null ? TempDir.For("coai-plan-tree-data-") : null;
        Directory.CreateDirectory(Path.Combine(Root, ".git"));
        var files = WorkPlan.Base();
        files.Remove(WorkPlan.TaskFile);
        files[WorkPlan.TaskPath(WorkPlan.Story, "t1-one")] = WorkPlan.Task("t1-one");
        files[WorkPlan.TaskPath(WorkPlan.Story, "t2-two")] = WorkPlan.Task("t2-two");
        if (withSecondStory)
        {
            files[Epic[(Feature.Length + 1)..] + "/stories/s2-second/story.yaml"] = "id: s2-second\ntitle: Second\ndependsOn: []\n";
            files[WorkPlan.TaskPath(Epic[(Feature.Length + 1)..] + "/stories/s2-second", "t1-three")] = WorkPlan.Task("t1-three");
        }

        Write(files);
    }

    internal string Root => _repo.Path;

    internal string Data => _sharing?.Data ?? _data!.Path;

    internal string FeatureFolder => Path.Combine(Root, Feature);

    /// <summary>Writes files (paths from the feature folder, written with <c>/</c>) into the plan, replacing what is there.</summary>
    internal void Write(IReadOnlyDictionary<string, string> files)
    {
        foreach (var (path, text) in files)
        {
            var full = Path.Combine(FeatureFolder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }
    }

    internal void WriteTask(string story, string id, string extra)
    {
        Write(new Dictionary<string, string> { [WorkPlan.TaskPath(story, id)] = WorkPlan.Task(id, extra: extra) });
    }

    // ---------- the modes, as the dispatch calls them ----------

    internal (int Code, JsonElement Answer, string Err) Tree() => Mode(PlanTreeMode.Run, "--plan-tree");

    internal (int Code, JsonElement Answer, string Err) Report() => Mode(PlanReportMode.Run, "--plan-report");

    private (int Code, JsonElement Answer, string Err) Mode(Func<string[], Func<string, string?>, string, TextWriter, Action<string>, int> run, string flag)
    {
        var output = new StringWriter();
        var said = new List<string>();
        var env = new Dictionary<string, string> { ["COAI_DATA_DIR"] = Data };
        var code = run([flag, FeatureFolder, "--json"], name => env.GetValueOrDefault(name), Root, output, said.Add);
        var text = output.ToString();
        var answer = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();

        return (code, answer, string.Join('\n', said));
    }

    internal static JsonElement Item(JsonElement answer, string path) =>
        answer.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("path").GetString() == path);

    // ---------- the database ----------

    internal static string Stamp(int minute, int second = 0) => new DateTimeOffset(2026, 12, 2, 10, minute, second, TimeSpan.Zero).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    /// <summary>
    /// One round of a gate. <paramref name="resolved"/> false leaves <c>accepted</c> at -1, the value the writer leaves until <c>resolve</c> counts it. <paramref name="decided"/>, when given, is the
    /// <c>resolved_utc</c> of one accepted finding of the round, as <c>resolve</c> writes it.
    /// </summary>
    internal void Round(
        string workItem, string stage, string verdict, string started, string ended, bool resolved = true, long tokensIn = 0, long tokensOut = 0, string session = "s1", string decided = "",
        string? checkout = null, string commit = "")
    {
        RoundRow(workItem, stage, verdict, started, ended, resolved, tokensIn, tokensOut, session, checkout ?? Root, commit);
        if (decided.Length > 0)
        {
            using var db = Raw();
            Run(
                db,
                "INSERT INTO findings (round_id, ordinal, title, resolution, resolved_utc) VALUES ((SELECT MAX(id) FROM rounds), 1, 'a finding', 'accept', $at)",
                ("$at", decided));
        }
    }

    private void RoundRow(string workItem, string stage, string verdict, string started, string ended, bool resolved, long tokensIn, long tokensOut, string session, string checkout, string commit)
    {
        using var warm = RoundsDb.Open(Data, Serilog.Core.Logger.None)!;
        using var db = Raw();
        Run(
            db,
            "INSERT INTO sessions (id, repo_path, branch, opened_utc) VALUES ($s, $repo, 'b', $at) ON CONFLICT(id) DO NOTHING",
            ("$s", session), ("$repo", checkout), ("$at", started));
        Run(
            db,
            "INSERT INTO rounds (session_id, stage, number, status, verdict, started_utc, completed_utc, tokens_in, tokens_out, accepted, work_item, head_sha) "
            + "VALUES ($s, $stage, $n, 'done', $verdict, $started, $ended, $in, $out, $accepted, $item, $sha)",
            ("$s", session), ("$stage", stage), ("$n", ++_round), ("$verdict", verdict), ("$started", started), ("$ended", ended), ("$in", tokensIn), ("$out", tokensOut),
            ("$accepted", resolved ? 0 : -1), ("$item", workItem), ("$sha", commit));
    }

    /// <summary>One role job; its row is written by the real <see cref="RoleJobsTable"/>.</summary>
    internal void Job(string workItem, string state, string started, string ended, string role = "coder", string id = "", string? checkout = null)
    {
        using var db = RoundsDb.Open(Data, Serilog.Core.Logger.None)!;
        var row = new RoleJobRow(
            id.Length > 0 ? id : "r" + Guid.NewGuid().ToString("N")[..16], role, checkout ?? Root, workItem, "task.yaml", state, 1, "local", started, started, ended, ended, "m", 1, string.Empty, string.Empty,
            0, 3, false);
        RoleJobsTable.Record(db, row, []);
    }

    internal void Cons(string workItem, string started, string ended, string id = "", string? checkout = null, string commit = "")
    {
        using var warm = RoundsDb.Open(Data, Serilog.Core.Logger.None)!;
        using var db = Raw();
        Run(
            db,
            "INSERT INTO consultations (id, started_utc, ended_utc, work_item, repo_path, head_sha) VALUES ($id, $started, $ended, $item, $repo, $sha)",
            ("$id", id.Length > 0 ? id : "c" + Guid.NewGuid().ToString("N")[..8]), ("$started", started), ("$ended", ended), ("$item", workItem), ("$repo", checkout ?? Root), ("$sha", commit));
    }

    /// <summary>A consultation that had not ended ends now, as the writer closes one.</summary>
    internal void EndCons(string id, string ended)
    {
        using var db = Raw();
        Run(db, "UPDATE consultations SET ended_utc = $ended WHERE id = $id", ("$id", id), ("$ended", ended));
    }

    private SqliteConnection Raw()
    {
        var db = new SqliteConnection($"Data Source={Path.Combine(Data, RoundsDb.FileName)};Pooling=False");
        db.Open();

        return db;
    }

    private static void Run(SqliteConnection db, string sql, params (string Name, object Value)[] values)
    {
        using var write = db.CreateCommand();
        write.CommandText = sql;
        foreach (var (name, value) in values)
        {
            write.Parameters.AddWithValue(name, value);
        }

        write.ExecuteNonQuery();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _repo.Dispose();
        _data?.Dispose();
    }
}
