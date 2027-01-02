namespace CoaiMcp.Help;

/// <summary>The plain search of the tool <c>help</c>: words, weighted by where they stand; a message that holds the fixed part of an entry wins over everything.</summary>
internal static class HelpSearch
{
    /// <summary>Words that stand in every question and say nothing about it.</summary>
    private static readonly HashSet<string> Empty = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "are", "can", "coai", "do", "does", "for", "how", "i", "in", "is", "it", "me", "my", "not", "of", "on", "or", "the", "this", "to", "what", "when", "where", "why", "with", "you",
    };

    internal static HelpError? BestError(HelpBook book, string query) =>
        book.Errors.Where(error => query.Contains(error.Seen, StringComparison.OrdinalIgnoreCase)).MaxBy(error => error.Seen.Length)
        ?? book.Errors.Where(error => IsRetold(error, WordsOf(query))).MaxBy(error => Shared(WordsOf(error.Seen), WordsOf(query)));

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

    internal static IEnumerable<HelpArticle> Articles(HelpBook book, string query) =>
        book.Articles.Select(article => (Article: article, Score: Score(article, WordsOf(query)))).Where(one => one.Score > 0).OrderByDescending(one => one.Score).ThenBy(one => one.Article.Id, StringComparer.Ordinal).Select(one => one.Article);

    private static int Score(HelpArticle article, IReadOnlyCollection<string> words) =>
        words.Sum(word => (Has(article.Title, word) ? 8 : 0) + (Has(article.Words, word) ? 6 : 0) + (Has(article.Id, word) ? 4 : 0) + Times(article.Text, word));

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

    private static HashSet<string> WordsOf(string query) =>
        [.. query.Split([' ', '\t', '\n', '\r', ',', '.', ':', ';', '?', '!', '"', '\'', '(', ')', '`', '*'], StringSplitOptions.RemoveEmptyEntries).Select(word => word.ToLowerInvariant()).Where(word => (word.Length > 1 || IsNumber(word)) && !Empty.Contains(word))];

    /// <summary>The paragraph with the most of the query's words, cut to <paramref name="most"/> characters.</summary>
    internal static string Excerpt(HelpArticle article, string query, int most)
    {
        var words = WordsOf(query);
        var best = article.Text.Split("\n\n").Where(paragraph => !paragraph.StartsWith("## ", StringComparison.Ordinal)).MaxBy(paragraph => words.Count(word => Has(paragraph, word))) ?? string.Empty;

        return best.Length <= most ? best : best[..most] + "…";
    }
}
