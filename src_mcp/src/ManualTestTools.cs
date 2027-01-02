using CoaiMcp.Server;
using ModelContextProtocol.Server;

namespace CoaiMcp;

/// <summary>The tools of the manual tests (issue #1264), as the agents see them.</summary>
internal static class ManualTestTools
{
    public static IEnumerable<McpServerTool> All(IPanelServiceSource host)
    {
        yield return McpServerTool.Create(
            async (string repoPath, string? branch = null, string? record = null, string? testsPath = null, string? testsText = null, string? release = null, string? replaceReason = null,
                   string? again = null) =>
                await (await host.CurrentAsync()).ShowManualTestsAsync(
                    Place(repoPath, branch, record), testsPath ?? string.Empty, testsText ?? string.Empty, release ?? string.Empty, replaceReason ?? string.Empty, again ?? string.Empty),
            Options("show_manual_tests", "Show the person the checks that only a person can do", """
                Puts a round of manual tests into the coai sidebar (Manual tests), instead of a list in the chat. Only for checks that `acceptance` of review_tests gave to a person; with none
                there is nothing to show. Call it after that round was resolved and `cons` was called with step `gate_manual` (a new round is refused without it). Point at the work with `branch`, or later, from any checkout of the repository, with its `record` id.

                Give the file ONE way, `testsPath` (inside the repository; keep it out of your commits) or `testsText`: {"language", "title", "problem": what was wrong or wanted, in the person's
                own terms, "issue": its URL (or "noIssue": why there is none), "build": {"where": which window, device or server, "prepare"?: a command that opens the build apart from the
                person's own installation, "verify": one thing to look at that proves it is the right build}, "tests": [{"id", "changed"?: what was changed since a failed answer, "again"?}]}.
                `tests` names every due check of this kind, no more and no fewer; their texts come from review_tests.

                Before the release: leave `release` out. The checkout must stand on the branch, at the reviewed commit, with no uncommitted changes.
                After it: `release` is a JSON object {"target", "version", "commit"?, "note"?}. That is how you say that the version is out; `build` then says where the person has it.
                A round that waits is replaced only with `replaceReason`. A version that could not be run, or whose round ended with open tests, is asked once more with `again`.
                No merge and no release while a check before the release is due. Answers {fileId, record, round, when, state}; then call manual_test_result.
                """, readOnly: false));

        yield return McpServerTool.Create(
            async (string repoPath, string? branch = null, string? record = null, int? maxSeconds = null) =>
                await (await host.CurrentAsync()).ManualTestResultAsync(Place(repoPath, branch, record), maxSeconds ?? 50),
            Options("manual_test_result", "What the person answered to the manual tests", """
                A pure read: waits up to `maxSeconds` (0-50, default 50) for an open round and answers where the checks stand, apart for before the release (`waiting`, `passed`, `failed`,
                `skips_to_record`, `not_needed`, `not_shown`, `branch_moved`) and after it (`waiting_for_release`, `waiting`, `passed`, `failed`, `skips_to_record`, `handed_back`: you
                check it yourself, `not_needed`), every check
                with its answer, the person's words and the paths of the screenshots, and `pendingSkips`. `instruction` says what to do next.
                """, readOnly: true));

        yield return McpServerTool.Create(
            async (string record, string fileId, string test, string commentUrl) => await (await host.CurrentAsync()).RecordManualSkipAsync(record, fileId, test, commentUrl),
            Options("record_manual_skip", "Record that a skipped test was written into the issue", """
                The person skipped a test, and the reason belongs in the issue. Write it there yourself as a comment (never the pictures) with the line `coai-manual-skip <fileId> <test>`; look
                for that line first, a try before may have written it. Then pass the address of the comment. The same address again changes nothing.
                """, readOnly: false));

        yield return McpServerTool.Create(
            async (string record, string reason) => await (await host.CurrentAsync()).CloseManualTestsAsync(record, reason),
            Options("close_manual_tests", "End the manual tests of work that is given up", """
                Only for work that will not be released. The open checks leave the person's list, and the log says "closed by the agent, not tested" with your `reason`. It never counts as passed.
                """, readOnly: false));
    }

    private static ManualTestsPlace Place(string repoPath, string? branch, string? record) => new(repoPath, branch ?? string.Empty, record ?? string.Empty);

    private static McpServerToolCreateOptions Options(string name, string title, string description, bool readOnly) =>
        new() { Name = name, Title = title, Description = description, ReadOnly = readOnly, Idempotent = true, Destructive = false, OpenWorld = false };
}
