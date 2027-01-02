using System.Text;
using System.Text.Json;
using CoaiMcp.Help;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The tool <c>help</c> (issue #1275), over the help that is inside the binary: what an AI asks when a person asks it how coai works.</summary>
public sealed class TheHelpAnswersAnAiTests
{
    private static readonly HelpBook Book = HelpBook.Current;

    private static JsonElement Ask(string? query = null, string? id = null, int? part = null)
    {
        var answer = HelpAnswer.Json(Book, query, id, part);
        Encoding.UTF8.GetByteCount(answer).Should().BeLessThanOrEqualTo(HelpAnswer.MostBytes, "an answer over the limit is one a client may cut");

        return JsonDocument.Parse(answer).RootElement;
    }

    [Fact]
    public void EveryArticle_IsReadWhole_InPartsWithinTheLimit()
    {
        Book.Articles.Should().NotBeEmpty();
        foreach (var article in Book.Articles)
        {
            var read = new StringBuilder();
            var part = 1;
            for (var more = true; more; part++)
            {
                var answer = Ask(id: article.Id, part: part);
                read.Append(answer.GetProperty("text").GetString());
                more = answer.TryGetProperty("next", out _);
            }

            Bare(read.ToString()).Should().Be(Bare(article.Text), $"the parts of {article.Id} are the article, with nothing left out");
        }
    }

    [Fact]
    public void EveryErrorEntry_IsFoundByItsMessage_AndNamesAnArticleThatExists()
    {
        Book.Errors.Should().NotBeEmpty();
        foreach (var error in Book.Errors)
        {
            var found = Ask(query: $"coai said: {error.Seen} — what do I do?").GetProperty("error");
            found.GetProperty("id").GetString().Should().Be(error.Id);
            found.GetProperty("do").GetString().Should().Be(error.Do);
            Ask(id: error.Id).GetProperty("error").GetRawText().Should().Be(found.GetRawText(), "by its id it is the same entry");
            Book.Articles.Should().Contain(article => article.AnswersTo(error.Article), $"{error.Id} sends the reader there");
        }
    }

    [Theory]
    [InlineData("the database seems to be locked", "database-is-locked")]
    [InlineData("the database is not locked", "")]
    [InlineData("How do I change the text size", "")]
    [InlineData("exit code 1", "")]
    [InlineData("how do I change the folder of the backup", "")]
    public void AMessageInOtherWords_IsFound_AndAQuestionAboutSomethingElseGetsNoEntry(string query, string id) =>
        (Ask(query: query).TryGetProperty("error", out var error) ? error.GetProperty("id").GetString() : string.Empty).Should().Be(id);

    [Fact]
    public void WhatTheHelpDoesNotHave_IsAnsweredWithTheList_NeverWithAGuess()
    {
        foreach (var answer in new[] { Ask(), Ask(id: "no-such-article"), Ask(query: "zzqx vvkp"), Ask(query: "How do I change the orbit of a satellite?"), Ask(query: "How do I change the orbit?"), Ask(query: "How do I do this?") })
        {
            answer.GetProperty("articles").EnumerateObject().Select(one => one.Name).Should().BeEquivalentTo(Book.Articles.Select(article => article.Id));
            answer.GetProperty("errors").GetArrayLength().Should().Be(Book.Errors.Length);
        }
    }

    [Fact]
    public void AnArticleThatMoved_StillAnswersToItsOldId()
    {
        var book = HelpBook.From(new Dictionary<string, string> { ["new-name/en.md"] = "<!-- words: a, b -->\n# Title\n\n## whatItIs\n\nText.\n", ["new-name/article.json"] = """{"oldIds":["old-name"]}""" });

        JsonDocument.Parse(HelpAnswer.Json(book, null, "old-name", null)).RootElement.GetProperty("id").GetString().Should().Be("new-name");
    }

    [Theory]
    [InlineData("How do I make a backup of my data?", "backing-up-your-data")]
    [InlineData("where is the log of the review rounds", "the-rounds-log")]
    [InlineData("how do I resume a session after a restart", "saved-sessions")]
    [InlineData("what are manual tests", "manual-tests")]
    public void AQuestionInPlainWords_FindsItsArticleAmongTheFirstThree(string query, string id) =>
        Ask(query: query).GetProperty("articles").EnumerateArray().Select(one => one.GetProperty("id").GetString()).Should().Contain(id);

    /// <summary>A character that takes six bytes as JSON, without a line or a sentence to cut at.</summary>
    [Fact]
    public void AParagraphThatNothingEnds_IsStillCutWithinTheLimit()
    {
        var text = new string('\u0001', 9000);
        var parts = HelpAnswer.PartsOf(text);

        string.Concat(parts).Should().Be(text);
        parts.Max(part => JsonSerializer.Serialize(part).Length).Should().BeLessThan(HelpAnswer.MostBytes);
    }

    /// <summary>Who adds a tool writes about it, or says in not-covered.json why not; the extension's own test does the same for its commands and settings.</summary>
    [Fact]
    public void EveryTool_IsClaimedByAnArticle_OrLeftOutWithAReason()
    {
        var help = Path.Combine(ProductionSources.RepositoryRoot(), "shared", "help");
        var claimed = Directory.EnumerateFiles(help, "article.json", SearchOption.AllDirectories).SelectMany(file => Tooled(file, "covers"))
            .Concat(Tooled(Path.Combine(help, "not-covered.json"), null)).Distinct();

        claimed.Should().BeEquivalentTo(Tools.All(new RefusingServiceSource("only listed")).Select(tool => tool.ProtocolTool.Name).Where(name => !RenamedTools.Tools.ContainsKey(name)));
    }

    private static IEnumerable<string> Tooled(string file, string? under)
    {
        var root = JsonDocument.Parse(File.ReadAllText(file)).RootElement;
        var covers = under is null ? root : root.TryGetProperty(under, out var found) ? found : default;

        return covers.ValueKind is JsonValueKind.Object ? [.. covers.EnumerateObject().Select(one => one.Name).Where(name => name.StartsWith("tool:", StringComparison.Ordinal)).Select(name => name["tool:".Length..])] : [];
    }

    [Fact]
    public void AWordInsideAnotherWord_IsNotAMatch()
    {
        static KeyValuePair<string, string> File(string name, string text) => new(name, text);
        var book = HelpBook.From(new Dictionary<string, string>([
            File("dialogs/en.md", "# The dialog\n\n## whatItIs\n\nA dialog, and a catalog.\n"), File("dialogs/article.json", "{}"),
            File("notes/en.md", "# What is kept\n\n## whatItIs\n\nThe logs.\n"), File("notes/article.json", "{}")]));

        HelpSearch.Articles(book, "where is the log").Select(article => article.Id).Should().Equal("notes");
    }

    private static string Bare(string text) => string.Concat(text.Where(letter => !char.IsWhiteSpace(letter)));
}
