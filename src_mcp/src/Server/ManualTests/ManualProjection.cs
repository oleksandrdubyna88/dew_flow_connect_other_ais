using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Notices;
using CoaiMcp.Store;

namespace CoaiMcp.Server.ManualTests;

/// <summary>
/// Rounds of manual tests and their answers as rows of the rounds database (schema step 29, issue #1264), for analysis. The folder is the authority: a write is whole, may be
/// repeated and may fail, and the next start of a server writes what is missing.
/// </summary>
internal sealed class ManualProjection(string dataDir, Serilog.ILogger log)
{
    private readonly Projection _projection = new(dataDir, log);

    /// <summary>Records every round of a record as it stands on disk now. False when it is not in the database.</summary>
    public bool Write(string record) => ManualFiles.Readable(dataDir, record) is { } history && Write([history], $"the manual tests {record}");

    /// <summary>Records the rounds of every record of this data folder. No manual test, no database.</summary>
    public bool CatchUp() => ManualFiles.All(dataDir) is { Count: > 0 } all && Write(all, "the manual tests of this data folder");

    private bool Write(IReadOnlyList<ManualHistory> records, string what)
    {
        var written = false;
        _projection.Write(
            db =>
            {
                foreach (var history in records)
                {
                    foreach (var round in history.Rounds)
                    {
                        ManualTestsTable.Record(db, RowOf(history, round), AnswersOf(history, round));
                    }
                }

                written = true;
            },
            what);

        return written;
    }

    private static ManualRoundRow RowOf(ManualHistory history, ManualRound round) => new(
        round.Meta.FileId, round.Meta.Record, history.Record.SessionId, history.Record.RepoPath, history.Record.Branch, round.Meta.Round, round.Meta.Kind, round.File.Title,
        round.File.Commit, round.File.Release?.Target ?? string.Empty, round.File.Release?.Version ?? string.Empty, Stamp(round.Meta.Created), ManualRows.StateOf(history, round),
        Stamp(round.Result?.Time));

    private static IReadOnlyList<ManualAnswerRow> AnswersOf(ManualHistory history, ManualRound round) =>
    [
        .. (round.Result?.Answers ?? []).Select((answer, i) => new ManualAnswerRow(
            answer.Id, i + 1, round.File.Tests.FirstOrDefault(test => test.Check.Id == answer.Id)?.Check.Title ?? string.Empty, answer.Answer, answer.Words, answer.Images.Count,
            history.Record.Skips.FirstOrDefault(skip => skip.FileId == round.Meta.FileId && skip.Test == answer.Id)?.Url ?? string.Empty)),
    ];

    private static string Stamp(DateTime? utc) =>
        utc is { } at ? ServerNotice.Iso(new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc))) : string.Empty;
}
