using System.Text;
using System.Text.Json;
using CoaiMcp.Help;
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
            Ask(query: $"coai said: {error.Seen} — what do I do?").GetProperty("error").GetProperty("id").GetString().Should().Be(error.Id);
            Book.Articles.Should().Contain(article => article.AnswersTo(error.Article), $"{error.Id} sends the reader there");
        }
    }

    [Theory]
    [InlineData("the database seems to be locked", "database-is-locked")]
    [InlineData("How do I change the text size", "")]
    [InlineData("exit code 1", "")]
    [InlineData("how do I change the folder of the backup", "")]
    public void AMessageInOtherWords_IsFound_AndAQuestionAboutSomethingElseGetsNoEntry(string query, string id) =>
        (Ask(query: query).TryGetProperty("error", out var error) ? error.GetProperty("id").GetString() : string.Empty).Should().Be(id);

    [Fact]
    public void WhatTheHelpDoesNotHave_IsAnsweredWithTheList_NeverWithAGuess()
    {
        foreach (var answer in new[] { Ask(), Ask(id: "no-such-article"), Ask(query: "zzqx vvkp") })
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
