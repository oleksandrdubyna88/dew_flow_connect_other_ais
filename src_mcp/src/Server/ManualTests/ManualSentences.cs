using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What the agent is told to do next. The words about a release are a rule for it: coai cannot stop a merge.</summary>
internal static class ManualSentences
{
    /// <summary>Everything passed, and then the branch moved: what passed is not what would be released.</summary>
    public const string Moved = "branch_moved";

    /// <summary>What open and status say when the folder cannot be read: silence would look like nothing to wait for.</summary>
    public static ManualStatus Unread(string why) =>
        new(string.Empty, "unreadable", 0, "unreadable", 0, $"{why}. It is not known whether a check for the person is due: no merge and no release until this can be read.");

    public static string Next(ManualHistory history, (string Before, string After) states) =>
        history.Record.Closed is { } closed ? $"Closed by the agent, not tested: {closed}"
        : string.Join(' ', new[] { Before(history, states.Before), After(history, states.After), HandedBack(history), Skips(history) }.Where(text => text.Length > 0));

    private static string Before(ManualHistory history, string state) => state switch
    {
        ManualStates.NotNeeded => string.Empty,
        ManualStates.NotShown => $"{Count(history, PersonCheck.Before)} before the release: call show_manual_tests. No merge and no release until this is answered.",
        ManualStates.Waiting => "The person has the tests before the release in the coai sidebar. No merge and no release until they are answered: call manual_test_result, or end your turn.",
        ManualStates.Failed => "A test before the release did not pass: read the words and the pictures. `failed`: fix it, then review_code (again: true), resolve, review_tests, resolve, and "
            + "show_manual_tests with `changed`. `cannot_run`: show the next round with a build that works. `automate`: check it yourself and send it to review_tests with \"by\": \"claude\". "
            + "No merge and no release meanwhile.",
        Moved => "The tests before the release passed, but the branch has moved since: review_code (again: true), resolve, review_tests, resolve. What passed stays passed.",
        ManualStates.Passed => "The checks before the release are done.",
        _ => "The checks before the release are answered.",
    };

    private static string After(ManualHistory history, string state) => state switch
    {
        ManualStates.WaitingForRelease => $"{Count(history, PersonCheck.After)} after the release, which holds nothing back: once the version is out, call show_manual_tests with "
            + $"record \"{history.Record.Id}\" and release {{target, version}}.",
        ManualStates.Waiting => "The person has the tests after the release in the coai sidebar; nothing waits for them.",
        ManualStates.Failed => NotPassed(history),
        _ => string.Empty,
    };

    /// <summary>A release that failed needs the next one; a release that could not be run needs only better words.</summary>
    private static string NotPassed(ManualHistory history) => history.Due(PersonCheck.After).Any(check => history.AnswerTo(check) == ManualAnswers.Failed)
        ? "A test after the release did not pass. The release stays as it is: fix it as new work on a new branch, and call show_manual_tests with "
            + $"record \"{history.Record.Id}\", the next release and `changed`."
        : "The round after the release ended before every test was answered. If the person could not run it, read the words and say in `build` how it does start. Then call show_manual_tests "
            + $"with record \"{history.Record.Id}\", the same release and `again`, the reason. No new release is needed for that.";

    private static string HandedBack(ManualHistory history) => history.HandedBack is { Count: > 0 } yours
        ? $"The person says that you can check this yourself: {string.Join(", ", yours.Select(check => $"\"{check.Title}\""))}. Do it on the released version and tell them what you found."
        : string.Empty;

    private static string Skips(ManualHistory history)
    {
        var skips = history.PendingSkips(PersonCheck.Before).Concat(history.PendingSkips(PersonCheck.After)).ToList();

        return skips.Count == 0
            ? string.Empty
            : "The person skipped a test: write its reason as a comment in the issue, without the pictures and with the line \"coai-manual-skip <fileId> <test>\" (look for that line first), "
                + $"then call record_manual_skip: {string.Join("; ", skips.Select(one => $"{one.FileId} {one.Test} -> {one.Issue}"))}.";
    }

    private static string Count(ManualHistory history, string kind) =>
        history.Due(kind).Count is var due && due == 1 ? "1 check for the person" : FormattableString.Invariant($"{due} checks for the person");
}

/// <summary>The notice that a round waits.</summary>
internal static class ManualNotices
{
    public static ServerNotice Waiting(ManualTestsFile file, ManualRecord record, DateTimeOffset now) => new()
    {
        Utc = ServerNotice.Iso(now),
        Class = "outcome",
        Source = "gates",
        Code = ServerNoticeCodes.GateWaitingForYou,
        Subject = file.FileId,
        Title = $"The manual tests of {record.Branch} wait for you",
        Detail = ServerNotice.Shortened($"{file.Title} — open them in the coai sidebar (Manual tests).", Redaction.DetailLimit),
        Repo = record.RepoPath,
        Branch = record.Branch,
        Session = record.SessionId,
        Action = "Open",
    };
}
