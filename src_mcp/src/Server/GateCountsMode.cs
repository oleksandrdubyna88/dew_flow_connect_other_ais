using System.Text.Json;
using CoaiMcp.Install;
using CoaiMcp.Server.Rounds;
using CoaiMcp.Store;

namespace CoaiMcp.Server;

/// <summary>
/// <c>--gate-counts [--now &lt;utc instant&gt;] [(--claude-folder | --given-folder) [--store &lt;id&gt;]]</c>: how often each stop of the map
/// of the gates ran in the trailing thirty days and when it last did, for the extension's map (issue #1274).
/// </summary>
/// <remarks>
/// <para><b>A mode of its own</b> for the reason <c>--round-counts</c> is one: a server too old for it answers 64, and the map says so beside
/// a drawing that still works. <c>--round-counts</c> counts per vendor row over at most a week; this counts per stop, skips and questions too.</para>
/// <para><b>Exit codes.</b> 0 with the JSON, noughts when there is no database yet; 65 for a bad argument; 74 for a database or a folder that
/// will not read; 75 when the folder is another one than <c>--store</c> names. Never 64.</para>
/// </remarks>
internal static class GateCountsMode
{
    internal const string Mode = "--gate-counts";

    internal const string Usage =
        Mode + " takes at most `--now <ISO-8601 UTC instant>` and one of `--claude-folder` and `--given-folder`, that one with `--store <id>` or without, each once";

    private const int BadRequest = 65;

    private static readonly string[] Folders = [DataFolder.ClaudeFlag, ClaudeStore.GivenFlag];
    private const string NowFlag = "--now";
    private static readonly string[] Valued = [NowFlag, ClaudeStore.StoreFlag];

    internal static int Run(string[] args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock)
    {
        if (!Understood(args, out var given))
        {
            return Refused(Usage, BadRequest, note);
        }

        if (!Countable(given.GetValueOrDefault(NowFlag), clock, out var now))
        {
            return Refused($"{Mode} {NowFlag} needs an ISO-8601 UTC instant, such as 2026-10-10T12:00:00Z; '{given[NowFlag]}' is not one", BadRequest, note);
        }

        // With a folder this makes it the data folder of this process, so that the read below is of that one.
        var entered = ClaudeStore.Enter(args, env);

        return entered.Code == 0 ? Answer(entered.Store, now.UtcDateTime, env, output, note) : Refused(entered.Why, entered.Code, note);
    }

    /// <summary>The clock's instant, or the one that is asked for when a whole window is before it.</summary>
    private static bool Countable(string? asked, TimeProvider clock, out DateTimeOffset now)
    {
        now = clock.GetUtcNow();

        return asked is null || (Program.TryParseInstant(asked, out now) && now.UtcDateTime - DateTime.MinValue >= GateCounts.Window);
    }

    /// <summary>Every word is known, none is there twice, a flag with a value has one, and one folder at most is named.</summary>
    /// <param name="given">Each flag with its value, or with nothing for a flag that takes none.</param>
    private static bool Understood(string[] args, out Dictionary<string, string> given)
    {
        given = new(StringComparer.Ordinal);
        var rest = new Queue<string>(args.Skip(1));
        while (rest.TryDequeue(out var flag))
        {
            if (!Took(flag, rest, given))
            {
                return false;
            }
        }

        return given.Keys.Count(Folders.Contains) <= 1;
    }

    private static bool Took(string flag, Queue<string> rest, Dictionary<string, string> given)
    {
        var value = string.Empty;

        return (Folders.Contains(flag) || (Valued.Contains(flag) && rest.TryDequeue(out value))) && given.TryAdd(flag, value);
    }

    private static int Answer(LoggedStore? store, DateTime nowUtc, Func<string, string?> env, TextWriter output, Action<string> note)
    {
        try
        {
            var answer = GateCounts.Read(PanelSettings.FromEnvironment(env).DataDir, store, nowUtc);
            output.WriteLine(JsonSerializer.Serialize(answer, ServerJsonContext.Default.GateCountsAnswer));

            return 0;
        }
        catch (Exception e) when (Program.Unreadable(e))
        {
            return Refused(Program.WhyUnreadable(e), ClaudeStore.NotRead, note);
        }
    }

    private static int Refused(string why, int code, Action<string> note)
    {
        note(why);

        return code;
    }
}
