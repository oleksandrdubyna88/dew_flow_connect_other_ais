using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Install;

namespace CoaiMcp.Server.Gates;

/// <summary>One gate file as the sidebar, the Logs page and the gate panel read it. <c>Decided</c> (UTC) is absent while nothing is chosen.
/// <c>Terminal</c> is the tmux session of the agent that drew it and <c>Caller</c> its conversation; each is absent when it is not known. <c>Images</c> are the pictures of the note with their absolute paths here; absent without any.</summary>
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
    string Recommended,
    DateTime? Decided = null,
    string? Terminal = null,
    string? Caller = null,
    IReadOnlyList<GateImagePath>? Images = null)
{
    /// <summary>The name of the repository; absent in a file of a server before it, and then the reader takes the folder.</summary>
    public string? RepoName { get; init; }

    /// <summary>What a row of the manual tests says more (issue #1264); absent for the drawn gates.</summary>
    public ManualTests.ManualRowPart? Manual { get; init; }
}

/// <summary>What <c>--gate-choose</c> and <c>--gate-choose-images</c> print: <c>recorded</c>, <c>badrequest</c>, <c>stale</c> or <c>notkept</c>, and the sentence for the panel.</summary>
public sealed record GateChooseAnswer(string Outcome, string Sentence);

/// <summary>What <c>--gates-json</c> prints. <c>DataDir</c>, the folder that was read, is there only with <c>--claude-folder</c>: a caller on another side knows by it that the flag was understood (3.1.0 passes it over).
/// <c>More</c> is there only with <c>--history</c>: whether older finished files exist that are not listed.
/// <c>NoteImages</c> says that this server takes pictures in a note (<c>--gate-choose-images</c>); one before issue #1255 does not say it.
/// <c>DrawsPages</c> says that it draws the page of a waiting file (<c>--gate-draw</c>, issue #1305).</summary>
public sealed record GatesListing(IReadOnlyList<GateRow> Files, string? DataDir = null, bool? More = null, bool NoteImages = true, bool DrawsPages = true)
{
    /// <summary>Work whose checks for a person stand in no round yet, or were closed untested; absent without any.</summary>
    public IReadOnlyList<ManualTests.ManualFeature>? ManualFeatures { get; init; }
}

/// <summary>
/// The gates' one-shot modes: <c>--gates-json</c> for the sidebar, <c>--gate-choose</c> for a person's click (issue #1174), <c>--gate-choose-images</c> for a click whose note has screenshots (issue #1255), <c>--gate-page</c>, the stored page of a file, for a window on another side (issue #1217), and <c>--gate-draw</c>, the page as this version draws it (issue #1305).
/// </summary>
/// <remarks>
/// With <c>--claude-folder</c> each of them reads the data folder that Claude Code's <c>coai</c> entry names on THIS side, so a window that reaches this side by any road needs no path of it.
/// </remarks>
internal static class GatesMode
{
    /// <summary>A recorded choice.</summary>
    public const int Done = 0;

    /// <summary>A bad request.</summary>
    public const int BadRequest = 65;

    /// <summary>The data folder is not known or not there, the page could not be read, or the pictures of a note could not be written.</summary>
    public const int NotRead = 74;

    /// <summary>There is no such file, or no such picture.</summary>
    public const int NoFile = 66;

    /// <summary>Stale: not the current file, or already chosen.</summary>
    public const int Stale = 75;

    /// <summary>
    /// Makes the folder Claude Code uses here the data folder of THIS process when <paramref name="args"/> ask for it, and answers the arguments without the flag. A refusal is the sentence for exit <see cref="NotRead"/>:
    /// the folder is not known, or the named one is not there (a drive that is not connected must not read as "no files").
    /// </summary>
    public static (IReadOnlyList<string> Args, bool OfClaude, string Refusal) Folder(IReadOnlyList<string> args, Func<string, string?> env)
    {
        if (!args.Contains(DataFolder.ClaudeFlag))
        {
            return (args, false, string.Empty);
        }

        return ([.. args.Where(arg => arg != DataFolder.ClaudeFlag)], true, DataFolder.EnterClaude(env).Refusal);
    }

    /// <summary>How many finished files per gate are listed besides every one that waits.</summary>
    public const int FinishedPerGate = 20;

    /// <summary>Asks <c>--gates-json</c> for the long list of the Logs page. A server before issue #1228 passes the word over and answers the short list.</summary>
    public const string HistoryFlag = "--history";

