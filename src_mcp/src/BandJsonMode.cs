using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp --band-json</c> — what the Claude mod's band shows, as ONE JSON object on stdout:
/// <c>{"phrases":[],"consultations":[...],"failures":[...]}</c>, read from the local data folder, then exit 0
/// (v2 E3.S4; <c>v2/architecture/extension.md</c> §6 and §10 row 5). The mod runs it on a 5 s timer.
/// </summary>
/// <remarks>
/// <para><b>A reader, and it never makes the data directory.</b> It opens no home, no lock, no network and no database; it lists the
/// consultation and question files and reads the tail of the notices file. A folder that is not there answers three empty lists.
/// <c>Program.WriterModes</c> does not hold it, and <c>AReaderModeNeverMakesTheDataDirectoryTests</c> runs it against a missing named root.</para>
/// <para><b>Phrases</b> are the person's own text. They live in VS Code's user settings (<c>coai.phrases</c>); the extension keeps a copy
/// in <c>&lt;data dir&gt;/phrases.json</c> (<c>phrasesFile.ts</c>) and this mode reads it: at most <see cref="MostPhrases"/> phrases, each
/// text at most <see cref="LongestPhraseCharacters"/> characters. The shape and the limits are in <c>shared/band-phrases-vectors.json</c>,
/// which both sides read in their tests. A file that is missing, empty, oversized or broken is an empty list, and the mode never makes the folder.</para>
/// <para><b>Consultations</b> are the ones in flight: a <c>cons</c> record <c>asking</c> or <c>open</c>, a <c>consask</c> record
/// <c>consulting</c>, most recently touched first. A record the sweep has not yet closed is shown as the disk has it — a reader does
/// not sweep.</para>
/// <para><b>Failures</b> are the server's own notices of class <c>failure</c> written in the last <see cref="FailureWindow"/>, newest first,
/// read from the last <see cref="TailBytes"/> of <c>server-notices.jsonl</c>. The notices file has no "acknowledged" state, so "open"
/// is "recent": a failure leaves the band a day after it was written. A torn line is skipped.</para>
/// <para><b>Exit codes.</b> 0 with the object; <b>65</b> for any argument after the mode (the sentence on stderr); <b>74</b> for a file
/// the disk will not read. Never 64 — that is "never heard of this mode", how the mod takes an older binary.</para>
/// </remarks>
internal static class BandJsonMode
{
    internal const string Usage = "--band-json takes no other argument";

    /// <summary>How long a failure stays in the band.</summary>
    internal static readonly TimeSpan FailureWindow = TimeSpan.FromHours(24);

    /// <summary>How much of the end of the notices file is read — about 2,500 notices at the typical 400 B.</summary>
    internal const int TailBytes = 1024 * 1024;

    /// <summary>The most rows each list carries; a band is a strip, not a log.</summary>
    internal const int MostRows = 20;

    /// <summary>The phrase file the extension writes inside the data directory (<c>phrasesFile.ts</c>; <c>shared/band-phrases-vectors.json</c> holds the name).</summary>
    internal const string PhrasesFileName = "phrases.json";

    /// <summary>The most phrases the band gets, and the longest one in characters (code points). The extension writes the same numbers.</summary>
    internal const int MostPhrases = 30;

    internal const int LongestPhraseCharacters = 2000;

