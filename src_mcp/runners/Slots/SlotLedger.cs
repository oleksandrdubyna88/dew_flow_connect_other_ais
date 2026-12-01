using System.Globalization;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Runners.Slots;

/// <summary>The ledger as read: the book, or the refusal that names the file and the field. A closed union.</summary>
public abstract record LedgerRead
{
    private LedgerRead()
    {
    }

    public sealed record Book(SlotBook Value) : LedgerRead;

    public sealed record Refused(string Sentence) : LedgerRead;
}

/// <summary>
/// <c>reservations.json</c> of the slot folder (epoch 3 E5 section C): the capacity and one entry for each live reservation — the slot name, the MiB, the holder (a job id of the strict shape) and the time. It is a file ANOTHER USER may have written, so it is read
/// with a limit of 64 KiB by a strict reader: an unknown key, a duplicate key, a slot name outside <c>heavy-0</c> to <c>heavy-2</c>, a value out of its range, a holder that is not a job id, a time that is not in the one format and a file that does not parse are each refused BY NAME, and
/// nothing is repaired by a guess. No value read here is used as a path, a program or an argument: the slot name is checked against the three names and the holder only ever travels as text.
/// </summary>
public sealed class SlotLedger(SlotDirectory directory)
{
    /// <summary>The most bytes the reader takes; one more is a refusal and nothing is parsed.</summary>
    public const int MaxBytes = 64 * 1024;

    /// <summary>The largest reservation a row may hold, in MiB (1 TiB).</summary>
    public const long MostEntryMb = 1_048_576;

    /// <summary>The largest capacity the ledger may keep, in MiB (16 TiB).</summary>
    public const long MostCapacityMb = 16_777_216;

    /// <summary>The one format of a time: UTC, to the millisecond.</summary>
    public const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    private static readonly string[] RootKeys = ["capacityMb", "entries"];
    private static readonly string[] EntryKeys = ["slot", "mb", "holder", "at"];

    /// <summary>The ledger. A file that is not there is the empty ledger; one that is there and may not be trusted is a refusal.</summary>
    public LedgerRead Read()
    {
        var path = System.IO.Path.Combine(directory.Path, SlotDirectory.LedgerName);
        switch (directory.OpenFile(SlotDirectory.LedgerName, create: false))
        {
            case SlotFile.Missing:
                return new LedgerRead.Book(SlotBook.Empty);
            case SlotFile.Opened opened:
                using (opened.Stream)
                {
                    return ReadFrom(path, opened.Stream);
                }

            case SlotFile.Refused refused:
                return new LedgerRead.Refused(refused.Sentence);
            default:
                return new LedgerRead.Refused($"{path} could not be opened");
        }
    }

