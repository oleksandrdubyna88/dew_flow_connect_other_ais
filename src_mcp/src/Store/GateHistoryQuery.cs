using System.Globalization;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Git;
using CoaiMcp.Runners.Processes;
using Microsoft.Data.Sqlite;

namespace CoaiMcp.Store;

/// <summary>
/// The gate's own history of one piece of work — what earlier rounds rejected and why, and what the
/// implementer asked a consultant — attached to a feature review as EVIDENCE, never as proof.
/// </summary>
/// <remarks>
/// <para><b>There is no work id.</b> Sessions are repository+branch, epics live on their own branches,
/// and a squash merge makes an epic's commits unreachable from <c>main</c>. So membership is argued
/// from three rules (<see cref="GateHistoryRules"/>) over a bounded window, and every item says which
/// rule admitted it. The caller's own <c>epics[].branch</c> is the strongest association and is shown
/// first; the rest is labelled CANDIDATE.</para>
/// <para><b>Read-only, and nothing is written anywhere.</b> The connection is opened
/// <c>Mode=ReadOnly</c> like <see cref="RoundsQuery"/>'s, a missing database is never created, and
/// nothing is seeded into a session's rejections: the history is context for the reviewer, not a
/// discount for the gate.</para>
/// <para><b>A failure is one sentence, never a throw.</b> The history is one section of a round's
/// context; a database that will not open, or a base commit git cannot date, costs the reviewer that
/// section and nothing else.</para>
/// </remarks>
public static class GateHistoryQuery
{
    /// <summary>The widest <c>base..head</c> rule (a) reads; past it rule (a) is off, and said to be.</summary>
    public const int MaxCommits = 5000;

    /// <summary>How far before the base commit rules (b) and (c) look — plan §4.8, widened by the trial.</summary>
    public static readonly TimeSpan PlanWindow = TimeSpan.FromDays(90);

    /// <summary>The history, rendered for the feature review's context — at most <see cref="GateHistoryText.MaxBytes"/>.</summary>
    public static async Task<string> RenderAsync(GateHistoryAsk ask, IProcessLauncher launcher, CancellationToken ct = default) =>
        GateHistoryText.Render(await ReadAsync(ask, launcher, ct));

    /// <summary>The history itself: git first (T0 and <c>base..head</c>), then the database.</summary>
    public static Task<GateHistory> ReadAsync(GateHistoryAsk ask, IProcessLauncher launcher, CancellationToken ct = default) =>
        ReadAsync(ask, launcher, MaxCommits, ct);

    internal static async Task<GateHistory> ReadAsync(
        GateHistoryAsk ask, IProcessLauncher launcher, int maxCommits, CancellationToken ct)
    {
        var range = ask.Commits.Count > 0
            ? await NamedAsync(ask, launcher, ct)
            : await new WorkRangeReader(launcher).ReadAsync(ask.RepoPath, ask.BaseSha, ask.HeadSha, maxCommits, ct);

        return Query(ask, range);
    }

    /// <summary>
    /// The work of a feature that names its commits, newest first: git is asked only WHEN it began and ended, by two empty ranges, and when each of its
    /// branches landed. A feature that begins with the repository has no commit before it, and begins with its own first one. Without the end nothing is
    /// attached: later rounds of other work could not be told from its own.
    /// </summary>
    private static async Task<WorkRange> NamedAsync(GateHistoryAsk ask, IProcessLauncher launcher, CancellationToken ct)
    {
        var (first, last, reader) = (ask.BaseSha.Length > 0 ? ask.BaseSha : ask.Commits[^1], ask.Commits[0], new WorkRangeReader(launcher));
        var begun = await reader.ReadAsync(ask.RepoPath, first, first, 1, ct);
        var ended = await reader.ReadAsync(ask.RepoPath, last, last, 1, ct);
        var times = await reader.TimesAsync(ask.RepoPath, [.. ask.Landed.Select(one => one.Commit).Distinct(StringComparer.Ordinal)], ct);

        return !ended.TimeKnown ? ended
            : begun with { Commits = ask.Commits.ToHashSet(StringComparer.Ordinal), Until = ended.BaseTime, BranchUntil = LastOfEach(ask.Landed, times) };
    }

