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
        ?? book.Errors.Select(error => (Error: error, Score: Share(error.Seen + " " + error.Means, query))).Where(one => one.Score >= 0.6).OrderByDescending(one => one.Score).Select(one => one.Error).FirstOrDefault();

    internal static IEnumerable<HelpArticle> Articles(HelpBook book, string query) =>
        book.Articles.Select(article => (Article: article, Score: Score(article, WordsOf(query)))).Where(one => one.Score > 0).OrderByDescending(one => one.Score).ThenBy(one => one.Article.Id, StringComparer.Ordinal).Select(one => one.Article);

    private static int Score(HelpArticle article, IReadOnlyCollection<string> words) =>
        words.Sum(word => (Has(article.Title, word) ? 8 : 0) + (Has(article.Words, word) ? 6 : 0) + (Has(article.Id, word) ? 4 : 0) + Math.Min(3, Times(article.Text, word)));

    private static bool Has(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);

    private static int Times(string text, string word)
    {
        var times = 0;
        for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0 && times < 3; at = text.IndexOf(word, at + word.Length, StringComparison.OrdinalIgnoreCase))
        {
            times++;
        }

        return times;
    }

    /// <summary>The share of the query's words that stand in <paramref name="text"/>.</summary>
    private static double Share(string text, string query)
    {
        var words = WordsOf(query);

        return words.Count < 2 ? 0 : (double)words.Count(word => Has(text, word)) / words.Count;
    }

    private static HashSet<string> WordsOf(string query) =>
        [.. query.Split([' ', '\t', '\n', '\r', ',', '.', ':', ';', '?', '!', '"', '\'', '(', ')', '`', '*'], StringSplitOptions.RemoveEmptyEntries).Select(word => word.ToLowerInvariant()).Where(word => word.Length > 1 && !Empty.Contains(word))];

    /// <summary>The paragraph with the most of the query's words, cut to <paramref name="most"/> characters.</summary>
    internal static string Excerpt(HelpArticle article, string query, int most)
    {
        var words = WordsOf(query);
        var best = article.Text.Split("\n\n").Where(paragraph => !paragraph.StartsWith("## ", StringComparison.Ordinal)).MaxBy(paragraph => words.Count(word => Has(paragraph, word))) ?? string.Empty;

        return best.Length <= most ? best : best[..most] + "…";
    }
}
