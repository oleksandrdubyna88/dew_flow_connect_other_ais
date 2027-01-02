using CoaiMcp.Core.ManualTests;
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

    /// <summary>Both states. "Before" is passed only while the branch is still at the commit that was read; one that is gone cannot move on.</summary>
    private async Task<(string Before, string After)> StatesAsync(ManualHistory history)
    {
        var before = history.StateOf(PersonCheck.Before);

        return (before == ManualStates.Passed && !history.Sealed && await MovedAsync(history.Record) ? ManualSentences.Moved : before, history.StateOf(PersonCheck.After));
    }

    private async Task<bool> MovedAsync(ManualRecord record)
    {
        // Asked of the repository and not of the worktree, which may be gone while the branch goes on in another one.
        if (!Directory.Exists(record.CommonDir))
        {
            return false;
        }

        var head = await GitAsync(record.CommonDir, ["for-each-ref", "--format=%(objectname)", $"refs/heads/{record.Branch}"], CancellationToken.None)
            ?? throw new IOException($"git could not say where the branch '{record.Branch}' stands");

        return head.Length > 0 && head != record.Commit;
    }

    /// <summary>What a tests round that was just settled asks of the person, in one sentence; empty when it asks nothing.</summary>
    public string Line(PersistedSession session) =>
        _records.OfSession(session) is { Record.Closed: null } own ? ManualSentences.Next(own, (own.StateOf(PersonCheck.Before), own.StateOf(PersonCheck.After))) : string.Empty;

    /// <summary>The session with the round that would be shown next, for the consultation that comes before it (issue #1266). A pure read.</summary>
    public Core.Consultation.ConsultPlace PlaceOf(PersistedSession session) => PlaceOf(dataDir, session);

    /// <remarks>The rounds are counted over every record of the session: a later record begins at 1 again, and must not inherit the consultation of an earlier one.</remarks>
    internal static Core.Consultation.ConsultPlace PlaceOf(string dataDir, PersistedSession session) =>
        ManualRecords.Present(dataDir, session) is { Record.Closed: null } own && Kinds.Any(kind => own.Due(kind).Count > 0)
            ? new Core.Consultation.ConsultPlace(session.State, ManualRecords.RoundsBefore(dataDir, own) + own.NextRound, Kinds.Any(kind => own.WaitingRound(kind) is not null))
            : new Core.Consultation.ConsultPlace(session.State);

    private static readonly IReadOnlyList<string> Kinds = [PersonCheck.Before, PersonCheck.After];

    /// <summary>The open checks as a consultant reads them: what coai knows before the agent sends the steps.</summary>
    public string ChecksOf(PersistedSession session) => _records.Present(session) is { } own
        ? string.Join("\n\n", Kinds.SelectMany(own.Due).Select(check => System.Text.Json.JsonSerializer.Serialize(check, ServerJsonContext.Default.PersonCheck)))
        : string.Empty;

    /// <summary>The line about the manual tests of this session; null when its work needs no person.</summary>
    public async Task<ManualStatus?> StatusAsync(PersistedSession session) =>
        session.State is { IsDocumentSession: false, IsFeatureSession: false } && _records.OfSession(session) is { Record.Closed: null } own ? await StatusOfAsync(own) : null;

    /// <summary>The records of other work in this repository that wait for a release, a fix or a comment, so that an agent that did not do the work can go on.</summary>
    public async Task<IReadOnlyList<ManualStatus>?> ElsewhereAsync(PersistedSession session)
    {
        var own = _records.Present(session)?.Record.Id;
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
