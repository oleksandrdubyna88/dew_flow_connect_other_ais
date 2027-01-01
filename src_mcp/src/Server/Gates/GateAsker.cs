using CoaiMcp.Runners.Processes;
using CoaiMcp.Store;

namespace CoaiMcp.Server.Gates;

/// <summary>Who asks at a gate (issue #1254): the tmux session and the conversation of the agent that drew the file, each null when it is not known.</summary>
/// <remarks>
/// A person sees terminals by the name of their tmux session, and a saved session by the id of its conversation. This server is a child of the
/// agent, so its own environment says both. Neither is ever worth a failed round: whatever goes wrong, the file is drawn and its asker is not known.
/// </remarks>
internal readonly record struct GateAsker(string? Terminal, string? Caller)
{
    /// <summary>The longest name that is taken: what the extension saves of a session's name.</summary>
    public const int LongestName = 64;

    /// <summary>tmux answers in milliseconds. One that does not costs a call at most a second, both waits together.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(800);

    private static readonly TimeSpan Drain = TimeSpan.FromMilliseconds(200);

    /// <summary>Asks tmux for the session of this process's own pane, and reads which conversation calls.</summary>
    /// <param name="home">Where Claude keeps which conversation a process is in now.</param>
    public static async Task<GateAsker> OfAsync(IProcessLauncher launcher, Func<string, string?> env, ClaudeHome home, CancellationToken ct) =>
        new(await TerminalAsync(launcher, env, ct), CallerOf(env, home));

    /// <summary><paramref name="meta"/> with what is known now; what is not known leaves the earlier answer, but never the terminal of another conversation.</summary>
    public GateMeta Of(GateMeta meta) => meta with { Terminal = Terminal ?? (IsAnotherThan(meta) ? null : meta.Terminal), Caller = Caller ?? meta.Caller };

    private bool IsAnotherThan(GateMeta meta) => Caller is not null && meta.Caller is not null && Caller != meta.Caller;

    /// <summary>An id that the operator stated stands. Claude's own is asked of its registry first: the variable is stale after <c>/clear</c>.</summary>
    private static string? CallerOf(Func<string, string?> env, ClaudeHome home)
    {
        var said = CallerIdentity.From(env);
        var now = said.Vendor == CallerIdentity.Claude ? CallerTranscriptLocator.SessionFor(env, home).Id : string.Empty;

        return new[] { now, said.Id }.FirstOrDefault(id => id.Length > 0);
    }

    private static async Task<string?> TerminalAsync(IProcessLauncher launcher, Func<string, string?> env, CancellationToken ct)
    {
        var pane = env("TMUX") is { Length: > 0 } ? env("TMUX_PANE") : null;
        return pane is { Length: > 0 } ? await SessionOfAsync(launcher, pane, ct) : null;
    }

    private static async Task<string?> SessionOfAsync(IProcessLauncher launcher, string pane, CancellationToken ct)
    {
        try
        {
            var said = await launcher.RunAsync(
                new ProcessRequest("tmux", ["display-message", "-p", "-t", pane, "#{session_name}"], Path.GetTempPath()) { Timeout = Patience, DrainGrace = Drain }, ct);
            return said is { ExitCode: 0, TimedOut: false } ? NameIn(said.StdOut) : null;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return null; // no tmux to start: the name is not known
        }
    }

    /// <summary>The one line tmux printed, when it can be a session's name.</summary>
    private static string? NameIn(string output)
    {
        var name = output.TrimEnd('\r', '\n');
        return name.Length is > 0 and <= LongestName && !name.Any(char.IsControl) ? name : null;
    }
}
