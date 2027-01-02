namespace CoaiMcp.Help;

/// <summary>The plain search of the tool <c>help</c>: words, weighted by where they stand; a message that holds the fixed part of an entry wins over everything.</summary>
internal static class HelpSearch
{
    /// <summary>Words that stand in every question and say nothing about it.</summary>
    private static readonly HashSet<string> Empty = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "are", "can", "coai", "do", "does", "for", "how", "i", "in", "is", "it", "me", "my", "not", "of", "on", "or", "the", "this", "to", "what", "when", "where", "why", "with", "you",
    };

    /// <summary>A pasted log has thousands of words, a question has a few: so many of them choose the article.</summary>
    private const int MostWords = 40;

    /// <summary>"The database is not locked" is no question about a locked one. Only a message told in other words is asked about this; the message itself may hold any word.</summary>
    private static readonly string[] Denials = ["not", "no", "never", "without", "isn't", "doesn't", "don't", "can't", "won't", "wasn't", "didn't"];

    internal static HelpError? BestError(HelpBook book, string query) =>
        book.Errors.Where(error => query.Contains(error.Seen, StringComparison.OrdinalIgnoreCase)).MaxBy(error => error.Seen.Length) ?? Retold(book, query);

    private static HelpError? Retold(HelpBook book, string query)
    {
        var asked = WordsOf(query);
        var denied = IsDenied(query);

        return book.Errors.Where(error => (!denied || IsDenied(error.Seen)) && IsRetold(error, asked)).MaxBy(error => Shared(WordsOf(error.Seen), asked));
    }

    private static bool IsDenied(string text) => text.Split(Between, StringSplitOptions.RemoveEmptyEntries).Any(word => Denials.Contains(word, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// A message told in other words: all its own words are in the question, or half of them and most of the question is about it; and no number differs. Whole words
    /// only: a wrong entry tells an AI to do the wrong thing, and no entry only makes it read an article.
    /// </summary>
    private static bool IsRetold(HelpError error, HashSet<string> asked)
    {
        var seen = WordsOf(error.Seen);
        HashSet<string> all = [.. seen, .. WordsOf(error.Means)];
        var said = Shared(seen, asked);

        return said >= 2 && asked.Where(IsNumber).All(all.Contains) && (said == seen.Count || IsMostlyAbout(seen.Count, said, asked.Count, Shared(all, asked)));
    }

    private static bool IsMostlyAbout(int seen, int said, int asked, int shared) => said * 2 >= seen && shared * 10 >= asked * 6;

    private static int Shared(HashSet<string> one, HashSet<string> other) => one.Count(other.Contains);

    private static bool IsNumber(string word) => word.All(char.IsAsciiDigit);

    /// <summary>The articles that hold at least half of the question's words, and never only one of several: one familiar word, such as "change", does not make an answer.</summary>
    internal static IEnumerable<HelpArticle> Articles(HelpBook book, string query)
    {
        List<string> words = [.. WordsOf(query).Take(MostWords)];

        return book.Articles.Select(article => (Article: article, Scores: words.Select(word => Score(article, word)).Where(score => score > 0).ToList()))
            .Where(one => one.Scores.Count >= Math.Max(words.Count == 1 ? 1 : 2, (words.Count + 1) / 2))
            .OrderByDescending(one => one.Scores.Sum()).ThenBy(one => one.Article.Id, StringComparer.Ordinal).Select(one => one.Article);
    }

    private static int Score(HelpArticle article, string word) =>
        (Has(article.Title, word) ? 8 : 0) + (Has(article.Words, word) ? 6 : 0) + (Has(article.Id, word) ? 4 : 0) + Times(article.Text, word);

    private static bool Has(string text, string word) => Times(text, word, 1) > 0;

    /// <summary>How often a word of the text begins with this one, up to <paramref name="most"/>: "log" is in "logs" and not in "dialog".</summary>
    private static int Times(string text, string word, int most = 3)
    {
        var times = 0;
        for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0 && times < most; at = text.IndexOf(word, at + word.Length, StringComparison.OrdinalIgnoreCase))
        {
            times += at == 0 || !char.IsLetterOrDigit(text[at - 1]) ? 1 : 0;
        }

        return times;
    }

    private static readonly char[] Between = [' ', '\t', '\n', '\r', ',', '.', ':', ';', '?', '!', '"', '(', ')', '`', '*'];

    private static HashSet<string> WordsOf(string query) =>
        [.. query.Split([.. Between, '\''], StringSplitOptions.RemoveEmptyEntries).Select(word => word.ToLowerInvariant()).Where(word => (word.Length > 1 || IsNumber(word)) && !Empty.Contains(word))];

    /// <summary>The paragraph with the most of the query's words, cut to <paramref name="most"/> characters.</summary>
    internal static string Excerpt(HelpArticle article, string query, int most)
    {
        List<string> words = [.. WordsOf(query).Take(MostWords)];
        var best = article.Text.Split("\n\n").Where(paragraph => !paragraph.StartsWith("## ", StringComparison.Ordinal)).MaxBy(paragraph => words.Count(word => Has(paragraph, word))) ?? string.Empty;

        return best.Length <= most ? best : best[..most] + "…";
    }
}