    /// <summary>The last landing of each branch. A branch whose time git did not say is bound by the end of the whole feature.</summary>
    private static Dictionary<string, DateTimeOffset> LastOfEach(IReadOnlyList<(string Branch, string Commit)> landed, IReadOnlyDictionary<string, DateTimeOffset> times) =>
        landed.Where(one => times.ContainsKey(one.Commit))
            .GroupBy(one => one.Branch.Trim(), StringComparer.Ordinal)
            .ToDictionary(branch => branch.Key, branch => branch.Max(one => times[one.Commit]), StringComparer.Ordinal);

    /// <summary>The history for a range already read from git.</summary>
    public static GateHistory Query(GateHistoryAsk ask, WorkRange range)
    {
        if (!range.TimeKnown)
        {
            return GateHistory.Failed($"Gate history unavailable: {OneLine(range.Trouble)}");
        }

        var file = Path.Combine(ask.DataDir, RoundsDb.FileName);

        return File.Exists(file)
            ? Guarded(file, ask, range)
            : GateHistory.Failed($"Gate history unavailable: there is no rounds database at {file}.");
    }

    /// <remarks>
    /// ANY exception, as <see cref="RoundsDb.Open"/> catches any: the contract is that a history which
    /// cannot be read changes nothing about the round, and a malformed file or a locked one throws
    /// types nobody would think to list. The sentence carries the reason so it is not a silent loss.
    /// </remarks>
    private static GateHistory Guarded(string file, GateHistoryAsk ask, WorkRange range)
    {
        try
        {
            using var db = new SqliteConnection($"Data Source={file};Pooling=False;Mode=ReadOnly;Default Timeout=5");
            db.Open();

            return Read(db, ask, WorkOf(ask, range));
        }
        catch (Exception e)
        {
            return GateHistory.Failed($"Gate history unavailable: the rounds database could not be read ({OneLine(e.Message)}).");
        }
    }

    private static GateHistoryWork WorkOf(GateHistoryAsk ask, WorkRange range) => new(
        range,
        GateHistoryRules.EpicBranchesOf(ask.EpicBranches),
        PlanHeading.Of(ask.PlanText),
        Stamp(range.BaseTime),
        Stamp(range.BaseTime - PlanWindow),
        Stamp(range.Until));

    private static GateHistory Read(SqliteConnection db, GateHistoryAsk ask, GateHistoryWork work)
    {
        var rounds = Rounds(db, work.WideSince);
        var ours = GateHistoryRules.SameRepositoryAmong(rounds.Select(r => r.RepoPath), ask.RepoPath);
        var inWindow = rounds
            .Where(r => r.SessionId != ask.ExcludeSessionId && ours.Contains(r.RepoPath))
            .Select(r => (Row: r, Admission: GateHistoryRules.Admit(r, work)))
            .ToList();
        var attached = Ordered(inWindow.Where(r => r.Admission != Admission.None).Select(r => Attached(r.Row, r.Admission)));
        var found = attached.SelectMany(round => Rejections(db, round)).ToList();

        return new GateHistory(
            string.Empty,
            attached,
            Deduplicated(found),
            found.Count,
            Consultations(db, ask, work),
            inWindow.Count(r => r.Admission == Admission.None && string.CompareOrdinal(r.Row.StartedUtc, work.Since) >= 0),
            Notes(ask, work));
    }

    /// <summary>Epics first, then plan rounds before code, then newest first.</summary>
    private static List<AttachedRound> Ordered(IEnumerable<AttachedRound> rounds) =>
        [.. rounds
            .OrderBy(r => r.FromAnEpic ? 0 : 1)
            .ThenBy(r => r.Stage == nameof(Stage.PlanReview) ? 0 : 1)
            .ThenByDescending(r => r.StartedUtc, StringComparer.Ordinal)
            .ThenByDescending(r => r.Number)];

    private static AttachedRound Attached(CandidateRound r, Admission admission) =>
        new(r.Id, r.SessionId, r.Branch, r.Stage, r.Number, r.Subject, r.StartedUtc, admission);

