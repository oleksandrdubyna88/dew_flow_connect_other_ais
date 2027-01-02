namespace CoaiMcp.Core.ManualTests;

/// <summary>A skip whose comment in the issue is owed.</summary>
public sealed record PendingSkip(string FileId, string Test, string Reason, string Issue);

/// <summary>Where the checks of one kind stand.</summary>
public static class ManualStates
{
    public const string NotNeeded = "not_needed";
    public const string NotShown = "not_shown";
    public const string WaitingForRelease = "waiting_for_release";
    public const string Waiting = "waiting";
    public const string Failed = "failed";
    public const string SkipsToRecord = "skips_to_record";
    public const string Passed = "passed";

    /// <summary>After a release: nothing is asked of the person any more, and they gave a check back to the agent.</summary>
    public const string HandedBack = "handed_back";
}

/// <summary>A record with its rounds, and everything that follows from them (issue #1264). Nothing here reads a disk or a clock.</summary>
public sealed class ManualHistory(ManualRecord record, IReadOnlyList<ManualRound> rounds)
{
    public ManualRecord Record { get; } = record;

    /// <summary>Every round, the oldest first.</summary>
    public IReadOnlyList<ManualRound> Rounds { get; } = [.. rounds.OrderBy(round => round.Meta.Round)];

    /// <summary>The number the next round gets.</summary>
    public int NextRound => Rounds.Select(round => round.Meta.Round).DefaultIfEmpty(0).Max() + 1;

    /// <summary>A round after the release was shown, or the work was closed: later work of the same session gets a record of its own.</summary>
    public bool Sealed => Record.Closed is not null || Rounds.Any(round => round.File.Kind == PersonCheck.After);

    /// <summary>The round that took the place of this one, or null.</summary>
    public ManualRound? ReplacedBy(ManualRound round) => Rounds.FirstOrDefault(other => other.Meta.Replaces == round.Meta.FileId);

    /// <summary>The round of a kind that waits for the person, or null.</summary>
    public ManualRound? WaitingRound(string kind) =>
        Record.Closed is null ? Rounds.LastOrDefault(round => round.File.Kind == kind && IsOpen(round)) : null;

    /// <summary>Whether a round takes an answer now.</summary>
    public bool IsOpen(ManualRound round) => Record.Closed is null && round.Result is null && ReplacedBy(round) is null;

    /// <summary>What the person said last to exactly this check; <see cref="ManualAnswers.Open"/> when they said nothing to it.</summary>
    public string AnswerTo(PersonCheck check) => LastTo(check) is var (_, answer) ? answer.Answer : ManualAnswers.Open;

    /// <summary>The last answer to this check. One that was given to other words does not count, and nothing older does either: a text put back as it was does not bring its old pass back.</summary>
    public (ManualRound Round, ManualAnswer Answer)? LastTo(PersonCheck check) =>
        Answered(check.Id) is var (round, answer) && round.File.Tests.Any(test => test.Check.Same(check)) ? (round, answer) : null;

    /// <summary>The person's last words to a check of this id, whatever its text was then.</summary>
    public ManualEarlier? Earlier(string id) => Answered(id) is var (round, answer)
        ? new ManualEarlier(round.Meta.FileId, round.Meta.Round, answer.Answer, answer.Words, answer.Images)
        : null;

    private (ManualRound Round, ManualAnswer Answer)? Answered(string id)
    {
        foreach (var round in Rounds.Reverse())
        {
            if (round.Result?.Answers.FirstOrDefault(one => one.Id == id && one.Answer != ManualAnswers.Open) is { } answer)
            {
                return (round, answer);
            }
        }

        return null;
    }

    /// <summary>Whether the person was ever asked a check of this id as <paramref name="when"/>.</summary>
    public bool WasAsked(string id, string? when = null) =>
        Rounds.Any(round => round.File.Tests.Any(test => test.Check.Id == id && (when is null || test.Check.When == when)));

    /// <summary>
    /// The checks of a kind that are not answered for good. After the release no tests round can take a check out of the list any more, so one that the person gave back to the agent is
    /// not asked again.
    /// </summary>
    public IReadOnlyList<PersonCheck> Due(string kind) =>
        [.. Record.Checks.Where(check => check.When == kind && !ManualAnswers.Settles(AnswerTo(check)) && !IsHandedBack(check))];

    /// <summary>The checks after the release that the person gave back: the agent does them itself.</summary>
    public IReadOnlyList<PersonCheck> HandedBack => [.. Record.Checks.Where(IsHandedBack)];

