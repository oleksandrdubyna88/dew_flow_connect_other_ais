using CoaiMcp.Core.Consultation;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>What <c>--log --paged</c> is asked about the consultations (issue #1266), and the duties read from the sessions.</summary>
internal static class ConsultStatsRead
{
    public const string WorkFlag = "--calls-work";
    public const string StepFlag = "--calls-step";

    /// <summary>Why it cannot be asked like this, or nothing. A flag without its value would list every call as if they were the chosen ones.</summary>
    public static string? WhyNot(string[] args) =>
        new[] { WorkFlag, StepFlag }.FirstOrDefault(flag => Array.IndexOf(args, flag) >= 0 && !Program.Flags(args).ContainsKey(flag)) is { } empty
            ? $"{empty} needs a value: a work's key, or a step such as {ConsultSteps.BeforePlan}."
            : null;

    public static ConsultAsked Asked(string[] args, string dataDir, Func<string, string?> env, Action<string> warn)
    {
        var flags = Program.Flags(args);

        return new ConsultAsked(
            new ConsultCallsAsked(flags.GetValueOrDefault(WorkFlag, string.Empty), flags.GetValueOrDefault(StepFlag, string.Empty)),
            DutiesOf(dataDir, env, warn));
    }

    /// <summary>The duties of a work from its session file; nothing at all while this installation does not ask for the consultations.</summary>
    private static ConsultDutiesOf? DutiesOf(string dataDir, Func<string, string?> env, Action<string> warn)
    {
        if (!PanelSettings.FromEnvironment(SettingsFile.Layer(dataDir, env, warn)).OwesConsultations)
        {
            return null;
        }

        var sessions = new SessionStore(dataDir);

        return (repoPath, branch) => Standing(sessions, repoPath, branch);
    }

    /// <remarks>The file as it lies, and not <c>Load</c>: that one may convert an old session on disk, and this is a read — of another program's folder, with <c>--claude-folder</c>.</remarks>
    private static IReadOnlyDictionary<string, string> Standing(SessionStore sessions, string repoPath, string branch)
    {
        try
        {
            return sessions.LoadFile(sessions.FileFor(repoPath, branch)) is { Duties: not null } session
                ? ConsultSteps.Owable
                    .Select(step => (Step: step, Word: ConsultDuties.Standing(session.State, session.Duties, step)))
                    .ToDictionary(one => one.Step, one => one.Word)
                : new Dictionary<string, string>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or SessionStoreException)
        {
            return new Dictionary<string, string>(); // unreadable is not known, which is an empty word
        }
    }
}
