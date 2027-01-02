using CoaiMcp.Core.ManualTests;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Gates;

namespace CoaiMcp.Server.ManualTests;

/// <summary>What the gate tells: the result of a round, and the lines of <c>open</c>, <c>status</c> and <c>resolve</c>.</summary>
internal sealed partial class ManualGate
{
    /// <summary>Waits up to <paramref name="until"/> for the open round of the record, and tells where everything stands.</summary>
    public async Task<(ManualTestResultAnswer? Answer, string Refusal)> ResultAsync(ManualPlace place, DateTimeOffset until, CancellationToken ct)
    {
        var (history, refusal) = Find(place, make: false);
        while (true)
        {
            if (history is null)
            {
                return (null, refusal);
            }

            if (clock.GetUtcNow() >= until || (history.WaitingRound(PersonCheck.Before) ?? history.WaitingRound(PersonCheck.After)) is null)
            {
                return (ResultOf(history, await StatesAsync(history)), string.Empty);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), ct);
            history = ManualFiles.Read(dataDir, history.Record.Id);
        }
    }

    private ManualTestResultAnswer ResultOf(ManualHistory history, (string Before, string After) states)
    {
        var last = history.Rounds.LastOrDefault();

        return new(
            history.Record.Id, history.Record.Branch, last?.File.Title, last?.File.Issue, states.Before, states.After, [.. history.Record.Checks.Select(check => StateOf(history, check))],
            [.. history.PendingSkips(PersonCheck.Before), .. history.PendingSkips(PersonCheck.After)], ManualSentences.Next(history, states));
    }

    private ManualTestState StateOf(ManualHistory history, PersonCheck check) => history.LastTo(check) is var (round, answer)
        ? new(check, answer.Answer, answer.Words, round.Meta.FileId, ManualFiles.PicturesOf(dataDir, round, answer.Images))
        : new(check, ManualAnswers.Open);

    /// <summary>Both states. "Before" is passed only while the branch is still at the commit that was read; a branch that is gone was merged.</summary>
    private async Task<(string Before, string After)> StatesAsync(ManualHistory history)
    {
        var before = history.StateOf(PersonCheck.Before);

        return (before == ManualStates.Passed && !history.Sealed && await MovedAsync(history.Record) ? ManualSentences.Moved : before, history.StateOf(PersonCheck.After));
    }

    private async Task<bool> MovedAsync(ManualRecord record)
    {
        try
        {
            return Directory.Exists(record.RepoPath) && await worktrees.ResolveShaAsync(record.RepoPath, record.Branch) != record.Commit;
        }
        catch (WorktreeException)
        {
            return false;
        }
    }

    /// <summary>What a tests round that was just settled asks of the person, in one sentence; empty when it asks nothing.</summary>
    public string Line(PersistedSession session) =>
        _records.OfSession(session) is { Record.Closed: null } own ? ManualSentences.Next(own, (own.StateOf(PersonCheck.Before), own.StateOf(PersonCheck.After))) : string.Empty;

    /// <summary>The line about the manual tests of this session; null when its work needs no person.</summary>
    public async Task<ManualStatus?> StatusAsync(PersistedSession session) =>
        session.State is { IsDocumentSession: false, IsFeatureSession: false } && _records.OfSession(session) is { Record.Closed: null } own ? await StatusOfAsync(own) : null;

    /// <summary>The records of other work in this repository that wait for a release, a fix or a comment, so that an agent that did not do the work can go on.</summary>
    public async Task<IReadOnlyList<ManualStatus>?> ElsewhereAsync(PersistedSession session)
    {
        var own = _records.Current(session.State.SessionId)?.Record.Id;
        var found = new List<ManualStatus>();
        foreach (var one in _records.InRepository(session.State.RepoPath).Where(one => one.Record.Closed is null && one.Record.Id != own && IsLeft(one) && !IsDone(one)))
        {
            found.Add(await StatusOfAsync(one) with { Branch = one.Record.Branch });
        }

        return found.Count == 0 ? null : found;
    }

    /// <summary>Work whose agent may be gone: what comes before the release is answered, or its checkout is no more.</summary>
    private static bool IsLeft(ManualHistory one) => one.Due(PersonCheck.Before).Count == 0 || !Directory.Exists(one.Record.RepoPath);

    private static bool IsDone(ManualHistory one) => Rests(one.StateOf(PersonCheck.Before)) && Rests(one.StateOf(PersonCheck.After));

    private static bool Rests(string state) => state is ManualStates.Passed or ManualStates.NotNeeded or ManualStates.HandedBack;

    private async Task<ManualStatus> StatusOfAsync(ManualHistory history)
    {
        var states = await StatesAsync(history);

        return new(history.Record.Id, states.Before, history.Due(PersonCheck.Before).Count, states.After, history.Due(PersonCheck.After).Count, ManualSentences.Next(history, states));
    }
}
