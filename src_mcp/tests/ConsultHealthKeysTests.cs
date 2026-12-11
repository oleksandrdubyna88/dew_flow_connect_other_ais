using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>E1.S5 (D13): the health key of a consultant is built in one place — <c>&lt;kind&gt;</c> for a caller's first, <c>also-&lt;kind&gt;-&lt;name&gt;</c> for a further one.</summary>
public sealed class ConsultHealthKeysTests
{
    private static IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> Map() => new Dictionary<string, IReadOnlyList<ConsultantChoice>>
    {
        [CallerIdentity.Claude] = [new("one", Runtime: "codex"), new ConsultantChoice("codex", Runtime: "codex", Row: """{"id":"row-two"}"""), new ConsultantChoice("three", Runtime: "codex")],
    };

    [Fact]
    public void TheFirstConsultantKeepsTheKindsOwnKey_AFurtherOneGetsTheAlsoForm()
    {
        ConsultHealthKeys.Of("claude", "one", first: true).Should().Be("claude");
        ConsultHealthKeys.Of("claude", "two", first: false).Should().Be("also-claude-two");
    }

    /// <summary>The same vectors as the extension's <c>consultantHealthMove.test.ts</c>: both halves spell the key with the Windows set, whatever OS they run on.</summary>
    [Theory]
    [InlineData("a/b:c", "also-claude-a_b_c")]
    [InlineData("row:1|x", "also-claude-row_1_x")]
    [InlineData("q?*<>\"\\", "also-claude-q______")]
    [InlineData("tab\there", "also-claude-tab_here")]
    [InlineData("plain-5.6", "also-claude-plain-5.6")]
    public void AFurtherKeysNameIsSpelledWithTheWindowsSetOnEveryOs(string name, string key)
    {
        ConsultHealthKeys.Of("claude", name, first: false).Should().Be(key);
        ConsultHealthKeys.For(new Dictionary<string, IReadOnlyList<ConsultantChoice>>(), "claude", name).Should().Be(key);
    }

    [Fact]
    public void TheKeyOfANamedConsultant_ComesFromItsPlaceInTheCallersList()
    {
        var map = Map();

        ConsultHealthKeys.For(map, "claude", "one").Should().Be("claude");
        ConsultHealthKeys.For(map, "claude", "row-two").Should().Be("also-claude-row-two", "the name is the catalog row's id, not the vendor id");
        ConsultHealthKeys.For(map, "claude", "three").Should().Be("also-claude-three");
        ConsultHealthKeys.For(map, "claude", "no-longer-listed").Should().Be("also-claude-no-longer-listed", "a conversation of a consultant that was removed still has a key, which the beat retires");
        ConsultHealthKeys.For(map, "codex", "claude").Should().Be("codex", "the shipped first consultant of another caller");
    }

    [Fact]
    public void EveryConfiguredKeyIsListed_TheFirstsAndTheFurtherOnes()
    {
        ConsultHealthKeys.Configured(Map()).Should().Contain(["claude", "codex", "gemini", "other", "also-claude-row-two", "also-claude-three"]);
    }

    [Theory]
    [InlineData("also-claude-x.answer.json", "also-claude-x")]
    [InlineData("also-claude-x.failure.json", "also-claude-x")]
    [InlineData("also-claude-x.check.json", "also-claude-x")]
    [InlineData("also-claude-x.check.lock", "also-claude-x")]
    [InlineData("also-claude-x-5.6.answer.json", "also-claude-x-5.6")]
    [InlineData("claude.answer.json", "")]
    [InlineData("model-also-x.check.json", "")]
    [InlineData("consultants.json", "")]
    public void TheKeyOfAFurtherConsultantsFile_IsReadFromItsName(string file, string key)
    {
        ConsultHealthKeys.FurtherKeyOf(file).Should().Be(key);
    }
}
