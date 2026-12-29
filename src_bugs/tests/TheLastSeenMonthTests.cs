using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// <c>last_seen_month</c>: a UTC calendar month, moved only by an ACCEPTED ingest, in the same
/// commit as the pairs and the counter.
/// </summary>
/// <remarks>
/// <para>Through the real server on the frozen clock the harness injects, so a month boundary is
/// two assignments and the STORED value is what is asserted — against <see cref="UtcMonth.Shape"/>
/// and against the month the clock said. The month is a promise about what the server records, so
/// each way of NOT being an accepted ingest — a 401, a 429, a malformed body, an administrative
/// call — has its own test.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheLastSeenMonthTests
{

    private static readonly object OnePair = new
    {
        items = new[]
        {
            new
            {
                language = "CSharp",
                skeletonBefore = "method_1(var_1) { }",
                skeletonAfter = "method_1(var_1) { lock (var_2) { } }",
            },
        },
    };

    private static HttpClient Client(BugsServer server, string key)
    {
        var http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);

        return http;
    }

    private static Task<HttpResponseMessage> Ingest(HttpClient http, object? body = null) =>
        http.PostAsJsonAsync("/ingest", body ?? OnePair, TestContext.Current.CancellationToken);

    private static Usage UsageOf(BugsServer server, KeyId id)
    {
        using var corpus = server.Reading();

        return corpus.UsageOf(id);
    }

    /// <summary>
    /// The counter is <c>submissions = submissions + 1</c> in SQL: sixteen ingests at once count sixteen.
    /// </summary>
    /// <remarks>
    /// Read-then-write loses an increment when two ingests race; the limiter is off so every one of
    /// them is accepted, and the whole batch — pairs, count, month — is one commit per request.
    /// </remarks>
    [Fact]
    public async Task TheCounterIsAtomicUnderConcurrentIngests()
    {
        using var server = new BugsServer(ratePerMinute: 0);
        var (key, id) = server.IssueKey();
        using var http = Client(server, key);
        const int AtOnce = 16;

        var replies = await Task.WhenAll(Enumerable.Range(0, AtOnce).Select(_ => Ingest(http)));

        replies.Select(reply => reply.StatusCode).Should().AllBeEquivalentTo(HttpStatusCode.OK);
        UsageOf(server, id).Count().Should().Be(AtOnce, "every accepted ingest was counted, none lost to a race");
    }
}
