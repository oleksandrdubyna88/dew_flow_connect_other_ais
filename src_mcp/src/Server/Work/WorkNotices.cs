using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Collecting;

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

    /// <summary>
    /// <c>work-run-base-red</c> (epoch 3 E5 s5 t5, R7): the start commit of a run was checked one time before any coder started, and it did not pass. One for a run (the subject is the run's id). The title names the stop word; the detail names the sentence of the checks and the first failures of the digest (already through the redaction pass).
    /// </summary>
    public static ServerNotice BaseRed(string runJobId, string stop, string sentence, IReadOnlyList<CoaiMcp.Core.Toolchain.DigestItem> digest, DateTime nowUtc) => new()
    {
        Utc = ServerNotice.Iso(nowUtc),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.WorkRunBaseRed,
        Subject = runJobId,
        Title = $"Run {runJobId}: the start commit did not pass its checks ({stop}), so no task was started",
        Detail = Redaction.SafeText($"{sentence}{(digest.Count == 0 ? string.Empty : $" First failures: {string.Join("; ", digest.Take(5).Select(item => $"{item.Step} {item.File}:{item.Line} {item.Code} {item.Message}"))}.")}", 1500),
        Cure = "Fix the failing step on the branch the run started from (or the toolchain file), then start the run again: the start commit is checked one time before any coder starts.",
    };

    /// <summary>
    /// <c>work-run-partial</c> (epoch 3 E5 s5 t3, R3): a run ended with a task that did not merge. One for a run; the detail holds the counts of the end states.
    /// </summary>
    public static ServerNotice RunPartial(string runJobId, IReadOnlyDictionary<string, int> counts, DateTime nowUtc) => new()
    {
        Utc = ServerNotice.Iso(nowUtc),
        Class = "outcome",
        Source = Source,
        Code = ServerNoticeCodes.WorkRunPartial,
        Subject = runJobId,
        Title = $"Run {runJobId} ended partial: {counts.Where(c => c.Key != "merged").Sum(c => c.Value)} task(s) did not merge",
        Detail = string.Join(", ", counts.Where(c => c.Value > 0).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key} {c.Value}")),
        Cure = "Read each task's end state and its reason in the result of the run (work_status). A task that did not merge blocks only the tasks that wait for it; fix it in a task of its own and start the run again, which starts only what is not merged.",
    };
}
