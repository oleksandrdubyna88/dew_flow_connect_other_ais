using System.Net.Http.Headers;
using CoaiMcp.Collecting;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using CoaiMcp.Tests;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The real client against the real server: the one check that is not two suites agreeing with
/// themselves.
/// </summary>
/// <remarks>
/// <para><b>This file is the answer to the loudest finding of the code round.</b> The wire contract
/// had two implementations and no live check between them — the convention is explicit that two
/// suites agreeing with the same file is not that check — and the catalogue said so in as many
/// words. The types are shared now, which removes the drift this was most likely to catch; what it
/// still catches is everything a shared record cannot promise: that `UploadRun` derives the id the
/// server derives, that it reads the words the server writes, that the AOT serializers on both sides
/// bind each other's documents, and that a refusal arrives as a refusal rather than as an unknown
/// word.</para>
/// <para>`UploadRun.RunAsync` had no test at all before this — only its private mapping did.</para>
/// </remarks>
[Collection("the-server")]
public sealed class BothHalvesTests : IDisposable
{
    private readonly string _dir =
        TempDir.For("coai-both-").Path;

    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    /// <summary>Where the client sends. The factory answers it in-process whatever the host says.</summary>
    private static readonly Uri Anywhere = new("http://localhost");

    /// <summary>A kept decision — spelled here because this class's own <c>Keep</c> is the seeding method.</summary>
    private const int Kept = CoaiMcp.Core.Collecting.Keep.Kept;

    private RoundsDb Db() => RoundsDb.Open(_dir, _log)!;

    [Fact]
    public async Task APairKeptHereArrivesThereAndIsMarkedSent()
    {
        Keep(new CollectedPair(
            "GetOrAdd", "CSharp", "method_1(var_1) { }", "method_1(var_1) { lock (var_2) { } }"));

        using var server = new BugsServer();
        var (key, _) = server.IssueKey();
        using var db = Db();

        var summary = await Run(server, db, key);

        summary.Should().BeEquivalentTo(
            new UploadSummary(Offered: 1, Accepted: 1), "the pair crossed and was taken");

        using var corpus = server.Reading();
        var there = corpus.Waiting(10).Should().ContainSingle().Subject;
        there.Language.Should().Be("CSharp");
        there.Before.Should().Contain("method_1");
        there.EntryId.Should().Be(
            PairId.Of(new UploadedPair("CSharp", there.Before, there.After)),
            "the client matches acknowledgements against this id, so it must be derivable");

        db.Sendable(10).Should().BeEmpty("a pair the server acknowledged is not offered again");
    }

    /// <summary>
    /// A refusal crosses as a refusal, is written down here, and can be undone.
    /// </summary>
    /// <remarks>
    /// The word matters twice: the client recognises it (an unknown word now stops the batch rather
    /// than being read as a refusal), and `--requeue-refused` is what clears the column after the
    /// normaliser that caused it is repaired. Without that command a refusal is permanent.
    /// </remarks>
    [Fact]
    public async Task ARefusalIsRecordedWithItsWordAndCanBeRequeued()
    {
        Keep(new CollectedPair(
            "ChargeAcmeCustomer",
            "CSharp",
            "method_1() { ChargeAcmeCustomer(); }",
            "method_1() { lock (var_1) { } }"));

        using var server = new BugsServer();
        var (key, _) = server.IssueKey();
        using var db = Db();

        var summary = await Run(server, db, key);

        summary.Refused.Should().Be(1);
        db.Sendable(10).Should().BeEmpty("a refused pair is not offered again");
        using (var corpus = server.Reading())
        {
            corpus.Waiting(10).Should().BeEmpty("a refusal lands in no table");
        }

        db.RequeueRefused().Should().Be(1);
        db.Sendable(10).Should().ContainSingle("a repaired normaliser must be able to re-offer it");
    }

    /// <summary>More pairs than one batch holds, and every one of them arrives.</summary>
    /// <remarks>
    /// It sent ONE batch and answered success, so a queue past the cap reported a number that was
    /// true about the batch and false about the queue. The cap here is the real one, so this test
    /// sends a real 200-pair request and then another. (Code round, codex.)
    /// </remarks>
    [Fact]
    public async Task AQueuePastOneBatchIsSentInFull()
    {
        Keep([.. Enumerable.Range(0, UploadRun.PerBatch + 3).Select(n => new CollectedPair(
            $"Method{n}", "CSharp", $"method_1(var_{n}) {{ }}", $"method_1(var_{n}) {{ var_2 = 0; }}"))]);

        using var server = new BugsServer();
        var (key, _) = server.IssueKey();
        using var db = Db();

        var summary = await Run(server, db, key, limit: 1000);

        summary.Accepted.Should().Be(UploadRun.PerBatch + 3, "one batch is not the whole queue");
        db.Sendable(1000).Should().BeEmpty();
        using var corpus = server.Reading();
        corpus.WaitingCount().Should().Be(UploadRun.PerBatch + 3);
    }

    // ------------------------------------------------------------------------------------------
    // A comment, end to end (story 4.2 of PLAN_a_comment_crosses_the_machine_boundary.md).
    // ------------------------------------------------------------------------------------------

    /// <summary>What a person wrote here is what the server holds, and the pair is marked sent.</summary>
    /// <remarks>
    /// The whole story in one assertion chain: the local column, the route an old server does not
    /// have, the server's own column, and the acknowledgement written back — with nothing said about
    /// a lost comment, because nothing was lost.
    /// </remarks>
    [Fact]
    public async Task ACommentWrittenHereIsHeldThereAndThePairIsMarkedSent()
    {
        var id = Keep(new CollectedPair(
            "GetOrAdd", "CSharp", "method_1(var_1) { }", "method_1(var_1) { lock (var_2) { } }"))[0];

        using var server = new BugsServer();
        var (key, _) = server.IssueKey();
        using var db = Db();
        db.RecordDecide([new CommentedDecision(id, Kept, "this one bit us in production")]);

        (await Run(server, db, key)).Accepted.Should().Be(1);

        using var corpus = server.Reading();
        corpus.Waiting(10).Should().ContainSingle().Which.Comment.Should().Be(
            "this one bit us in production", "the words crossed with the pair, verbatim");
        var here = db.Pairs(10).Should().ContainSingle().Subject;
        here.SentUtc.Should().NotBeEmpty("the server acknowledged it");
        here.CommentLost.Should().BeEmpty("and it held the words, so nothing was lost");
    }

    private static async Task<UploadSummary> Run(
        BugsServer server, RoundsDb db, string key, int limit = 10)
    {
        using var http = server.CreateClient();
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        return await new UploadRun(http).RunAsync(
            db, Anywhere, key, limit, TestContext.Current.CancellationToken);
    }

    private IReadOnlyList<long> Keep(params CollectedPair[] pairs) => Seed.KeptPairs(_dir, pairs);

    public void Dispose() => Scratch.Delete(_dir);
}
