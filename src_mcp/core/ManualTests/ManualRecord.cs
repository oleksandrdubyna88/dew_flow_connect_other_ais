namespace CoaiMcp.Core.ManualTests;

/// <summary>The answers a person gives to a test. A test without one is <see cref="Open"/>.</summary>
public static class ManualAnswers
{
    public const string Passed = "passed";
    public const string Failed = "failed";
    public const string Skipped = "skipped";

    /// <summary>The wrong build, or it does not start: nothing was learned about the work.</summary>
    public const string CannotRun = "cannot_run";

    /// <summary>"Claude can check this": the check goes back to the agent.</summary>
    public const string Automate = "automate";

    public const string Open = "open";

    /// <summary>Every answer a person may send.</summary>
    public static IReadOnlyList<string> All { get; } = [Passed, Failed, Skipped, CannotRun, Automate];

    /// <summary>Nobody goes on testing on a broken build: one of these lets a round be sent with open tests.</summary>
    public static bool EndsTheRound(string answer) => answer is Failed or CannotRun or Automate;

    /// <summary>A check with this answer asks nothing more.</summary>
    public static bool Settles(string answer) => answer is Passed or Skipped;
}

/// <summary>A release that the agent says is out. Its version is a word and is never compared with another one.</summary>
public sealed record ManualRelease(string Target, string Version, string? Commit = null, string? Note = null)
{
    /// <summary>Whether <paramref name="other"/> is the same version of the same thing.</summary>
    public bool Same(ManualRelease? other) => other is not null && Target == other.Target && Version == other.Version;
}

/// <summary>What to open: where it runs, how to open it apart from the person's own (only before a release), and the one thing that proves it is the right one.</summary>
public sealed record ManualBuild(string Where, string Verify, string? Prepare = null);

/// <summary>A picture of an answer: its number in the round, its file in the folder of pictures and the words under it.</summary>
public sealed record ManualPicture(int N, string File, string Text);

/// <summary>What was answered to a test in an earlier round.</summary>
public sealed record ManualEarlier(string FileId, int Round, string Answer, string Words, IReadOnlyList<ManualPicture> Images);

/// <summary>One test of a round as the page shows it.</summary>
public sealed record ManualTest(PersonCheck Check, string? Changed = null, string? Again = null, ManualEarlier? Earlier = null, CheckRemark? Remark = null);

/// <summary>A check that is already answered for good, for the folded line of the page.</summary>
public sealed record ManualDone(string Id, string Title, string Answer, string Commit);

/// <summary><c>tests.json</c>: everything a round asks. Its text never changes; the SHA-256 of it is what an answer is given to.</summary>
public sealed record ManualTestsFile(
    string FileId, string Kind, int Round, string Language, string Repo, string Branch, string Title, string Problem, string? Issue, string? NoIssue, ManualBuild Build,
    string Commit, ManualRelease? Release, IReadOnlyList<ManualTest> Tests, IReadOnlyList<ManualDone> Done, IReadOnlyList<string> Later, string? OverLimit);

/// <summary><c>meta.json</c> of a round. It is written last, so a folder with one is a whole round.</summary>
public sealed record ManualMeta(
    string FileId, string Record, int Round, string Kind, string Sha256, DateTime Created, string? Replaces = null, string? ReplaceReason = null, string? Again = null,
    string? Terminal = null, string? Caller = null);

/// <summary>One answer of a sent round.</summary>
public sealed record ManualAnswer(string Id, string Answer, string Words, IReadOnlyList<ManualPicture> Images);

/// <summary><c>result.json</c>: what the person sent, once. <c>SentSha256</c> knows the same answer again after a lost reply.</summary>
public sealed record ManualResult(string FileId, string Sha256, string SentSha256, DateTime Time, IReadOnlyList<ManualAnswer> Answers);

/// <summary>One round as it stands on disk.</summary>
public sealed record ManualRound(ManualMeta Meta, ManualTestsFile File, ManualResult? Result);

/// <summary>A check that left the list, and why.</summary>
public sealed record RetiredCheck(PersonCheck Check, string Reason);

/// <summary>A skip that the agent wrote into the issue. The address is checked, the comment is the agent's word.</summary>
public sealed record SkipComment(string FileId, string Test, string Url);

/// <summary>
/// <c>record.json</c>: the checks for a person of one piece of work (issue #1264). It outlives the branch and its worktree. It holds no answer: what a check came to is read from
/// the sent rounds every time (<see cref="ManualHistory"/>).
/// </summary>
/// <param name="TestsRound">The tests round these checks are of (<see cref="TestsRoundChecks.Round"/>).</param>
/// <param name="Commit">The commit of that round: a round before the release is shown on no other one.</param>
/// <param name="RepoName">The repository as a person knows it; the folder of a worktree does not say it.</param>
/// <param name="Sealed">A round after the release was shown: later work of the same session gets a record of its own.</param>
public sealed record ManualRecord(
    string Id, string SessionId, string RepoPath, string CommonDir, string Branch, DateTime Created, int TestsRound, string Commit, IReadOnlyList<PersonCheck> Checks,
    IReadOnlyList<RetiredCheck> Retired, IReadOnlyList<CheckRemark> Remarks, IReadOnlyList<SkipComment> Skips, string OverLimit = "", bool Sealed = false,
    string? Closed = null, DateTime? ClosedAt = null, string? RepoName = null);
