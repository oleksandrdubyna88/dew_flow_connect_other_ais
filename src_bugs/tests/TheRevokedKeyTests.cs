using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoaiMcp.Tests;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// Revoking a key actually stops an ingest — before the limiter, and before any write.
/// </summary>
/// <remarks>
/// <para>"The operator's stop button does not stop anything" is the failure worth pinning, so the
/// stop button here is the real one: the <c>--revoke</c> one-shot, run in-process against the
/// database the server holds. A revoked key is one whose <c>revoked_utc</c> is non-empty, and
/// <see cref="Corpus.KeyFor"/> never answers one — deleting that filter is how the first test goes
/// red.</para>
/// <para><c>TheRouteTests.ARevokedKeyAndAnUnknownKeyAnswerTheSame</c> already proves the two are
/// indistinguishable; this proves the BEFORE and AFTER around the revocation, and the order the
/// refusal happens in.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheRevokedKeyTests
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

    private static Task<HttpResponseMessage> Ingest(HttpClient http) =>
        http.PostAsJsonAsync("/ingest", OnePair, TestContext.Current.CancellationToken);

    [Fact]
    public async Task RevokingActuallyStopsAnIngest_BeforeAndAfter()
    {
        using var server = new BugsServer();
        var (key, id) = server.IssueKey();
        using var http = server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);

        (await Ingest(http)).StatusCode.Should().Be(HttpStatusCode.OK, "before: the key works");

        Admin.Run(["--revoke", "--id", id.Value], BugsServer.Secret, server.DataDir, server.Clock)
            .Should().Be(0, "the operator's stop button, while the server serves");

        (await Ingest(http)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "after: it does not");

        using var corpus = server.Reading();
        corpus.WaitingCount().Should().Be(1, "the second request wrote nothing");
        corpus.UsageOf(id).Count().Should().Be(1, "and counted nothing");
    }
}
