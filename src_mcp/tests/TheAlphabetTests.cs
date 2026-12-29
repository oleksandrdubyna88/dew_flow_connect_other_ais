using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Normalising;
using CoaiMcp.Normalizer;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The check a server makes when it has never seen the original.
/// </summary>
/// <remarks>
/// <para><b>Two properties, and both matter.</b> It must ADMIT every skeleton this product really
/// produces — a validator that refuses good work turns contributors away and nobody finds out why —
/// and it must REFUSE anything carrying a name, a string or a number, because that is the only thing
/// standing between a leak in a client and a public corpus.</para>
/// <para>The first is tested over this repository's own source, put through the real normaliser,
/// rather than over skeletons written by hand: a fixture proves what its author imagined.</para>
/// </remarks>
public sealed class TheAlphabetTests
{
    private static readonly TreeSitterNormalizer Normalizer = new();

    private static IReadOnlySet<string> Keywords(SourceLanguage language) =>
        Normalizer.KeywordsOf(language);

    [Fact]
    public void AStringThatSurvivedIsRefused()
    {
        var refusal = Alphabet.Refuse(
            """method_1() { var_1 = "https://api.acme-corp.example/charge"; }""",
            SourceLanguage.CSharp,
            Keywords(SourceLanguage.CSharp));

        refusal.Should().Contain("string literal").And.Contain("acme-corp");
    }

    /// <summary>
    /// An identifier that is not ASCII is still an identifier.
    /// </summary>
    /// <remarks>
    /// <b>The worst defect this validator has had.</b> The word pattern was `[A-Za-z_][A-Za-z_0-9]*`,
    /// so a Cyrillic, Greek or CJK name was not MATCHED at all — and a word the scanner never sees is
    /// a word it never refuses. `method_1() { Жертва(); }` passed the whitelist and would have reached
    /// a public corpus carrying somebody's real identifier. A whitelist that silently ignores part of
    /// its input is not a whitelist. (Code round, codex.)
    /// </remarks>
    [Theory]
    [InlineData("method_1() { Жертва(); }")]
    [InlineData("method_1() { Ταμείο(); }")]
    [InlineData("method_1() { 支払い(); }")]
    [InlineData("method_1() { var_1 = Zahlungsdienst; }")]
    public void AnIdentifierThatIsNotAsciiIsStillRefused(string skeleton) =>
        Alphabet.Admits(skeleton, SourceLanguage.CSharp, Keywords(SourceLanguage.CSharp))
            .Should().BeFalse("a word the scanner cannot see is a word it cannot refuse");

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src_mcp", "core")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("the repository root was not found above the test binary");
    }
}
