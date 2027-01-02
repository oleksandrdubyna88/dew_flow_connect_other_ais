using CoaiMcp.Core.Consultation;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>--log --paged</c> is asked about the consultations (issue #1266), and the duties read from the sessions.</summary>
internal static class ConsultStatsRead
{
    public const string WorkFlag = "--calls-work";
    public const string StepFlag = "--calls-step";

    /// <summary>The page asks every few seconds, and a session is a whole file to read.</summary>
    private const int MostSessions = 200;

    /// <summary>Why it cannot be asked like this, or nothing. A flag without its value would list every call as if they were the chosen ones.</summary>
    public static string? WhyNot(string[] args) =>
        new[] { WorkFlag, StepFlag }.FirstOrDefault(flag => Array.IndexOf(args, flag) >= 0 && !Program.Flags(args).ContainsKey(flag)) is { } empty
            ? $"{empty} needs a value: a work's key, or a step such as {ConsultSteps.BeforePlan}."
            : null;

    public static ConsultAsked Asked(string[] args, string dataDir, Func<string, string?> env, Action<string> warn)
    {
        var flags = Program.Flags(args);

        return Asked(
            new ConsultCallsAsked(flags.GetValueOrDefault(WorkFlag, string.Empty), flags.GetValueOrDefault(StepFlag, string.Empty)),
            OfTheSessions(dataDir, env, warn), dataDir);
    }

    private static ConsultAsked Asked(ConsultCallsAsked calls, SessionStore? sessions, string dataDir) => sessions is null
        ? new ConsultAsked(calls)
        : new ConsultAsked(calls, (repoPath, branch) => Standing(sessions, dataDir, repoPath, branch), since => Open(sessions, since));

    /// <summary>The sessions the duties are read from; nothing at all while this installation does not ask for the consultations.</summary>
    private static SessionStore? OfTheSessions(string dataDir, Func<string, string?> env, Action<string> warn) =>
        PanelSettings.FromEnvironment(SettingsFile.Layer(dataDir, env, warn)).OwesConsultations ? new SessionStore(dataDir) : null;

    /// <summary>The works that owe consultations: a session of a branch that this version or a later one opened.</summary>
    internal static IReadOnlyList<OpenWork> Open(SessionStore sessions, string since) =>
        [.. sessions.TouchedSince(RecordFiles.Parse(since, DateTime.MinValue), MostSessions)
            .Where(one => one.Session is { Duties: not null, State: { IsDocumentSession: false, IsFeatureSession: false } })
            .Select(one => new OpenWork(one.Session.State.RepoPath, one.Session.State.Branch, ConsultationStore.Stamp(one.TouchedUtc)))];

    /// <remarks>The file as it lies, and not <c>Load</c>: that one may convert an old session on disk, and this is a read — of another program's folder, with <c>--claude-folder</c>.</remarks>
    private static IReadOnlyDictionary<string, string> Standing(SessionStore sessions, string dataDir, string repoPath, string branch)
    {
        try
        {
            if (sessions.LoadFile(sessions.FileFor(repoPath, branch)) is not { Duties: not null } session)
            {
                return new Dictionary<string, string>();
            }

            var place = ManualTests.ManualGate.PlaceOf(session.State, ManualTests.ManualFiles.OfSession(dataDir, session.State.SessionId).LastOrDefault());

            return ConsultSteps.Owable.ToDictionary(step => step, step => ConsultDuties.Standing(place, session.Duties, step));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or SessionStoreException)
        {
            return new Dictionary<string, string>(); // unreadable is not known, which is an empty word
        }
    }
}
