using System.Net;
using System.Net.Http.Json;
using CoaiMcp.Tests;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The two admin routes — the roster and the company spending — answer the SAME caller the same way,
/// whether that caller presents an identity-provider token or a session minted from one.
/// </summary>
/// <remarks>
/// Both routes sit behind the one <see cref="CallerFilter"/> and the one admin decision,
/// <see cref="AdminOnly.RefusalFor"/> — applied to the whole of <c>/api/people</c> by <see cref="AdminFilter"/>
/// and to the company branch of <c>/api/usage</c> from inside its handler — so this is a pin rather than
/// a repair: the risk consultation on story 2.1 (2026-10-10) asked for the agreement to be observed,
/// because a disagreement here is an admin who can see who spent what but not who is signed in, or the
/// reverse — and nothing else exercises the two together.
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class PeopleAndUsageAgreeTests
{
    private const string PeopleRoute = "/api/people";

    private const string CompanyRoute = "/api/usage?scope=company";

    private static string Dev => $"dev@{TeamServer.Domain}";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<string> SessionTokenFor(TeamServer server, string email)
    {
        using var client = server.ClientFor(email, "Somebody");
        var response = await client.PostAsync("/api/session", content: null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<SessionDto>(Ct))!.Token;
    }

    private static async Task<(HttpStatusCode People, HttpStatusCode Company)> BothAsync(HttpClient client) =>
        ((await client.GetAsync(PeopleRoute, Ct)).StatusCode, (await client.GetAsync(CompanyRoute, Ct)).StatusCode);

    [Fact]
    public async Task ANonAdmin_IsRefusedOnBothRoutes_ByRawTokenAndBySession()
    {
        using var server = new TeamServer();
        using var raw = server.ClientFor(Dev);
        using var session = server.WithToken(await SessionTokenFor(server, Dev));

        (await BothAsync(raw)).Should().Be((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden));
        (await BothAsync(session)).Should().Be((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden));
    }
}
