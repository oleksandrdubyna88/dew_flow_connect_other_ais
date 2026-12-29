using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The whole authorisation model is "the email comes from a verified token". Every test here
/// presents something that must NOT be accepted.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class AuthenticationTests
{

    [Fact]
    public async Task ACallerOutsideTheCompany_Is403()
    {
        using var server = new TeamServer();
        using var client = server.ClientFor("eve@evil.example");

        var response = await client.GetAsync("/api/whoami", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "the domain is the boundary, and a valid token from outside it is still outside it");
    }

    [Fact]
    public async Task ATokenSignedWithAnotherKey_IsRefused()
    {
        using var server = new TeamServer();
        using var client = server.WithToken(
            Tokens.For($"attacker@{TeamServer.Domain}", "a-completely-different-key-32bytes!!"));

        var response = await client.GetAsync("/api/whoami", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Google sets <c>email_verified: false</c> in some tenants, and an unverified address is
    /// somebody else's until it is verified.
    /// </summary>
    [Fact]
    public async Task AnUnverifiedEmail_IsRefused()
    {
        using var server = new TeamServer();
        using var client = server.WithToken(Tokens.WithClaims(
            TeamServer.LocalSigningKey,
            [new Claim("email", $"unverified@{TeamServer.Domain}"), new Claim("email_verified", "false")]));

        var response = await client.GetAsync("/api/whoami", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HealthAndClientConfig_NeedNoToken()
    {
        using var server = new TeamServer();
        using var client = server.CreateClient();

        (await client.GetAsync("/api/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/client-config", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK,
                "the caller has no token yet — that is what it is for");
    }
}