    /// <summary>
    /// The same remark rejected again is shown once, counted, with its NEWEST reason.
    /// </summary>
    /// <remarks>
    /// "The same remark" is the gate's own wording test, <see cref="TextSimilarity.SameRemark"/>, over
    /// the title — within one file, because the line a remark was anchored to moves from round to round
    /// while the disagreement stays. The rejections arrive already in display order, newest first, so
    /// the first of a group is the one kept.
    /// </remarks>
    private static List<HistoryRejection> Deduplicated(List<HistoryRejection> ordered)
    {
        var kept = new List<HistoryRejection>();
        foreach (var rejection in ordered)
        {
            var at = kept.FindIndex(k => SameRejection(k, rejection));
            if (at < 0)
            {
                kept.Add(rejection);
                continue;
            }

            kept[at] = kept[at] with { Times = kept[at].Times + 1 };
        }

        return kept;
    }

    private static bool SameRejection(HistoryRejection a, HistoryRejection b) =>
        string.Equals(a.File.Replace('\\', '/'), b.File.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
        && TextSimilarity.SameRemark(a.Title, b.Title);

    private static List<string> Notes(GateHistoryAsk ask, GateHistoryWork work)
    {
        var notes = new List<string>();
        if (!work.Range.CommitsKnown)
        {
            notes.Add($"Rule (a) is off: {OneLine(work.Range.Trouble)}");
        }

        if (!work.Heading.Known)
        {
            notes.Add("Rule (c) is off: the plan has no '# ' heading to match a plan round by.");
        }

        return [.. notes, .. TrunkNote(GateHistoryRules.TrunksNamed(ask.EpicBranches))];
    }

    private static IEnumerable<string> TrunkNote(IReadOnlyList<string> trunks) => trunks.Count == 0
        ? []
        : [$"Not treated as epic branches: {string.Join(", ", trunks)} — every piece of work passes through them, so they tie nothing to this one."];

    // ----------------------------------------------------------------------------------------------
    // SQL — every value bound, every column read by name.
    // ----------------------------------------------------------------------------------------------

    private static List<CandidateRound> Rounds(SqliteConnection db, string since)
    {
        using var read = db.CreateCommand();
        // The opening of the plan text only: rule (c) reads its first line, and a plan is tens of KB. No heading is as long as this; one that is cut matches nothing.
        read.CommandText = """
            SELECT r.id, r.session_id, r.stage, r.number, r.subject, r.started_utc, r.head_sha,
                   substr(r.plan_text, 1, 4000) AS plan_opening,
                   COALESCE(s.repo_path, '') AS repo_path, COALESCE(s.branch, '') AS branch
            FROM rounds r LEFT JOIN sessions s ON s.id = r.session_id
            WHERE r.started_utc >= $since
            ORDER BY r.started_utc DESC, r.id DESC
            """;
        read.Parameters.AddWithValue("$since", since);
        using var rows = read.ExecuteReader();
        var found = new List<CandidateRound>();
        while (rows.Read())
        {
            found.Add(new CandidateRound(
                Columns.Id(rows, "id"), Columns.Text(rows, "session_id"), Columns.Text(rows, "repo_path"),
                Columns.Text(rows, "branch"), Columns.Text(rows, "stage"), Columns.Number(rows, "number"),
                Columns.Text(rows, "subject"), Columns.Text(rows, "started_utc"), Columns.Text(rows, "head_sha"),
                Columns.Text(rows, "plan_opening")));
        }

        return found;
    }

    private static List<HistoryRejection> Rejections(SqliteConnection db, AttachedRound round)
    {
        using var read = db.CreateCommand();
        read.CommandText = """
            SELECT severity, category, file, line, title, reason FROM findings
            WHERE round_id = $round AND resolution = 'reject'
            ORDER BY ordinal
            """;
        read.Parameters.AddWithValue("$round", round.Id);
        using var rows = read.ExecuteReader();
        var found = new List<HistoryRejection>();
        while (rows.Read())
        {
            found.Add(new HistoryRejection(
                round, Columns.Text(rows, "severity"), Columns.Text(rows, "category"), Columns.Text(rows, "file"),
                Columns.Number(rows, "line"), Columns.Text(rows, "title"), Columns.Text(rows, "reason")));
        }

        return found;
    }

    private static List<HistoryConsultation> Consultations(SqliteConnection db, GateHistoryAsk ask, GateHistoryWork work)
    {
        var candidates = CandidateConsultations(db, work.WideSince);
        var ours = GateHistoryRules.SameRepositoryAmong(candidates.Select(c => c.RepoPath), ask.RepoPath);

        return [.. candidates
            .Where(c => ours.Contains(c.RepoPath))
            .Select(c => (Row: c, Admission: GateHistoryRules.Admit(c, work)))
            .Where(c => c.Admission != Admission.None)
            .Select(c => new HistoryConsultation(
                c.Row.Kind, c.Row.Branch, c.Row.Status, c.Row.Outcome, c.Row.StartedUtc, c.Row.Problem, c.Row.Advice, c.Admission))
            .OrderBy(c => c.FromAnEpic ? 0 : 1)
            .ThenByDescending(c => c.StartedUtc, StringComparer.Ordinal)];
    }

    /// <remarks>
    /// Asked of the schema first, as <see cref="RoundsQuery"/> asks: this read is read-only and cannot
    /// migrate, and a file last written by an older binary may have no consultations table, no
    /// <c>outcome</c> (step 9) or no <c>kind</c> (step 15). Absent reads as the column's own default.
    /// </remarks>
    private static List<CandidateConsultation> CandidateConsultations(SqliteConnection db, string since)
    {
        if (!RoundsQuery.HasColumn(db, "consultations", "branch"))
        {
            return [];
        }

        using var read = db.CreateCommand();
        read.CommandText = ConsultationsShape(db);
        read.Parameters.AddWithValue("$since", since);
        using var rows = read.ExecuteReader();
        var found = new List<CandidateConsultation>();
        while (rows.Read())
        {
            found.Add(new CandidateConsultation(
                Columns.Text(rows, "repo_path"), Columns.Text(rows, "branch"), Columns.Text(rows, "head_sha"),
                Columns.Text(rows, "kind"), Columns.Text(rows, "status"), Columns.Text(rows, "outcome"),
                Columns.Text(rows, "started_utc"), Columns.Text(rows, "problem"), Columns.Text(rows, "advice")));
        }

        return found;
    }

    /// <summary>The newest shape this file has, asked rather than assumed — the steps are ordered, so one column each tells.</summary>
    private static string ConsultationsShape(SqliteConnection db) =>
        RoundsQuery.HasColumn(db, "consultations", "kind") ? SqlConsultationsKinded
        : RoundsQuery.HasColumn(db, "consultations", "outcome") ? SqlConsultationsEnded
        : SqlConsultationsPlain;

    /// <summary>
    /// The candidate consultations, in the three shapes a database can be in — written out, not composed.
    /// </summary>
    /// <remarks>
    /// <para>Three literals for the reason <see cref="RoundsQuery"/>'s consultations page has four: one
    /// text with the optional columns spliced in reads as SQL built at runtime to every scanner and to a
    /// person skimming — it was flagged as exactly that (SonarCloud S2077, on the pull request) although
    /// only constants were ever interpolated — and a query that needs a paragraph to prove it is safe
    /// costs more than the duplicated lines that need none.</para>
    /// <para>Three rather than four, because the steps are ORDERED: <c>kind</c> (step 15) is appended
    /// after <c>outcome</c> (step 9), so a file with <c>kind</c> has <c>outcome</c>. The missing columns
    /// are substituted as what they mean — nobody recorded a verdict, and before the kinds every
    /// consultation was an agent that was stuck. They differ only in those two tokens; a change to one
    /// must be made to all three.</para>
    /// </remarks>
    private const string SqlConsultationsKinded = """
        SELECT repo_path, branch, head_sha, status, started_utc, problem, advice, outcome, kind
        FROM consultations WHERE started_utc >= $since
        """;

    /// <summary>The same read against a file written before a consultation could say what it was for.</summary>
    private const string SqlConsultationsEnded = """
        SELECT repo_path, branch, head_sha, status, started_utc, problem, advice, outcome, 'stuck' AS kind
        FROM consultations WHERE started_utc >= $since
        """;

    /// <summary>And against one written before a consultation could be said to have ended at all.</summary>
    private const string SqlConsultationsPlain = """
        SELECT repo_path, branch, head_sha, status, started_utc, problem, advice, '' AS outcome, 'stuck' AS kind
        FROM consultations WHERE started_utc >= $since
        """;

    /// <summary>An instant as the store writes one (<c>"O"</c>, UTC), so text comparison orders it.</summary>
    internal static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private static string OneLine(string text) =>
        string.Join(' ', text.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
}
