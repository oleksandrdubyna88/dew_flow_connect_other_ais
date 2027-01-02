using System.Globalization;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server.ManualTests;

/// <summary>Makes and finds the records of manual tests (issue #1264).</summary>
internal sealed class ManualRecords(string dataDir, TimeProvider clock)
{
    /// <summary>
    /// The record of this session's present work, made or brought up to date first when the last settled tests round is not in one yet: after the <c>resolve</c> of that round, or
    /// on the next call when the server died in between. Null when that work needs no person. Each round is taken once, by its number in the session.
    /// </summary>
    public ManualHistory? OfSession(PersistedSession session)
    {
        if (!IsBehind(session) || session.Manual is not { } round)
        {
            return Present(session);
        }

        using var held = ManualFiles.Lock(dataDir) ?? throw new IOException("the manual tests of this data folder are being written by another call; try again in a moment");
        if (!Taken(session.State.SessionId, round))
        {
            Take(session, round);
        }

        return Present(session);
    }

    /// <summary>
    /// The newest record of the session, as long as its work goes on or its later checks are open. A sealed one is still the answer until a later tests round is settled: work that needs no
    /// person has no record, and the one before it is named apart. A pure read.
    /// </summary>
    public ManualHistory? Present(PersistedSession session) => Present(dataDir, session);

    /// <summary>The same for a reader that only has the data folder.</summary>
    internal static ManualHistory? Present(string dataDir, PersistedSession session) =>
        ManualFiles.OfSession(dataDir, session.State.SessionId).LastOrDefault() is { } last && !(last.Sealed && session.Manual is { Settled: true } round && round.Round > last.Record.TestsRound) ? last : null;

    /// <summary>How many rounds the other records of its session have.</summary>
    internal static int RoundsBefore(string dataDir, ManualHistory own) =>
        ManualFiles.OfSession(dataDir, own.Record.SessionId).Where(one => one.Record.Id != own.Record.Id).Sum(one => one.Rounds.Count);

    /// <summary>Whether the last settled tests round is not in a record yet.</summary>
    public bool IsBehind(PersistedSession session) => session.Manual is { Settled: true } round && !Taken(session.State.SessionId, round);

    private IReadOnlyList<ManualHistory> Of(string sessionId) => ManualFiles.OfSession(dataDir, sessionId);

    private bool Taken(string sessionId, TestsRoundChecks round) => round.Person.Checks.Count == 0 && Open(sessionId) is null
        || Of(sessionId).Any(one => one.Record.TestsRound >= round.Round);

    /// <summary>The record that a tests round of this session goes into; null when it makes a new one.</summary>
    public ManualHistory? Open(string sessionId) => Of(sessionId).LastOrDefault(one => !one.Sealed);

    private void Take(PersistedSession session, TestsRoundChecks round)
    {
        if (Open(session.State.SessionId) is { } open)
        {
            ManualFiles.Write(dataDir, open.With(round));
            return;
        }

        var state = session.State;
        var id = $"{state.SessionId}-m{(Of(state.SessionId).Count + 1).ToString(CultureInfo.InvariantCulture)}";
        ManualFiles.Write(dataDir, new ManualRecord(
            id, state.SessionId, state.RepoPath, GitFolders.CommonDir(state.RepoPath) ?? string.Empty, state.Branch, clock.GetUtcNow().UtcDateTime, round.Round, round.Sha,
            round.Person.Checks, [], round.Remarks ?? [], [], round.Person.OverLimit, RepoName: RepositoryName.Of(state.RepoPath)));
    }

    /// <summary>Whether a record is of the repository at <paramref name="repoPath"/>, whichever of its checkouts that is.</summary>
    public static bool IsOf(ManualRecord record, string repoPath) => (GitFolders.CommonDir(repoPath) ?? string.Empty) == record.CommonDir;

    /// <summary>The records of the repository at <paramref name="repoPath"/>, whichever checkout they came from.</summary>
    public IReadOnlyList<ManualHistory> InRepository(string repoPath) =>
        GitFolders.CommonDir(repoPath) is { Length: > 0 } common
            ? [.. ManualFiles.All(dataDir).Where(one => one.Record.CommonDir == common).OrderByDescending(one => one.Record.Created)]
            : [];

    /// <summary>
    /// What <c>resolve</c> keeps of a tests round that ended its stage: the checks are settled now, and a finding against an "after" check that the agent rejected stays with that check.
    /// A finding belongs to a check when its title or its text has the check's id in backticks; more than one is kept with the same check.
    /// </summary>
    public static TestsRoundChecks? Settled(TestsRoundChecks? round, IReadOnlyList<Decision> decisions) => round is null
        ? null
        : round with { Settled = true, Remarks = [.. round.Person.Of(PersonCheck.After).Select(check => RemarkOn(check, decisions)).OfType<CheckRemark>()] };

    private static CheckRemark? RemarkOn(PersonCheck check, IReadOnlyList<Decision> decisions)
    {
        var named = decisions.OfType<Decision.Rejected>().Where(one => Names(one.Finding, check.Id)).ToList();

        return named.Count == 0
            ? null
            : new CheckRemark(check.Id, Joined(named.Select(one => $"{one.Finding.Title}. {one.Finding.Why} {one.Finding.Fix}")), Joined(named.Select(one => one.Reason)));
    }

    private static string Joined(IEnumerable<string> texts) => string.Join("\n\n", texts.Select(text => text.Trim()));

    private static bool Names(Finding finding, string id) =>
        $"{finding.Title}\n{finding.Why}\n{finding.Fix}".Contains($"`{id}`", StringComparison.Ordinal);
}
