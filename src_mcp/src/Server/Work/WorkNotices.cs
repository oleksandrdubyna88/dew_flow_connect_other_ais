using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server.Work;

/// <summary>
/// The notices of a run (epoch 3 E5 s4 t5): <c>work-task-good-enough</c> — a task whose round nobody resolved was closed good enough with findings left open. One for a task: the subject is the run's id and the task, so a repeat coalesces on the page. The title carries no round and no
/// sentence of a reviewer; the detail names each open finding by its id, its severity and its title (already through the redaction pass in the pending file).
/// </summary>
internal static class WorkNotices
{
    private const string Source = "work";

    public static ServerNotice GoodEnough(string runJobId, string task, IReadOnlyList<PendingFinding> open, string gateSaid, DateTime nowUtc) => new()
    {
        Utc = ServerNotice.Iso(nowUtc),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.WorkTaskGoodEnough,
        Subject = $"{runJobId}/{task}",
        Title = $"Run {runJobId}: the task {task} was closed good enough, with {open.Count} finding{(open.Count == 1 ? string.Empty : "s")} open",
        Detail = $"Nobody resolved its code round in time, and the resolver gave no valid answer. It goes on to the lane with these findings OPEN (not rejected): {string.Join("; ", open.Select(f => $"{f.Id} ({f.Severity}) {f.Title}"))}.{(gateSaid.Length > 0 ? $" The gate did not take the close: {gateSaid}." : string.Empty)}",
        Cure = "Read the findings in the run's resolution record (work_status), and fix the ones that matter in a task of their own.",
    };
}
