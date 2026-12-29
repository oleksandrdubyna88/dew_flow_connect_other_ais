using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary><c>GET /api/usage?windows=…</c> carries <c>gauges</c> through the real host; <c>?window=</c> alone does not (6.2).</summary>
[Collection(ServerCollection.Name)]
public sealed class RoundsPerPercentEndpointTests
{

    private static async Task<JsonNode> Get(TeamServer server, string query)
    {
        var response = await server.ClientFor($"dev@{TeamServer.Domain}").GetAsync($"/api/usage{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }
}
