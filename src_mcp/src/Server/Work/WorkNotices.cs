using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server.Work;

/// <summary>
/// The notices of a run (epoch 3 E5 s4 t5): <c>work-task-good-enough</c> — a task whose round nobody resolved was closed good enough with findings left open. One for a task: the subject is the run's id and the task, so a repeat coalesces on the page. The title carries no round and no
/// sentence of a reviewer; the detail names each open finding by its id, its severity and its title (already through the redaction pass in the pending file).
/// </summary>
internal static class WorkNotices
{
    private const string Source = "work";

    /// <summary>The findings with the blocking ones first, then the major ones, then the rest, each group in the order of the round: the detail is cut at a limit, and a cut must never take a blocking finding at the end of a long list (verify E5-S24).</summary>
    private static IEnumerable<PendingFinding> BySeverity(IReadOnlyList<PendingFinding> findings) =>
        findings.OrderBy(f => f.Severity switch { "blocking" => 0, "major" => 1, _ => 2 });

    public static ServerNotice GoodEnough(string runJobId, string task, IReadOnlyList<PendingFinding> open, string gateSaid, DateTime nowUtc) => new()
    {
        Utc = ServerNotice.Iso(nowUtc),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.WorkTaskGoodEnough,
        Subject = $"{runJobId}/{task}",
        Title = $"Run {runJobId}: the task {task} was closed good enough, with {open.Count} finding{(open.Count == 1 ? string.Empty : "s")} open",
        Detail = $"Nobody resolved its code round in time, and the resolver gave no valid answer. It goes on to the lane with these findings OPEN (not rejected): {string.Join("; ", BySeverity(open).Select(f => $"{f.Id} ({f.Severity}) {f.Title}"))}.{(gateSaid.Length > 0 ? $" The gate did not take the close: {gateSaid}." : string.Empty)}",
        Cure = "Read the findings in the run's resolution record (work_status), and fix the ones that matter in a task of their own.",
    };

    /// <summary>
    /// <c>work-resolver-rejected-gating</c> (verify E5-S25): the resolver rejected findings that gate. One for a task (the subject is the run's id and the task). It names the task and each rejected finding by its id, severity and title (already through the redaction pass in the pending file), and says
    /// that the resolver rejected it; the reasons are in the run's record.
    /// </summary>
    public static ServerNotice ResolverRejectedGating(string runJobId, string task, IReadOnlyList<PendingFinding> rejected, DateTime nowUtc) => new()
    {
        Utc = ServerNotice.Iso(nowUtc),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.WorkResolverRejectedGating,
        Subject = $"{runJobId}/{task}",
        Title = $"Run {runJobId}: the resolver rejected {rejected.Count} finding{(rejected.Count == 1 ? string.Empty : "s")} that gate{(rejected.Count == 1 ? "s" : string.Empty)} in the task {task}",
        Detail = $"No person and no main AI resolved the code round of this task in time, so the resolver did. The resolver REJECTED these findings, which gate: {string.Join("; ", rejected.Select(f => $"{f.Id} ({f.Severity}) {f.Title}"))}. A finding that was rejected and is raised again with the same argument does not gate, so the next round can pass and the task can be merged.",
        Cure = "Read the findings and the reasons of the resolver in the run's resolution record (work_status). If a rejection was wrong, fix the finding in a task of its own.",
    };
}
