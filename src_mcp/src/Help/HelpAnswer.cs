using System.Collections.Immutable;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CoaiMcp.Help;

/// <summary>
/// What the tool <c>help</c> answers (issue #1275): the list, one article in parts, or what fits a question or a message. No answer is over <see cref="MostBytes"/>,
/// and an answer that is a part says which one and how to ask for the next.
/// </summary>
internal static class HelpAnswer
{
    internal const int MostBytes = 8 * 1024;

    /// <summary>What a part of an article may take as JSON; the rest of <see cref="MostBytes"/> is for the fields around it.</summary>
    private const int MostText = 7 * 1024;

    private const int MostMatches = 3;
    private const int MostExcerpt = 400;

    private static readonly JsonWriterOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static string Json(HelpBook book, string? query, string? id, int? part) =>
        string.IsNullOrWhiteSpace(id)
            ? string.IsNullOrWhiteSpace(query) ? List(book, "Every article and error entry of coai's help. Ask for one by its `id`, or put the message or the question in `query`.") : Matches(book, query.Trim())
            : One(book, id.Trim(), part ?? 1);

    private static string One(HelpBook book, string id, int part) =>
        book.Articles.FirstOrDefault(article => article.AnswersTo(id)) is { } found ? Part(found, part)
        : book.Errors.FirstOrDefault(error => error.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) is { } error ? Written(json => Entry(json, "error", error))
        : List(book, "There is no article or entry with this id. These are all there are.");

    private static string Part(HelpArticle article, int asked)
    {
        var parts = PartsOf(article.Text);
        var part = Math.Clamp(asked, 1, parts.Length);

        return Written(json =>
        {
            json.WriteString("id", article.Id);
            json.WriteString("title", article.Title);
            json.WriteString("part", $"{part} of {parts.Length}");
            if (part < parts.Length)
            {
                json.WriteString("next", $"help(id: \"{article.Id}\", part: {part + 1})");
            }

            json.WriteString("text", parts[part - 1]);
        });
    }

    /// <summary>The text in parts, each within <see cref="MostText"/> as JSON; a part ends with a paragraph; a paragraph longer than a part is cut, see <see cref="Fitting"/>.</summary>
    internal static ImmutableArray<string> PartsOf(string text)
    {
        var parts = ImmutableArray.CreateBuilder<string>();
        var current = new StringBuilder();
        var taken = 0;
        foreach (var paragraph in text.Split("\n\n").SelectMany(Fitting))
        {
            var size = Size(paragraph) + 4;
            if (taken > 0 && taken + size > MostText)
            {
                parts.Add(current.ToString());
                current.Clear();
                taken = 0;
            }

            current.Append(taken == 0 ? string.Empty : "\n\n").Append(paragraph);
            taken += size;
        }

        parts.Add(current.ToString());

        return parts.ToImmutable();
    }

    /// <summary>A paragraph too long for one part, in pieces that end at a line or a sentence where there is one, and otherwise wherever the piece is full.</summary>
    private static IEnumerable<string> Fitting(string paragraph)
    {
        while (Size(paragraph) + 4 > MostText)
        {
            var most = Fits(paragraph);
            var at = paragraph.LastIndexOfAny(['\n', '.'], most - 1);
            var cut = at <= 0 ? most : at + 1;

            yield return paragraph[..cut];
            paragraph = paragraph[cut..].TrimStart();
        }

        yield return paragraph;
    }

    /// <summary>How many characters from its beginning surely fit, whatever they take as JSON; never half of a pair.</summary>
    private static int Fits(string text)
    {
        var most = Math.Min(text.Length, MostText / 4);
        while (Size(text[..most]) + 4 > MostText)
        {
            most /= 2;
        }

        return char.IsHighSurrogate(text[most - 1]) ? most - 1 : most;
    }

    private static int Size(string text) => JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping).EncodedUtf8Bytes.Length;

    private static string Matches(HelpBook book, string query)
    {
        var error = HelpSearch.BestError(book, query);
        var articles = HelpSearch.Articles(book, query).Take(MostMatches).ToImmutableArray();
        if (error is null && articles.IsEmpty)
        {
            return List(book, "Nothing in the help fits these words. These are all the articles and entries there are.");
        }

        return Written(json =>
        {
            if (error is not null)
            {
                json.WritePropertyName("error");
                json.WriteStartObject();
                Fields(json, error);
                json.WriteEndObject();
            }

            json.WriteStartArray("articles");
            foreach (var article in articles)
            {
                json.WriteStartObject();
                json.WriteString("id", article.Id);
                json.WriteString("title", article.Title);
                json.WriteString("excerpt", HelpSearch.Excerpt(article, query, MostExcerpt));
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteString("next", "Call help with the id of the article that fits to read all of it before you answer the person.");
        });
    }

    private static string List(HelpBook book, string said) => Written(json =>
    {
        json.WriteString("said", said);
        json.WriteStartObject("articles");
        foreach (var article in book.Articles)
        {
            json.WriteString(article.Id, article.Title);
        }

        json.WriteEndObject();
        json.WriteStartArray("errors");
        foreach (var error in book.Errors)
        {
            json.WriteStringValue(error.Id);
        }

        json.WriteEndArray();
    });

    private static void Entry(Utf8JsonWriter json, string name, HelpError error)
    {
        json.WriteStartObject(name);
        Fields(json, error);
        json.WriteEndObject();
    }

    private static void Fields(Utf8JsonWriter json, HelpError error)
    {
        json.WriteString("id", error.Id);
        json.WriteString("seen", error.Seen);
        json.WriteString("means", error.Means);
        json.WriteString("check", error.Check);
        json.WriteString("do", error.Do);
        json.WriteString("askPersonWhen", error.AskPersonWhen);
        json.WriteString("article", error.Article);
    }

    private static string Written(Action<Utf8JsonWriter> fields)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, Plain))
        {
            json.WriteStartObject();
            fields(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
