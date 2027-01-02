using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>
/// A question record as its database rows: the question flattened and totalled over its rows, and one
/// entry per model row (schema step 17).
/// </summary>
/// <remarks>
/// Here rather than in <c>Store</c> because this is where the rows are understood — the same split
/// <see cref="ConsultationRows"/> makes for a consultation. Money is NULL when no row reported any,
/// never a zero that reads as "free"; a question where one row priced itself and another did not is the
/// sum of what is known.
/// </remarks>
public static class QuestionConsultRows
{
    public static QuestionConsultRow Head(QuestionConsultRecord record) => new(
        record.Id,
        record.Caller,
        record.CallerKind,
        record.SessionId,
        record.RepoPath,
        record.Branch,
        record.HeadSha,
        record.PlanKey,
        record.Question,
        record.Context,
        record.ProductionRisk,
        record.RiskReason,
        record.Status,
        record.Outcome,
        record.EscalationId,
        record.StartedUtc,
        record.EndedUtc,
        record.Rows.Count,
        record.Rows.Count(r => r.Answered),
        record.Rows.Sum(r => r.Seconds),
        record.Rows.Sum(r => r.TokensIn),
        record.Rows.Sum(r => r.TokensOut),
        record.Rows.Any(r => r.CostUsd is not null) ? record.Rows.Sum(r => r.CostUsd ?? 0) : null,
        record.Alert,
        record.WorkItem);

    public static IReadOnlyList<QuestionConsultRowEntry> Entries(QuestionConsultRecord record) =>
        [.. record.Rows.Select(r => new QuestionConsultRowEntry(
            record.Id, r.RowId, r.Vendor, r.Model, r.Runtime, r.PromptId, r.PromptTitle, r.Capability, r.Flag,
            r.Status, r.Reason, r.Seconds, r.TokensIn, r.TokensOut, r.CostUsd, r.Advice, r.Note))];

    /// <summary>The question as one call of the log (issue #1266): every row that was to be asked, with the word for how it ended. A row switched off was not.</summary>
    internal static ConsultCallRow Call(QuestionConsultRecord record, string step, string callerModel, bool cancelled) => new(
        record.Id, ConsultCallRow.ConsAsk, step, Mandatory: false, record.SessionId, record.RepoPath, record.Branch, record.CallerKind, callerModel,
        record.StartedUtc, record.EndedUtc.Length > 0 ? record.EndedUtc : QuestionConsultStore.Stamp(DateTime.UtcNow), record.Question)
    {
        Turn = 1,
        Models = [.. record.Rows.Where(row => row.Status != RowOutcomes.Disabled).Select(row => ModelOf(row, cancelled))],
    };

    private static ConsultCallModelRow ModelOf(QuestionRowRecord row, bool cancelled)
    {
        var outcome = OutcomeOf(row, cancelled);

        return new ConsultCallModelRow(
            row.Vendor, row.Model, outcome, outcome is CallOutcomes.Answered or CallOutcomes.Cancelled ? string.Empty : ReasonOf(row),
            row.SilentSinceUtc, row.SilentUntilUtc, row.TokensIn, row.TokensOut, row.CostUsd, row.Advice);
    }

    private static string OutcomeOf(QuestionRowRecord row, bool cancelled) => row switch
    {
        { Silent.Length: > 0 } => CallOutcomes.NotCalled,
        { Status: RowOutcomes.Answered } => CallOutcomes.Answered,
        _ when cancelled => CallOutcomes.Cancelled,
        { Status: RowOutcomes.TimedOut } => CallOutcomes.TimedOut,
        { Status: RowOutcomes.Refused or RowOutcomes.Blocked } => CallOutcomes.Refused,
        _ => CallOutcomes.Failed,
    };

    private static string ReasonOf(QuestionRowRecord row) =>
        row.Silent.Length > 0 ? row.Silent : row.Status == RowOutcomes.TimedOut ? ConsultReasons.TimeLimit : ConsultReasons.OfWords(row.Reason);
}