    /// <summary>The ledger in an open stream: the capped read, then the strict reader. A seam, so a test can give a stream that fails.</summary>
    internal static LedgerRead ReadFrom(string path, Stream stream)
    {
        FileReadResult read;
        try
        {
            read = RegularFiles.Capped(stream, MaxBytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A disk that answers an error is a refusal like any other: the callers of the broker (a running job's round of checks, a release) never meet a throw from a file somebody else may have damaged (verify E5-M1).
            return new LedgerRead.Refused($"{path} could not be read ({e.GetType().Name}); check the disk and who may use {System.IO.Path.GetDirectoryName(path)}");
        }

        return read switch
        {
            FileReadResult.Content content => Parse(path, content.Bytes),
            FileReadResult.Unreadable unreadable => new LedgerRead.Refused($"{path} is {unreadable.Reason}; it is never read past {MaxBytes} bytes. Remove it, or fix it by hand: coai does not repair a ledger by a guess"),
            _ => new LedgerRead.Refused($"{path} could not be read"),
        };
    }

    /// <summary>
    /// Writes the ledger: a temporary file in the same folder, then a rename over <c>reservations.json</c> — a reader sees the old file or the new one, never half. The caller holds <c>slots.lock</c>. Empty is the answer when it was written, else the refusal. A ledger name that is
    /// a link or not a regular file is refused (never replaced, never repaired); a book that the reader would refuse is never written.
    /// </summary>
    public string Write(SlotBook book)
    {
        var path = System.IO.Path.Combine(directory.Path, SlotDirectory.LedgerName);
        if (Problem(book) is { Length: > 0 } unreadable)
        {
            return $"the ledger would not read back ({unreadable}); nothing was written";
        }

        switch (directory.OpenFile(SlotDirectory.LedgerName, create: false))
        {
            case SlotFile.Refused refused:
                return refused.Sentence;
            case SlotFile.Opened opened:
                opened.Stream.Dispose();
                break;
        }

        return Renamed(path, Encoding.UTF8.GetBytes(Text(book)));
    }

    private string Renamed(string path, byte[] bytes)
    {
        if (!OperatingSystem.IsLinux())
        {
            return "the host-level slots need Linux";
        }

        var opened = directory.OpenNamed(SlotDirectory.LedgerTempName, SlotDirectory.FileOpen.Fresh);
        if (opened is not SlotFile.Opened temp)
        {
            // The refusal's own sentence is passed on: it names the cause (a folder at the name, another owner, the slot folder gone), which the person needs to cure it (verify E5-S7).
            var cause = opened is SlotFile.Refused refused ? refused.Sentence : "it was not there to open";

            return $"the temporary file {SlotDirectory.LedgerTempName} of the ledger could not be made in {directory.Path}: {cause}";
        }

        if (!temp.Created)
        {
            // Never write into a file this call did not make: the open of a fresh file refuses before it gets here, and this is the second line (verify E5-M2).
            temp.Stream.Dispose();

            return $"the temporary file {SlotDirectory.LedgerTempName} in {directory.Path} was not made by this write, so nothing was written; remove it and try again";
        }

        var written = Written(temp.Stream, bytes);
        var tempPath = System.IO.Path.Combine(directory.Path, SlotDirectory.LedgerTempName);
        if (written.Length > 0)
        {
            Discard(tempPath);

            return written;
        }

        try
        {
            File.Move(tempPath, path, overwrite: true);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Discard(tempPath);

            return $"{path} could not be replaced ({e.GetType().Name}); check who may write {directory.Path}";
        }
    }

    private static string Written(FileStream stream, byte[] bytes)
    {
        try
        {
            using (stream)
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the ledger could not be written ({e.GetType().Name}); check the disk space of the slot folder";
        }
    }

    private static void Discard(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary file is replaced by the next write (it is made fresh), and the write has already said what failed.
        }
    }

    /// <summary>The text of a book, in the shape the strict reader accepts.</summary>
    internal static string Text(SlotBook book) =>
        JsonSerializer.Serialize(
            new SlotLedgerFile(book.CapacityMb, [.. book.Entries.Select(entry => new SlotLedgerRow(entry.Slot, entry.Mb, entry.Holder, entry.At.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)))]),
            SlotJsonContext.Default.SlotLedgerFile);

    /// <summary>Why a book could not be read back, or empty: the writer and the reader hold ONE rule.</summary>
    private static string Problem(SlotBook book) =>
        Parse("the book", Encoding.UTF8.GetBytes(Text(book))) is LedgerRead.Refused refused ? refused.Sentence : string.Empty;

    // ---------- the strict reader ----------

