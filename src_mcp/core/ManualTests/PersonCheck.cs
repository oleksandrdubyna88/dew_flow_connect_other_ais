namespace CoaiMcp.Core.ManualTests;

/// <summary>Why no program can do a check: one of <see cref="WhyHuman.Kinds"/>, and the sentence for the person.</summary>
public sealed record WhyHuman(string Kind, string Text)
{
    /// <summary>The look of something, an editor or the operating system itself, an account or a secret, a device, taste.</summary>
    public static IReadOnlyList<string> Kinds { get; } = ["looks", "editor_or_os", "account_or_secret", "hardware", "taste"];
}

/// <summary>
/// One check that only a person can do (issue #1264), whole, as <c>review_tests</c> takes it and as the person reads it. <c>Id</c> is its identity: the same id with any other
/// word in it is another question, so an old answer does not count for it (<see cref="Same"/>).
/// </summary>
public sealed record PersonCheck(
    string Id, string When, string Title, string Affects, string Where, IReadOnlyList<string> Steps, string Expect, string Failure, WhyHuman WhyHuman,
    string? WhyNotBefore = null)
{
    /// <summary>Asked before the release, which waits for it.</summary>
    public const string Before = "before";

    /// <summary>Possible only after the release; it holds nothing back.</summary>
    public const string After = "after";

    /// <summary>The most checks before a release without a reason for more.</summary>
    public const int MostBefore = 5;

    /// <summary>The most checks after a release without a reason for more.</summary>
    public const int MostAfter = 2;

    /// <summary>The most steps of one check.</summary>
    public const int MostSteps = 8;

    /// <summary>Whether <paramref name="other"/> asks exactly this.</summary>
    public bool Same(PersonCheck other) => this with { Steps = other.Steps } == other && Steps.SequenceEqual(other.Steps, StringComparer.Ordinal);
}

/// <summary>An "after" check that nobody was asked yet, and why it is no longer needed.</summary>
public sealed record DroppedCheck(string Id, string Reason);

/// <summary>Every check for a person of one tests round. <c>OverLimit</c> is the reason for more of them than the rule allows, empty without one.</summary>
public sealed record PersonChecks(IReadOnlyList<PersonCheck> Checks, IReadOnlyList<DroppedCheck> Dropped, string OverLimit)
{
    /// <summary>A tests round that needs no person.</summary>
    public static PersonChecks None { get; } = new([], [], string.Empty);

    /// <summary>The checks of one kind.</summary>
    public IReadOnlyList<PersonCheck> Of(string when) => [.. Checks.Where(check => check.When == when)];
}

/// <summary>What a reviewer said against an "after" check, and why the agent did not take it: the page shows both words.</summary>
public sealed record CheckRemark(string Id, string Reviewer, string Agent);

/// <summary>
/// The checks for a person of the last tests round, kept in the session in the same save as that round. <c>Round</c> is the session's count of rounds with it, so a record takes
/// each one once. <c>Settled</c> is set by the <c>resolve</c> that ends the tests stage: only then a record is made of them.
/// </summary>
public sealed record TestsRoundChecks(PersonChecks Person, int Round = 0, string Sha = "", bool Settled = false, IReadOnlyList<CheckRemark>? Remarks = null);
