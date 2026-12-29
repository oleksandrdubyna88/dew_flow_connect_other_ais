using CoaiBugs;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Normalising;
using CoaiMcp.Normalizer;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The contributor's own words: stored verbatim, refused rather than scrubbed, and read only on
/// the route that exists to read them.
/// </summary>
/// <remarks>
/// <para>A comment is PUBLIC by the operator's decision of 2026-09-18, so nothing here sanitises
/// one. What these assert is the opposite: that the server takes what a person wrote, refuses what
/// would break a reader, and never quietly changes either.</para>
/// <para><b>The route is the mechanism.</b> A server older than this drops an unknown field in
/// silence, so a comment travels on a path that server does not have. The pair of tests that matter
/// most here are the two that prove the routes DIFFER — one reads a comment, the other ignores one
/// it is handed — because a mechanism that is only differently named is no mechanism.</para>
/// </remarks>
public sealed class TheCommentTests : IDisposable
{
    private readonly string _dir =
        TempDir.For("coai-bugs-").Path;

    private readonly IReadOnlyDictionary<string, IReadOnlySet<string>> _keywords;

    public TheCommentTests()
    {
        Directory.CreateDirectory(_dir);
        var normalizer = new TreeSitterNormalizer();
        _keywords = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["CSharp"] = normalizer.KeywordsOf(SourceLanguage.CSharp),
        };
    }

    private static readonly KeyId Key = new("key-1");

    private static readonly DateTimeOffset Sixteenth = new(2026, 9, 16, 10, 0, 0, TimeSpan.Zero);

    private readonly FrozenClock _clock = new(Sixteenth);

    private Corpus Open()
    {
        var corpus = Corpus.Open(Path.Combine(_dir, "coai-bugs.db"));
        corpus.Issue(Key, "a-hash", string.Empty, Audit.By(AdminId.Cli, _clock));

        return corpus;
    }

    private static UploadedPair Pair(string comment = "", string before = "method_1(var_1) { }") =>
        new("CSharp", before, "method_1(var_1) { lock (var_2) { } }", comment);

    /// <summary>The batch as the COMMENTED route takes it.</summary>
    private IReadOnlyList<UploadResult> Commented(Corpus corpus, params UploadedPair[] items) =>
        corpus.Accept(Key, UtcMonth.Of(Sixteenth),
                scope => Ingest.Take(scope, items, _keywords, commented: true))
            .Should().BeOfType<Accepted<UploadAnswer>.Stored>().Subject.Answer.Items!;

    private static string StoredComment(Corpus corpus) =>
        corpus.Waiting(50).Should().ContainSingle().Subject.Comment;

    /// <summary>
    /// The four kinds that are refused, each named by its code point rather than printed.
    /// </summary>
    /// <remarks>
    /// The character is built here from its NUMBER rather than written into the attribute: a lone
    /// surrogate is not a valid string for a runner that serialises theory arguments, and a test
    /// that cannot be enumerated is a test that silently does not run.
    /// </remarks>
    [Theory]
    [InlineData(0x0000, "U+0000")] // NUL truncates sqlite3's own output of a TEXT column
    [InlineData(0x000d, "U+000D")] // a bare CR is a client defect: the client normalises to LF
    [InlineData(0x001b, "U+001B")] // ESC hands a terminal listing to whoever wrote the comment
    [InlineData(0x202e, "U+202E")] // the Trojan Source shape, invisible to a reviewer
    [InlineData(0xd83d, "U+D83D")] // half an emoji: not a scalar value, not encodable as UTF-8
    public void ACommentHoldingWhatBreaksAReaderIsRefusedByCodePoint(int code, string named)
    {
        using var corpus = Open();

        var one = Commented(corpus, Pair($"before{(char)code}after"))
            .Should().ContainSingle().Subject;

        one.Took.Should().Be("refused");
        one.Why.Should().Contain(named);
        one.Why.Should().NotContain("before", "a refusal never quotes the comment back into a log");
    }

    // ------------------------------------------------------------------------------------------
    // The identity, and what the second contributor is told.
    // ------------------------------------------------------------------------------------------

    /// <summary>
    /// Two people, one skeleton: one row, the first comment, and the second is TOLD.
    /// </summary>
    /// <remarks>
    /// `duplicate` is a success, so without the sentence the second person is told their comment
    /// landed when it did not. Storing both would need a comments table, which is a story of its own.
    /// </remarks>
    [Fact]
    public void ASecondCommentOnOnePairIsNotStoredAndSaysSo()
    {
        using var corpus = Open();

        Commented(corpus, Pair("mine was first")).Should().ContainSingle()
            .Which.Took.Should().Be("accepted");

        var second = Commented(corpus, Pair("and mine was not")).Should().ContainSingle().Subject;

        second.Took.Should().Be("duplicate", "it is still a success; the client may stop sending it");
        second.Why.Should().Contain("already carries a comment").And.Contain("not stored");
        second.Why.Should().NotContain("promoted", "that is a different thing to be told");
        StoredComment(corpus).Should().Be("mine was first");
    }

    // ------------------------------------------------------------------------------------------
    // And it survives the one moment somebody decided it was worth keeping.
    // ------------------------------------------------------------------------------------------

    /// <summary>Promotion carries the comment into the corpus with its pair.</summary>
    /// <remarks>
    /// <para>The failure this would otherwise have is the quietest one available: quarantine shows
    /// the comment, a person reads it, decides on it, promotes — and the corpus keeps the pair
    /// without the only words anybody wrote about it. Nothing errors and nothing is logged; the
    /// sentence is simply not there afterwards.</para>
    /// <para>Read with <see cref="TestSql"/> rather than through <see cref="Corpus"/>, because what
    /// is being asserted is what the <c>INSERT … SELECT</c> actually wrote into the column.</para>
    /// </remarks>
    [Fact]
    public void ThePromotedPairKeepsTheComment()
    {
        var path = Path.Combine(_dir, "coai-bugs.db");
        using (var corpus = Corpus.Open(path))
        {
            corpus.Issue(Key, "a-hash", string.Empty, Audit.By(AdminId.Cli, _clock));
            var id = Commented(corpus, Pair("this one bit us in production"))[0].EntryId;

            corpus.Promote(id, UtcInstant.Of(Sixteenth.AddHours(1))).Should().BeTrue();
        }

        TestSql.Scalar(path, "SELECT comment FROM corpus")
            .Should().Be("this one bit us in production");
    }

    public void Dispose() => Scratch.Delete(_dir);
}
