using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What a row of <c>--gates-json</c> says beside the common fields when its gate is <c>manual</c>. <c>Answers</c> counts each answer of a sent round.</summary>
public sealed record ManualRowPart(
    string Record, string Kind, int Round, int Tests, string? Target = null, string? Version = null, IReadOnlyDictionary<string, int>? Answers = null, string? ReplaceReason = null,
    string? Issue = null);

/// <summary>A piece of work whose checks are not all in a round: the ones that come after a release, or the ones left open when the agent closed it.</summary>
public sealed record ManualFeature(
    string Record, string RepoName, string Branch, DateTime Created, IReadOnlyList<string> Later, IReadOnlyList<string> Open, string? Closed = null, DateTime? ClosedAt = null);

/// <summary>The manual tests as rows of the listing (issue #1264). An extension before them passes over a gate that it does not know.</summary>
internal static class ManualRows
{
    /// <summary>The gate of these rows.</summary>
    public const string Gate = "manual";

    public const string Waiting = "waiting";
    public const string Answered = "answered";
    public const string Replaced = "replaced";
    public const string Closed = "closed";

    public static string StateOf(ManualHistory history, ManualRound round) =>
        round.Result is not null ? Answered
        : history.ReplacedBy(round) is not null ? Replaced
        : history.Record.Closed is not null ? Closed
        : Waiting;

    public static string RepoNameOf(ManualRecord record) => record.RepoName is { Length: > 0 } name ? name : Path.GetFileName(record.RepoPath.TrimEnd('/', '\\'));

    /// <summary>A row for every round of these records.</summary>
    public static IReadOnlyList<GateRow> Of(string dataDir, IReadOnlyList<ManualHistory> records) => [.. records.SelectMany(one => one.Rounds.Select(round => RowOf(dataDir, one, round)))];

    private static GateRow RowOf(string dataDir, ManualHistory history, ManualRound round)
    {
        var (meta, file) = (round.Meta, round.File);
        var counts = round.Result?.Answers.GroupBy(answer => answer.Answer).ToDictionary(same => same.Key, same => same.Count());

        return new GateRow(
            meta.FileId, Gate, history.Record.RepoPath, history.Record.Branch, file.Title, meta.Created, StateOf(history, round), null, null, null,
            ManualFiles.FolderOf(dataDir, meta.Record, meta.Round), meta.Sha256, string.Empty, string.Empty, [], string.Empty, round.Result?.Time ?? history.Record.ClosedAt,
            meta.Terminal, meta.Caller)
        {
            RepoName = RepoNameOf(history.Record),
            Manual = new ManualRowPart(
                meta.Record, meta.Kind, meta.Round, file.Tests.Count, file.Release?.Target, file.Release?.Version, counts, history.ReplacedBy(round)?.Meta.ReplaceReason, file.Issue),
        };
    }

    /// <summary>The work with checks that stand in no round: for the quiet line of the sidebar, and for the log what was closed untested.</summary>
    /// <param name="closed">How much closed work to name, the newest first: only the log shows it.</param>
    public static IReadOnlyList<ManualFeature> Features(IReadOnlyList<ManualHistory> records, int closed)
    {
        var all = records.Select(FeatureOf).OfType<ManualFeature>().ToList();

        return [.. all.Where(one => one.Closed is null), .. all.Where(one => one.Closed is not null).OrderByDescending(one => one.ClosedAt).Take(closed)];
    }

    private static ManualFeature? FeatureOf(ManualHistory history)
    {
        var record = history.Record;
        var later = record.Closed is null && history.StateOf(PersonCheck.After) == ManualStates.WaitingForRelease && history.Due(PersonCheck.Before).Count == 0 ? Titles(history, PersonCheck.After) : [];
        var open = record.Closed is null ? [] : Titles(history, PersonCheck.Before).Concat(Titles(history, PersonCheck.After)).ToList();

        return later.Count == 0 && record.Closed is null
            ? null
            : new ManualFeature(record.Id, RepoNameOf(record), record.Branch, record.Created, later, open, record.Closed, record.ClosedAt);
    }

    private static IReadOnlyList<string> Titles(ManualHistory history, string kind) => [.. history.Due(kind).Select(check => check.Title)];
}