    /// <summary>How many finished files the long list holds at most, both gates together.</summary>
    public const int FinishedInHistory = 200;

    /// <summary>How much JSON the long list may be, in bytes: a caller on another side reads at most 1 MB, and one over CredsForDevs 256 KB packed. A file that waits is listed whatever the size.</summary>
    public const int HistoryBytes = 600 * 1024;

    /// <summary><c>--gates-json [--history]</c>: every file that waits for a decision, and the newest finished ones.</summary>
    public static int List(bool ofClaude, bool history, Func<string, string?> env, TextWriter output, TimeProvider clock, Func<Core.Notices.ServerNotice, bool>? notice)
    {
        var settings = PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env));
        var listing = Listing(settings, clock, notice, history);
        output.WriteLine(JsonSerializer.Serialize(ofClaude ? listing with { DataDir = settings.DataDir } : listing, ServerJsonContext.Default.GatesListing));
        return Done;
    }

    /// <summary><c>--gate-page --file &lt;id&gt; --sha256 &lt;hex&gt;</c>: the stored page of a shown file, byte for byte, when the hash is that file's.</summary>
    public static int Page(IReadOnlyList<string> args, Func<string, string?> env, Stream output, Action<string> note) =>
        Printed("--gate-page", args, env, note, (_, file) =>
        {
            using var page = File.OpenRead(System.IO.Path.Combine(file.Folder, GateFiles.Page));
            page.CopyTo(output);
            output.Flush();
        });

    /// <summary>
    /// <c>--gate-draw --file &lt;id&gt; --sha256 &lt;hex&gt;</c> (issue #1305): the page of a shown file with the hashes of its two scripts, as one JSON object. A file that waits for a choice
    /// is drawn with the kit of THIS binary, any other one is given as it is stored (<see cref="GateDrawing"/>). Nothing is written.
    /// </summary>
    /// <remarks>
    /// A mode of its own, and the listing says <c>drawsPages</c>: an extension before it takes the hashes from the listing, and a drawn page in <c>--gate-page</c> would be dead in its panel.
    /// </remarks>
    public static int Draw(IReadOnlyList<string> args, Func<string, string?> env, Stream output, Action<string> note) =>
        Printed("--gate-draw", args, env, note, (settings, file) =>
        {
            var page = GateDrawing.Of(settings, file);
            using var json = new Utf8JsonWriter(output, PageJson);
            json.WriteStartObject();
            json.WriteString("html", page.Html);
            json.WriteString("pageScriptHash", page.PageScriptHash);
            json.WriteString("frameScriptHash", page.FrameScriptHash);
            json.WriteEndObject();
        });

    /// <summary>A page is mostly tags, and the default escaping makes six bytes of each of their brackets: the way through CredsForDevs holds 256 KB packed.</summary>
    private static readonly JsonWriterOptions PageJson = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Finds the shown file that <paramref name="args"/> name, of the very content they name, and lets <paramref name="print"/> write its page.</summary>
    private static int Printed(string mode, IReadOnlyList<string> args, Func<string, string?> env, Action<string> note, Action<PanelSettings, ShownGateFile> print)
    {
        if (args is not ["--file", var id, "--sha256", var sha])
        {
            note($"{mode} needs --file <id> and --sha256 <hex>, in this order");
            return BadRequest;
        }

        var settings = PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env));
        if (GateFiles.Shown(settings.DataDir, id) is not { } file)
        {
            note($"there is no shown gate file '{id}' in this data folder");
            return BadRequest;
        }

        if (!string.Equals(sha, file.Meta.FinalSha256, StringComparison.OrdinalIgnoreCase))
        {
            note("This file is no longer current: its SHA-256 is not the one that was listed.");
            return Stale;
        }

        try
        {
            print(settings, file);
            return Done;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"The page of '{id}' could not be read: {e.Message}");
            return NotRead;
        }
    }

    /// <summary>The listing itself, a stuck pick repaired on the way (plan section 9).</summary>
    internal static GatesListing Listing(PanelSettings settings, TimeProvider clock, Func<Core.Notices.ServerNotice, bool>? notice, bool history = false)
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

        var manual = ManualTests.ManualFiles.All(settings.DataDir);
        var rounds = ManualTests.ManualRows.Of(settings.DataDir, manual);
        var features = ManualTests.ManualRows.Features(manual, history ? FinishedInHistory : 0) is { Count: > 0 } some ? some : null;
        open.AddRange(rounds.Where(row => row.State == ManualTests.ManualRows.Waiting));
        var sent = rounds.Where(row => row.State != ManualTests.ManualRows.Waiting).OrderByDescending(row => row.Created).ToList();
        if (history)
        {
            var newest = History(open, done.Select(d => RowOf(d.Folder, d.Meta)).Concat(sent));
            return new GatesListing(Listed(settings, open.Concat(newest)), More: newest.Count < done.Count + sent.Count) { ManualFeatures = features };
        }

        var finished = done.GroupBy(d => d.Meta.Gate)
            .SelectMany(g => g.OrderByDescending(d => d.Meta.Created).Take(FinishedPerGate))
            .Select(d => RowOf(d.Folder, d.Meta));
        return new GatesListing(Listed(settings, open.Concat(finished).Concat(sent.Take(FinishedPerGate)))) { ManualFeatures = features };
    }

    private static IReadOnlyList<GateRow> Listed(PanelSettings settings, IEnumerable<GateRow> rows) =>
        GateCallers.Fill(settings.DataDir, [.. rows.OrderByDescending(r => r.Created)]);

    /// <summary>The finished files decided last that fit beside the open ones.</summary>
    private static List<GateRow> History(List<GateRow> open, IEnumerable<GateRow> done)
    {
        var left = HistoryBytes - open.Sum(SizeOf);
        var rows = new List<GateRow>();
        foreach (var row in done.OrderByDescending(r => r.Decided ?? r.Created).Take(FinishedInHistory))
        {
            left -= SizeOf(row);
            if (left < 0)
            {
                break;
            }

            rows.Add(row);
        }

        return rows;
    }

    private static int SizeOf(GateRow row) => JsonSerializer.SerializeToUtf8Bytes(row, ServerJsonContext.Default.GateRow).Length;

    private static GateRow RowOf(string folder, GateMeta meta)
    {
        var choice = GateFiles.ReadChoice(folder);
        return new GateRow(meta.FileId, meta.Gate, meta.RepoPath, meta.Branch, meta.Title, meta.Created, GateStates.Of(meta, choice),
            choice?.Choice, choice?.By, choice is { Note.Length: > 0 } ? choice.Note : null, System.IO.Path.Combine(folder, GateFiles.Page),
            meta.FinalSha256, meta.PageScriptHash, meta.FrameScriptHash, meta.Cards, meta.Recommended, choice?.Time, meta.Terminal, meta.Caller, GateImages.Of(folder, choice))
        {
            RepoName = meta.RepoName,
        };
    }

    /// <summary><c>--gate-choose --file &lt;id&gt; --sha256 &lt;hex&gt; --choice &lt;v1|v2|v3|neither&gt; [--note-file &lt;path&gt;]</c>. A path <c>-</c> is stdin: a caller on another side has no file here.</summary>
    public static int Choose(
        IReadOnlyList<string> args, Func<string, string?> env, Func<Stream> input, TextWriter output, Action<string> note, TimeProvider clock,
        Func<Core.Notices.ServerNotice, bool>? notice)
    {
        if (Named(args, "--gate-choose", "--note-file", note) is not { } named)
        {
            return BadRequest;
        }

        var text = string.Empty;
        if (named.Last is { } noteFile)
        {
            try
            {
                text = noteFile == "-" ? new StreamReader(input(), Encoding.UTF8).ReadToEnd() : File.ReadAllText(noteFile);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                note($"--gate-choose: the note file could not be read: {e.Message}");
                return BadRequest;
            }
        }

        return Recorded(named, text, [], env, output, note, clock, notice);
    }

    /// <summary>
    /// <c>--gate-choose-images --file &lt;id&gt; --sha256 &lt;hex&gt; --choice &lt;v1|v2|v3|neither&gt; --in -</c>: the same, with the note and its pictures as JSON on stdin
    /// (<see cref="GateNoteWithImages"/>). A mode of its own, so that a server before issue #1255 exits with 64 and records nothing.
    /// </summary>
    public static int ChooseWithImages(
        IReadOnlyList<string> args, Func<string, string?> env, Func<Stream> input, TextWriter output, Action<string> note, TimeProvider clock,
        Func<Core.Notices.ServerNotice, bool>? notice)
    {
        if (Named(args, ChooseImagesMode, "--in", note) is not { } named)
        {
            return BadRequest;
        }

        if (named.Last != "-")
        {
            note($"{ChooseImagesMode} needs --in - : the note and its pictures come through stdin");
            return BadRequest;
        }

        var (sent, problem) = Sent(input);
        var (images, wrong) = sent is null ? ([], problem) : GateImages.Check(sent.Images ?? []);
        if (wrong.Length > 0)
        {
            return Said(new(ChoiceOutcome.BadRequest, $"Nothing was recorded: {wrong}."), output, note);
        }

        return Recorded(named, sent!.Note ?? string.Empty, images, env, output, note, clock, notice);
    }

    /// <summary>The word of <see cref="ChooseWithImages"/>.</summary>
    private const string ChooseImagesMode = "--gate-choose-images";

    /// <summary>A choice as the arguments name it. <c>Last</c> is the value of the mode's own fourth argument, null without it.</summary>
    private sealed record NamedChoice(string File, string Sha256, string Choice, string? Last);

    private static NamedChoice? Named(IReadOnlyList<string> args, string mode, string last, Action<string> note)
    {
        string[] known = ["--file", "--sha256", "--choice", last];
        var named = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i += 2)
        {
            if (!known.Contains(args[i]) || i + 1 == args.Count)
            {
                note($"{mode}: '{args[i]}' is not one of {string.Join(", ", known)} (each with a value)");
                return null;
            }

            named[args[i]] = args[i + 1];
        }

        if (!known.Take(3).All(named.ContainsKey))
        {
            note($"{mode} needs --file, --sha256 and --choice");
            return null;
        }

        return new(named["--file"], named["--sha256"], named["--choice"], named.GetValueOrDefault(last));
    }

    /// <summary>The note and its pictures from stdin, never more than <see cref="GateImages.MostInput"/> bytes of it; or what is wrong. Nothing of them is said.</summary>
    private static (GateNoteWithImages? Sent, string Problem) Sent(Func<Stream> input)
    {
        try
        {
            using var stdin = input();
            var bytes = new byte[GateImages.MostInput + 1];
            var read = stdin.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            if (read == bytes.Length)
            {
                return (null, "the pictures together are too large");
            }

            var sent = JsonSerializer.Deserialize(bytes.AsSpan(0, read), ServerJsonContext.Default.GateNoteWithImages);
            return sent is null ? (null, "the note and its pictures were empty") : (sent, string.Empty);
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return (null, "the note and its pictures could not be read");
        }
    }

    private static int Recorded(
        NamedChoice named, string text, IReadOnlyList<CheckedImage> images, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock,
        Func<Core.Notices.ServerNotice, bool>? notice)
    {
        var settings = PanelSettings.FromEnvironment(Roles.RolesMode.Layered(env));
        var store = new SessionStore(settings.DataDir, settings.Rounds.Catalog);
        var answer = GateChoices.Record(
            settings.DataDir, store, named.File, named.Sha256, named.Choice.Trim().ToLowerInvariant(), text, "person", [], clock, notice, images);
        var code = Said(answer, output, note);
        // After the answer: the choice is recorded and the agent goes on, whatever becomes of its row in the database.
        if (answer.Outcome == ChoiceOutcome.Recorded && GateFiles.FolderOf(settings.DataDir, named.File) is { } folder
            && !new GateProjection(settings.DataDir, Serilog.Core.Logger.None).Write(folder))
        {
            note("The choice is recorded, but it is not in the database yet: the next start of coai-mcp writes it there.");
        }

        return code;
    }

    /// <summary>Prints an answer, and gives its exit code.</summary>
    public static int Said(ChoiceAnswer answer, TextWriter output, Action<string> note)
    {
        output.WriteLine(JsonSerializer.Serialize(new GateChooseAnswer(answer.Outcome.ToString().ToLowerInvariant(), answer.Sentence), ServerJsonContext.Default.GateChooseAnswer));
        note(answer.Sentence);

        return answer.Outcome switch
        {
            ChoiceOutcome.Recorded => Done,
            ChoiceOutcome.BadRequest => BadRequest,
            ChoiceOutcome.NotKept => NotRead,
            ChoiceOutcome.NoFile => NoFile,
            _ => Stale,
        };
    }
}
