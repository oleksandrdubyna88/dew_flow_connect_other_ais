using System.Text;
using System.Text.Json;

namespace CoaiMcp.Conventions;

/// <summary>
/// The side file of a copy, <c>state.json</c>: what the bundle is from and when it was last looked at — the facts that
/// are deliberately NOT in the bundle, so the bundle changes only when the rules do.
/// </summary>
/// <param name="FirstCommit">The commit that first produced this revision ("local folder" for a folder source).</param>
/// <param name="LatestCommit">The latest commit a refresh saw.</param>
/// <param name="LastError">Why the last attempt failed, or empty.</param>
internal sealed record ConventionsState(
    string Source,
    string Revision,
    string FirstCommit,
    string LatestCommit,
    DateTime? FetchedUtc,
    DateTime? LastAttemptUtc,
    string LastError)
{
    public const string FileName = "state.json";

    public static readonly ConventionsState Empty = new(string.Empty, string.Empty, string.Empty, string.Empty, null, null, string.Empty);

    /// <summary>Written by hand rather than by a serializer: the server is Native AOT, and five strings need no context.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("source", Source);
            json.WriteString("revision", Revision);
            json.WriteString("firstCommit", FirstCommit);
            json.WriteString("latestCommit", LatestCommit);
            WriteTime(json, "fetchedUtc", FetchedUtc);
            WriteTime(json, "lastAttemptUtc", LastAttemptUtc);
            json.WriteString("lastError", LastError);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>A state file's text; anything unreadable is <see cref="Empty"/> — a copy without a state is not served.</summary>
    public static ConventionsState Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Empty;
            }

            return new ConventionsState(
                Text(root, "source"), Text(root, "revision"), Text(root, "firstCommit"), Text(root, "latestCommit"),
                Time(root, "fetchedUtc"), Time(root, "lastAttemptUtc"), Text(root, "lastError"));
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    private static void WriteTime(Utf8JsonWriter json, string name, DateTime? value)
    {
        if (value is { } time)
        {
            json.WriteString(name, time.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static DateTime? Time(JsonElement root, string name) =>
        DateTime.TryParse(Text(root, name), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var time)
            ? time
            : null;
}
