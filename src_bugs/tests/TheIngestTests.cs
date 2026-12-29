using CoaiBugs;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Normalising;
using CoaiMcp.Normalizer;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// Taking a batch: every item judged on its own, and nothing identifying kept.
/// </summary>
/// <remarks>
/// This is the boundary the whole plan protects. Five stories of care about anonymity are worth
/// exactly what these decisions let through.
/// </remarks>
public sealed class TheIngestTests : IDisposable
{
    private readonly string _dir =
        TempDir.For("coai-bugs-").Path;

    private readonly IReadOnlyDictionary<string, IReadOnlySet<string>> _keywords;

    public TheIngestTests()
    {
        Directory.CreateDirectory(_dir);
        var normalizer = new TreeSitterNormalizer();
        _keywords = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["CSharp"] = normalizer.KeywordsOf(SourceLanguage.CSharp),
            ["TypeScript"] = normalizer.KeywordsOf(SourceLanguage.TypeScript),
        };
    }

    private static readonly KeyId Key = new("key-1");

    private static readonly DateTimeOffset Sixteenth = new(2026, 9, 16, 10, 0, 0, TimeSpan.Zero);

    private readonly FrozenClock _clock = new(Sixteenth);

    /// <summary>A corpus with the batch's key issued: `Accept` checks the key is in force before it writes.</summary>
    private Corpus Open()
    {
        var corpus = Corpus.Open(Path.Combine(_dir, "coai-bugs.db"));
        corpus.Issue(Key, "a-hash", string.Empty, Audit.By(AdminId.Cli, _clock));

        return corpus;
    }

    private static readonly UploadedPair Good =
        new("CSharp", "method_1(var_1) { }", "method_1(var_1) { lock (var_2) { } }");

    /// <summary>The batch's results, through the real batch transaction, which is all any test here reads.</summary>
    private IReadOnlyList<UploadResult> Take(Corpus corpus, params UploadedPair[] items) =>
        corpus.Accept(Key, UtcMonth.Of(Sixteenth), scope => Ingest.Take(scope, items, _keywords))
            .Should().BeOfType<Accepted<UploadAnswer>.Stored>().Subject.Answer.Items!;

    /// <summary>
    /// One refusal never strands its neighbours.
    /// </summary>
    /// <remarks>
    /// The defect a plan reviewer traced out before this existed: a whole-batch 4xx is a batch the
    /// client retries unchanged, for ever, with every valid pair behind the invalid one. So the
    /// answer is per item and the good ones land.
    /// </remarks>
    [Fact]
    public void OneBadPairDoesNotStrandTheGoodOnes()
    {
        using var corpus = Open();
        var leaky = new UploadedPair(
            "CSharp", "method_1() { ChargeAcmeCustomer(); }", "method_1() { lock (var_1) { } }");
        var other = new UploadedPair("CSharp", "method_1() { }", "method_1() { var_1 = 0; }");

        var answer = Take(corpus, Good, leaky, other);

        answer.Select(one => one.Took).Should().Equal(["accepted", "refused", "accepted"]);
        answer[1].Why.Should().Contain("ChargeAcmeCustomer", "a person must be told WHICH word");
        corpus.Waiting(50).Should().HaveCount(2, "the refusal lands in no table");
    }

    /// <summary>Both halves are checked, because a pair is as anonymous as its worse side.</summary>
    [Fact]
    public void TheAfterHalfIsCheckedToo()
    {
        using var corpus = Open();
        var leakyAfter = new UploadedPair(
            "CSharp", "method_1() { }", "method_1() { AcmePaymentGateway.Charge(); }");

        var answer = Take(corpus, leakyAfter);

        answer[0].Took.Should().Be("refused");
        answer[0].Why.Should().Contain("AcmePaymentGateway");
    }

    public void Dispose() => Scratch.Delete(_dir);
}