    /// <summary>A phrase file over this many bytes is broken, not big: 30 phrases of 2000 characters are at most about 360 KB with every character escaped.</summary>
    internal const long PhrasesFileBytes = 1024 * 1024;

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static int Run(string[] args, Func<string, string?> env, TextWriter output, Action<string> note, TimeProvider clock)
    {
        if (args.Length != 1)
        {
            note(Usage);

            // 65, NOT 64: this binary HAS the mode and is refusing the request.
            return 65; // EX_DATAERR
        }

        try
        {
            output.WriteLine(Answer(PanelSettings.FromEnvironment(env).DataDir, clock.GetUtcNow()));

            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"--band-json could not read the data directory: {e.Message}");

            return 74; // EX_IOERR
        }
    }

    /// <summary>The object, on one line.</summary>
    internal static string Answer(string dataDir, DateTimeOffset now)
    {
        var phrases = Phrases(dataDir);
        var consultations = Consultations(dataDir);
        var failures = Failures(dataDir, now);

        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteStartArray("phrases");
            foreach (var phrase in phrases)
            {
                json.WriteStartObject();
                json.WriteString("id", phrase.Id);
                json.WriteString("text", phrase.Text);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("consultations");
            foreach (var one in consultations)
            {
                one.WriteTo(json);
            }

            json.WriteEndArray();
            json.WriteStartArray("failures");
            foreach (var one in failures)
            {
                one.WriteTo(json);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>One phrase of the band: its id and the exact text the person wrote.</summary>
    internal sealed record Phrase(string Id, string Text);

    /// <summary>
    /// The phrases the extension keeps in <c>&lt;data dir&gt;/phrases.json</c> (<c>{"phrases":[{"id","text"}]}</c>): the first
    /// <see cref="MostPhrases"/> rows that are a phrase, in file order. A missing, empty, oversized or broken file is an empty list; a row
    /// that is not a phrase (not an object, no text, a blank text, a text over <see cref="LongestPhraseCharacters"/> characters or one
    /// that is not valid text) is left out and never cut — the text is what the person wrote, byte for byte. A row without an id, or with an id
    /// that is not valid text, is <c>phrase-&lt;its place in the file&gt;</c>.
    /// </summary>
    private static List<Phrase> Phrases(string dataDir)
    {
        var path = Path.Combine(dataDir, PhrasesFileName);
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        return stream.Length is 0 or > PhrasesFileBytes ? [] : PhrasesIn(stream);
    }

    private static List<Phrase> PhrasesIn(Stream stream)
    {
        try
        {
            using var document = JsonDocument.Parse(stream);

            return HasPhraseList(document.RootElement, out var rows) ? [.. PhrasesOf(rows).Take(MostPhrases)] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool HasPhraseList(JsonElement root, out JsonElement rows)
    {
        rows = default;

        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("phrases", out rows) && rows.ValueKind == JsonValueKind.Array;
    }

    private static IEnumerable<Phrase> PhrasesOf(JsonElement rows)
    {
        var place = 0;
        foreach (var row in rows.EnumerateArray())
        {
            place++;
            var body = PhraseTextOf(row);
            if (body.Length > 0)
            {
                yield return new Phrase(Text(row, "id") is { Length: > 0 } id ? id : $"phrase-{place}", body);
            }
        }
    }

    /// <summary>The text of a row when it is a phrase; empty when the row is not one.</summary>
    private static string PhraseTextOf(JsonElement row) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String ? PhraseText(text) : string.Empty;

    /// <summary>The text when it is a phrase: not blank, valid, at most <see cref="LongestPhraseCharacters"/> characters (code points), and no unsafe character. Empty otherwise.</summary>
    private static string PhraseText(JsonElement element)
    {
        var body = Decoded(element);

        return IsShortValidText(body) && !string.IsNullOrWhiteSpace(body) && !HasUnsafeCharacter(body) ? body : string.Empty;
    }

    /// <summary>Whether the text is valid UTF-16 (no lone surrogate) of at most <see cref="LongestPhraseCharacters"/> characters (code points).</summary>
    private static bool IsShortValidText(string body)
    {
        var characters = 0;
        var rest = body.AsSpan();
        while (!rest.IsEmpty)
        {
            if (++characters > LongestPhraseCharacters || Rune.DecodeFromUtf16(rest, out _, out var used) != System.Buffers.OperationStatus.Done)
            {
                return false;
            }

            rest = rest[used..];
        }

        return true;
    }

    /// <summary>
    /// A JSON string as text, or empty when it is not valid text: an escape of a lone surrogate (<c>"\ud800"</c>) parses as JSON, but <see cref="JsonElement.GetString"/> throws on it. Every string
    /// this mode reads from a file goes through here, so one such value costs its field, never the whole answer.
    /// </summary>
    private static string Decoded(JsonElement element)
    {
        try
        {
            return element.GetString() ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty; // a lone surrogate in an escape: no valid text to hand to the writer
        }
    }

    /// <summary>
    /// Whether the text holds a character that must never reach a prompt box (E3S-9): a control character other than a tab, a line feed and a carriage return that is followed by a line feed (so ESC, NUL, a lone CR, DEL and the C1
    /// controls), a bidirectional control (the marks, embeddings, overrides and isolates), or an invisible character (U+200B to U+200F, U+2060 to U+2064, U+FEFF and the Unicode tag characters U+E0000 to U+E007F). The mod applies the same rule again when it reads this answer.
    /// </summary>
    internal static bool HasUnsafeCharacter(string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            if (IsControlAt(text, at) || IsBidi(text[at]) || IsInvisibleAt(text, at))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A C0 or C1 control, but not a tab, a line feed, or a carriage return that is part of CRLF.</summary>
    private static bool IsControlAt(string text, int at) =>
        text[at] is >= '\u007f' and <= '\u009f' || (text[at] < ' ' && !IsAllowedControlAt(text, at));

    private static bool IsAllowedControlAt(string text, int at) =>
        text[at] is '\t' or '\n' || (text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n');

    private static bool IsBidi(char c) => c is '\u061c' or '\u200e' or '\u200f' or (>= '\u202a' and <= '\u202e') or (>= '\u2066' and <= '\u2069');

    private static bool IsInvisibleAt(string text, int at) =>
        text[at] is (>= '\u200b' and <= '\u200f') or (>= '\u2060' and <= '\u2064') or '\ufeff' || IsTagCharacter(text, at);

    /// <summary>A Unicode tag character U+E0000 to U+E007F is the surrogate pair U+DB40 and U+DC00 to U+DC7F; the first half of the pair is where it is seen.</summary>
    private static bool IsTagCharacter(string text, int at) =>
        text[at] == '\udb40' && at + 1 < text.Length && text[at + 1] >= '\udc00' && text[at + 1] <= '\udc7f';

    private static List<JsonElement> Consultations(string dataDir)
    {
        var consults = new ConsultationStore(dataDir).All()
            .Where(record => record.Status is ConsultationStatuses.Asking or ConsultationStatuses.Open)
            .Select(record => (Touched: Touched(record.UpdatedUtc, record.StartedUtc), Row: Row(
                record.Id, "cons", record.Status, record.RepoPath, record.Branch, record.Vendor, record.Model, record.StartedUtc, record.UpdatedUtc)));
        var questions = new QuestionConsultStore(dataDir).All()
            .Where(record => record.Status == QuestionConsultStatuses.Consulting)
            .Select(record => (Touched: Touched(record.UpdatedUtc, record.StartedUtc), Row: Row(
                record.Id, "consask", record.Status, record.RepoPath, record.Branch, string.Empty, string.Empty, record.StartedUtc, record.UpdatedUtc)));

        return [.. consults.Concat(questions).OrderByDescending(one => one.Touched).Take(MostRows).Select(one => one.Row)];
    }

    private static DateTimeOffset Touched(string updated, string started) =>
        Instant(updated) ?? Instant(started) ?? DateTimeOffset.MinValue;

    private static JsonElement Row(string id, string kind, string status, string repo, string branch, string vendor, string model, string started, string updated)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("id", id);
            json.WriteString("kind", kind);
            json.WriteString("status", status);
            json.WriteString("repo", repo);
            json.WriteString("branch", branch);
            if (vendor.Length > 0)
            {
                json.WriteString("vendor", vendor);
            }

            if (model.Length > 0)
            {
                json.WriteString("model", model);
            }

            json.WriteString("startedUtc", started);
            json.WriteString("updatedUtc", updated);
            json.WriteEndObject();
        }

        return JsonDocument.Parse(buffer.ToArray()).RootElement.Clone();
    }

    private static List<JsonElement> Failures(string dataDir, DateTimeOffset now)
    {
        var since = now - FailureWindow;
        var found = new List<(DateTimeOffset At, JsonElement Row)>();
        foreach (var line in TailLines(Path.Combine(dataDir, ServerNotices.Name)))
        {
            if (FailureOf(line, since) is { } failure)
            {
                found.Add(failure);
            }
        }

        return [.. found.OrderByDescending(one => one.At).Take(MostRows).Select(one => one.Row)];
    }

    /// <summary>The line's failure, or nothing: a torn line, another class, an older instant.</summary>
    private static (DateTimeOffset At, JsonElement Row)? FailureOf(string line, DateTimeOffset since)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || Text(root, "class") != "failure"
                || Instant(Text(root, "utc")) is not { } at
                || at < since)
            {
                return null;
            }

            using var buffer = new MemoryStream();
            using (var json = new Utf8JsonWriter(buffer, WriterOptions))
            {
                json.WriteStartObject();
                foreach (var field in new[] { "utc", "code", "source", "subject", "title", "detail", "cure", "repo" })
                {
                    if (Text(root, field) is { Length: > 0 } value)
                    {
                        json.WriteString(field, value);
                    }
                }

                json.WriteEndObject();
            }

            return (at, JsonDocument.Parse(buffer.ToArray()).RootElement.Clone());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>A string field as text; empty when it is absent, not a string, or not valid text (<see cref="Decoded"/>).</summary>
    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? Decoded(value) : string.Empty;

    private static DateTimeOffset? Instant(string text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at) ? at : null;

    /// <summary>
    /// The whole lines in the last <see cref="TailBytes"/> of the file — none for a file that is not there. The file is opened
    /// for sharing, because the server appends to it while this reads; a first line cut by the window is dropped.
    /// </summary>
    private static IEnumerable<string> TailLines(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var from = Math.Max(0, stream.Length - TailBytes);
        stream.Seek(from, SeekOrigin.Begin);
        var bytes = new byte[stream.Length - from];
        var read = 0;
        while (read < bytes.Length)
        {
            var got = stream.Read(bytes, read, bytes.Length - read);
            if (got == 0)
            {
                break;
            }

            read += got;
        }

        var lines = Encoding.UTF8.GetString(bytes, 0, read).Split('\n');

        return from > 0 ? lines.Skip(1).ToList() : lines.ToList();
    }
}
