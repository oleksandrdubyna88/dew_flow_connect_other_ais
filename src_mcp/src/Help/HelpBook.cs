using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoaiMcp.Help;

/// <summary>One English article of the help: its id, the ids that led to it before, its title, the words people search by, and its text.</summary>
internal sealed record HelpArticle(string Id, ImmutableArray<string> OldIds, string Title, string Words, string Text)
{
    internal bool AnswersTo(string id) => Id.Equals(id, StringComparison.OrdinalIgnoreCase) || OldIds.Contains(id, StringComparer.OrdinalIgnoreCase);
}

/// <summary>One thing that goes wrong in coai: a fixed part of the message, what it means, a check that changes nothing, what to do, and when to ask the person.</summary>
internal sealed record HelpError(string Id, string Seen, string Means, string Check, string Do, string AskPersonWhen, string Article);

/// <summary>
/// The help of the extension, embedded: <c>shared/help/&lt;id&gt;/en.md</c> and <c>article.json</c>, and <c>ai-errors/errors.json</c> (issue #1275).
/// An AI that a person asks how coai works reads it here, without the person's editor. Read once; a file that does not parse is a build fault and throws.
/// </summary>
internal sealed partial class HelpBook
{
    private const string Prefix = "CoaiMcp.help/";

    private static readonly Lazy<HelpBook> Shipped = new(() => From(Embedded()));

    private HelpBook(ImmutableArray<HelpArticle> articles, ImmutableArray<HelpError> errors) => (Articles, Errors) = (articles, errors);

    internal static HelpBook Current => Shipped.Value;

    internal ImmutableArray<HelpArticle> Articles { get; }

    internal ImmutableArray<HelpError> Errors { get; }

    /// <summary>The book made of files by their path under <c>shared/help</c>, such as <c>phrases/en.md</c>.</summary>
    internal static HelpBook From(IReadOnlyDictionary<string, string> files) => new(
        [.. files.Where(file => file.Key.EndsWith("/en.md", StringComparison.Ordinal)).Select(file => Article(file.Key[..^"/en.md".Length], file.Value, files)).OrderBy(article => article.Id, StringComparer.Ordinal)],
        files.TryGetValue("ai-errors/errors.json", out var errors) ? ErrorsOf(errors) : []);

    private static HelpArticle Article(string id, string text, IReadOnlyDictionary<string, string> files)
    {
        var parts = Head().Match(text.ReplaceLineEndings("\n"));
        if (!parts.Success)
        {
            throw new InvalidOperationException($"shared/help/{id}/en.md does not begin with its notes and a title line");
        }

        return new HelpArticle(id, OldIdsOf(files[$"{id}/article.json"]), parts.Groups["title"].Value.Trim(), parts.Groups["words"].Value, Readable(parts.Groups["rest"].Value));
    }

    /// <summary>The text as an AI reads it: a picture stays as its caption.</summary>
    private static string Readable(string text) => Picture().Replace(text, "(picture) $1").Trim();

    private static ImmutableArray<string> OldIdsOf(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.TryGetProperty("oldIds", out var ids) ? [.. ids.EnumerateArray().Select(id => id.GetString() ?? string.Empty)] : [];
    }

    private static ImmutableArray<HelpError> ErrorsOf(string json)
    {
        using var document = JsonDocument.Parse(json);

        return [.. document.RootElement.GetProperty("entries").EnumerateArray().Select(entry => new HelpError(
            Said(entry, "id"), Said(entry, "seen"), Said(entry, "means"), Said(entry, "check"), Said(entry, "do"), Said(entry, "askPersonWhen"), Said(entry, "article")))];
    }

    private static string Said(JsonElement entry, string name) =>
        entry.GetProperty(name).GetString() ?? throw new InvalidOperationException($"shared/help/ai-errors/errors.json: an entry without {name}");

    private static Dictionary<string, string> Embedded()
    {
        var assembly = typeof(HelpBook).Assembly;

        return assembly.GetManifestResourceNames().Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)).ToDictionary(name => name[Prefix.Length..].Replace('\\', '/'), name =>
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);

            return reader.ReadToEnd();
        }, StringComparer.Ordinal);
    }

    [GeneratedRegex(@"\A(?:<!-- words: (?<words>.*?) -->\n)?# (?<title>.+)\n(?<rest>[\s\S]*)\z")]
    private static partial Regex Head();

    [GeneratedRegex(@"^!\[[a-z0-9-]+\] (.*)$", RegexOptions.Multiline)]
    private static partial Regex Picture();
}