    private bool IsHandedBack(PersonCheck check) => check.When == PersonCheck.After && AnswerTo(check) == ManualAnswers.Automate;

    /// <summary>The skips of a kind, of every sent round, that no comment was recorded for. A check that left the list still owes it.</summary>
    public IReadOnlyList<PendingSkip> PendingSkips(string kind) =>
    [
        .. from round in Rounds
           where round.File is { Issue.Length: > 0 } && round.File.Kind == kind && round.Result is not null
           from answer in round.Result!.Answers
           where answer.Answer == ManualAnswers.Skipped && !Record.Skips.Any(skip => skip.FileId == round.Meta.FileId && skip.Test == answer.Id)
           select new PendingSkip(round.Meta.FileId, answer.Id, answer.Words, round.File.Issue!),
    ];

    /// <summary>Where the checks of a kind stand.</summary>
    public string StateOf(string kind)
    {
        if (WaitingRound(kind) is not null)
        {
            return ManualStates.Waiting;
        }

        var due = Due(kind);
        if (due.Any(check => ManualAnswers.EndsTheRound(AnswerTo(check))) || (due.Count > 0 && WasReleased(kind)))
        {
            return ManualStates.Failed;
        }

        return due.Count > 0 ? NotAsked(kind) : Settled(kind);
    }

    /// <summary>The release is out and was asked about: what is still open waits for the next round and not for a release.</summary>
    private bool WasReleased(string kind) => kind == PersonCheck.After && Rounds.Any(round => round.File.Kind == kind && round.Result is not null);

    private static string NotAsked(string kind) => kind == PersonCheck.After ? ManualStates.WaitingForRelease : ManualStates.NotShown;

    private string Settled(string kind) =>
        PendingSkips(kind).Count > 0 ? ManualStates.SkipsToRecord
        : kind == PersonCheck.After && HandedBack.Count > 0 ? ManualStates.HandedBack
        : Record.Checks.Any(check => check.When == kind) ? ManualStates.Passed
        : ManualStates.NotNeeded;

    /// <summary>
    /// Why the checks of a new tests round cannot take the place of this record's, or an empty sentence. A check that the person has to answer yet, or that failed, cannot be left out,
    /// and one that was asked before the release cannot move behind it.
    /// </summary>
    public string RefusalOf(PersonChecks next)
    {
        if (next.Of(PersonCheck.After).FirstOrDefault(check => WasAsked(check.Id, PersonCheck.Before)) is { } moved)
        {
            return $"the person was already asked \"{moved.Id}\" before the release, so it cannot become a check after it: that would be a way around the rule.";
        }

        if (next.Dropped.FirstOrDefault(one => WasAsked(one.Id) || Record.Checks.All(check => check.Id != one.Id || check.When != PersonCheck.After)) is { } wrong)
        {
            return $"\"{wrong.Id}\" cannot be dropped: only a check after the release that nobody was asked yet can.";
        }

        var left = Record.Checks.FirstOrDefault(check => next.Checks.All(one => one.Id != check.Id) && next.Dropped.All(one => one.Id != check.Id) && !CanLeave(check));

        return left is null
            ? string.Empty
            : $"`acceptance` leaves out the person's check \"{left.Id}\", which is {AnswerTo(left)}. It stays in the list until it passed, was skipped, or the person said that you can check it "
                + "yourself. A check after the release that nobody was asked yet can be dropped: {\"by\": \"person\", \"id\": \"" + left.Id + "\", \"dropped\": \"the reason\"}.";
    }

    private bool CanLeave(PersonCheck check) => AnswerTo(check) is { } answer && (ManualAnswers.Settles(answer) || answer == ManualAnswers.Automate);

    /// <summary>The record with the checks of a settled tests round.</summary>
    public ManualRecord With(TestsRoundChecks round)
    {
        var next = round.Person.Checks;
        var gone = Record.Checks.Where(check => next.All(one => one.Id != check.Id))
            .Select(check => new RetiredCheck(check, round.Person.Dropped.FirstOrDefault(one => one.Id == check.Id)?.Reason ?? AnswerTo(check)));

        return Record with
        {
            TestsRound = round.Round,
            Commit = round.Sha,
            Checks = next,
            Retired = [.. Record.Retired, .. gone],
            Remarks = [.. Record.Remarks.Where(old => (round.Remarks ?? []).All(one => one.Id != old.Id)), .. round.Remarks ?? []],
            OverLimit = round.Person.OverLimit,
        };
    }
}
