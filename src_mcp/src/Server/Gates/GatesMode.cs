using System.Text.Json;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server.Gates;

/// <summary>One gate file as the sidebar and the gate panel read it.</summary>
public sealed record GateRow(
    string FileId,
    string Gate,
    string Repo,
    string Branch,
    string Title,
    DateTime Created,
    string State,
    string? Chosen,
    string? By,
    string? Note,
    string Path,
    string Sha256,
    string PageScriptHash,
    string FrameScriptHash,
    IReadOnlyList<GateCard> Cards,
    string Recommended);

/// <summary>What <c>--gate-choose</c> prints: <c>recorded</c>, <c>badrequest</c> or <c>stale</c>, and the sentence for the panel.</summary>
public sealed record GateChooseAnswer(string Outcome, string Sentence);

/// <summary>What <c>--gates-json</c> prints.</summary>
public sealed record GatesListing(IReadOnlyList<GateRow> Files);

/// <summary>
/// The gates' two one-shot modes (issue #1174): <c>--gates-json</c> for the sidebar, <c>--gate-choose</c> for a person's click.
/// </summary>
internal static class GatesMode
{
    /// <summary>A recorded choice.</summary>
    public const int Done = 0;

    /// <summary>A bad request.</summary>
    public const int BadRequest = 65;

    /// <summary>Stale: not the current file, or already chosen.</summary>
    public const int Stale = 75;

    /// <summary>How many finished files per gate are listed besides every one that waits.</summary>
    public const int FinishedPerGate = 20;

    /// <summary><c>--gates-json</c>: every file that waits for a decision, and the newest finished ones per gate.</summary>
    public static int List(Func<string, string?> env, TextWriter output, TimeProvider clock, Func<Core.Notices.ServerNotice, bool>? notice)
    {
        var settings = PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env));
        output.WriteLine(JsonSerializer.Serialize(Listing(settings, clock, notice), ServerJsonContext.Default.GatesListing));
        return Done;
    }

    /// <summary>The listing itself, a stuck pick repaired on the way (plan section 9).</summary>
    internal static GatesListing Listing(PanelSettings settings, TimeProvider clock, Func<Core.Notices.ServerNotice, bool>? notice)
    {
        // A meta that says chosen or redraw was written after its choice.json, so only the newest of those are opened further; a
        // meta that still says waiting or picking is checked against its choice.json (a process may have died in between).
        var open = new List<GateRow>();
        var done = new List<(string Folder, GateMeta Meta)>();
        foreach (var (folder, stored) in GateFiles.All(settings.DataDir))
        {
            if (stored.FinalSha256.Length == 0)
            {
                continue; // reviewed, never shown
            }

            if (stored.State is not (GateStates.Waiting or GateStates.Picking))
            {
                done.Add((folder, stored));
                continue;
            }

            var row = RowOf(folder, GateChoices.Unstuck(folder, stored, clock, notice));
            if (row.State is GateStates.Waiting or GateStates.Picking)
            {
                open.Add(row);
            }
            else
            {
                done.Add((folder, stored with { State = row.State }));
            }
        }

        var finished = done.GroupBy(d => d.Meta.Gate)
            .SelectMany(g => g.OrderByDescending(d => d.Meta.Created).Take(FinishedPerGate))
            .Select(d => RowOf(d.Folder, d.Meta));
        return new GatesListing([.. open.Concat(finished).OrderByDescending(r => r.Created)]);
    }

    private static GateRow RowOf(string folder, GateMeta meta)
    {
        var choice = GateFiles.ReadChoice(folder);
        var state = choice is null ? meta.State : choice.Choice == GateChoices.Neither ? GateStates.Redraw : GateStates.Chosen;
        return new GateRow(meta.FileId, meta.Gate, meta.RepoPath, meta.Branch, meta.Title, meta.Created, state,
            choice?.Choice, choice?.By, choice is { Note.Length: > 0 } ? choice.Note : null, System.IO.Path.Combine(folder, "gate.html"),
            meta.FinalSha256, meta.PageScriptHash, meta.FrameScriptHash, meta.Cards, meta.Recommended);
    }

    /// <summary><c>--gate-choose --file &lt;id&gt; --sha256 &lt;hex&gt; --choice &lt;v1|v2|v3|neither&gt; [--note-file &lt;path&gt;]</c>.</summary>
    public static int Choose(
        IReadOnlyList<string> args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock,
        Func<Core.Notices.ServerNotice, bool>? notice)
    {
        var named = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] is "--file" or "--sha256" or "--choice" or "--note-file" && i + 1 < args.Count)
            {
                named[args[i]] = args[++i];
            }
            else
            {
                note($"--gate-choose: '{args[i]}' is not one of --file, --sha256, --choice, --note-file (each with a value)");
                return BadRequest;
            }
        }

        if (!named.TryGetValue("--file", out var file) || !named.TryGetValue("--sha256", out var sha) || !named.TryGetValue("--choice", out var choice))
        {
            note("--gate-choose needs --file, --sha256 and --choice");
            return BadRequest;
        }

        var text = string.Empty;
        if (named.TryGetValue("--note-file", out var noteFile))
        {
            try
            {
                text = File.ReadAllText(noteFile);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                note($"--gate-choose: the note file could not be read: {e.Message}");
                return BadRequest;
            }
        }

        var settings = PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env));
        var store = new SessionStore(settings.DataDir, settings.Rounds.Catalog);
        var answer = GateChoices.Record(settings.DataDir, store, file, sha, choice.Trim().ToLowerInvariant(), text, "person", [], clock, notice);
        output.WriteLine(JsonSerializer.Serialize(new GateChooseAnswer(answer.Outcome.ToString().ToLowerInvariant(), answer.Sentence), ServerJsonContext.Default.GateChooseAnswer));
        note(answer.Sentence);
        return answer.Outcome switch
        {
            ChoiceOutcome.Recorded => Done,
            ChoiceOutcome.BadRequest => BadRequest,
            _ => Stale,
        };
    }
}