    /// <summary>The ledger in <paramref name="bytes"/>, or the refusal naming <paramref name="where"/> and what is wrong. Nothing is guessed, defaulted or trimmed.</summary>
    internal static LedgerRead Parse(string where, byte[] bytes)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(bytes, new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 4 });
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            return Refuse(where, "it is not JSON this reader accepts (no comments, no trailing comma, one value)");
        }

        // The WHOLE walk is inside the try. JsonDocument.Parse does not decode the texts: a key or a value is decoded when it is read (Name, GetString), and a lone surrogate escape or bytes that are not UTF-8 throw there (verify E5-M1). Any such throw is a refusal by name, never an exception
        // into the round of checks of a running job.
        try
        {
            using (document)
            {
                return document.RootElement.ValueKind == JsonValueKind.Object ? Root(where, document.RootElement) : Refuse(where, "it is not a JSON object");
            }
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or JsonException or DecoderFallbackException)
        {
            return Refuse(where, "it has a text that is not valid UTF-8 or UTF-16 (a lone surrogate escape, or bytes that are not UTF-8)");
        }
    }

    private static LedgerRead Root(string where, JsonElement root)
    {
        if (Keys("the ledger", root, RootKeys) is { Length: > 0 } keys)
        {
            return Refuse(where, keys);
        }

        if (!Whole(root.GetProperty("capacityMb"), 0, MostCapacityMb, out var capacity))
        {
            return Refuse(where, $"capacityMb is not a whole number from 0 to {MostCapacityMb}");
        }

        var rows = root.GetProperty("entries");
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > SlotDirectory.SlotNames.Count)
        {
            return Refuse(where, $"entries is not a list of at most {SlotDirectory.SlotNames.Count} entries");
        }

        var entries = new List<SlotEntry>();
        foreach (var row in rows.EnumerateArray())
        {
            var (entry, why) = Entry(row);
            if (entry is null)
            {
                return Refuse(where, why);
            }

            entries.Add(entry);
        }

        return Whole(where, capacity, entries);
    }

    private static LedgerRead Whole(string where, long capacity, List<SlotEntry> entries)
    {
        if (entries.Select(entry => entry.Slot).Distinct(StringComparer.Ordinal).Count() != entries.Count)
        {
            return Refuse(where, "two entries hold one slot");
        }

        return entries.Count == 0 != (capacity == 0)
            ? Refuse(where, entries.Count == 0 ? "it has no entry but keeps a capacity (an empty ledger keeps none)" : "it has entries but no capacity (a ledger with an entry keeps the capacity of its first reading)")
            : new LedgerRead.Book(new SlotBook(capacity, entries));
    }

    private static (SlotEntry? Entry, string Why) Entry(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object)
        {
            return (null, "an entry is not an object");
        }

        if (Keys("an entry", row, EntryKeys) is { Length: > 0 } keys)
        {
            return (null, keys);
        }

        if (row.GetProperty("slot") is not { ValueKind: JsonValueKind.String } slot || !SlotDirectory.IsSlotName(slot.GetString()))
        {
            return (null, $"an entry's slot is not one of {string.Join(", ", SlotDirectory.SlotNames)}");
        }

        if (!Whole(row.GetProperty("mb"), 1, MostEntryMb, out var mb))
        {
            return (null, $"an entry's mb is not a whole number from 1 to {MostEntryMb}");
        }

        return Holder(row.GetProperty("holder")) is not { } holder ? (null, "an entry's holder is not a job id (r, 14 digits, a dash and 8 lower-case hex digits)")
            : At(row.GetProperty("at")) is not { } at ? (null, $"an entry's at is not a UTC time of the form {TimeFormat}")
            : (new SlotEntry(slot.GetString()!, mb, holder, at), string.Empty);
    }

    /// <summary>The holder text when it is a job id of the strict shape <c>r&lt;14 digits&gt;-&lt;8 lower-case hex&gt;</c> — the shape of <c>RoleJobIds</c>, written once more here because this project cannot see that one (a test holds the two together). Null otherwise.</summary>
    internal static string? Holder(JsonElement value) => value.ValueKind == JsonValueKind.String && IsJobId(value.GetString()) ? value.GetString() : null;

    /// <summary>True only for the exact shape: 24 characters, nothing trimmed, nothing folded, no separator that could name a path.</summary>
    internal static bool IsJobId(string? text) =>
        text is { Length: 24 } && text[0] == 'r' && text[15] == '-'
        && text[1..15].All(char.IsAsciiDigit) && text[16..].All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');

    /// <summary>A JSON number that is a whole number from <paramref name="least"/> to <paramref name="most"/>: not a string, not a fraction, not an exponent.</summary>
    private static bool Whole(JsonElement value, long least, long most, out long number)
    {
        number = 0;

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out number) && number >= least && number <= most;
    }

    private static DateTimeOffset? At(JsonElement value) =>
        value.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParseExact(value.GetString(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
            ? at
            : null;

    /// <summary>The refusal for an object whose keys are not exactly <paramref name="legal"/> (an unknown key, a duplicate key or a missing key), or empty.</summary>
    private static string Keys(string label, JsonElement element, string[] legal)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!legal.Contains(property.Name, StringComparer.Ordinal))
            {
                return $"{label} has an unknown key {Shown(property.Name)} (the keys are {string.Join(", ", legal)})";
            }

            if (!seen.Add(property.Name))
            {
                return $"{label} has the key '{property.Name}' twice";
            }
        }

        return legal.FirstOrDefault(key => !seen.Contains(key)) is { } missing ? $"{label} lacks the key '{missing}'" : string.Empty;
    }

    private static LedgerRead Refuse(string where, string what) =>
        new LedgerRead.Refused($"{where}: {what}; the ledger is never repaired by a guess — remove it, or fix it by hand");

    /// <summary>
    /// The key as the refusal shows it: only a plain name (letters, digits, <c>_</c> and <c>-</c>, at most 40) — the text of an unknown key was written by whoever may write the folder, and the sentence goes to the main AI and to the panel (verify E5-S1). Any other key is
    /// "(not shown)".
    /// </summary>
    private static string Shown(string text) =>
        text.Length is > 0 and <= 40 && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-') ? $"'{text}'" : "(not shown)";
}
