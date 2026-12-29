using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoaiMcp.Tests;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

[Collection(ServerCollection.Name)]
public sealed class UsageEndpointTests
{
    private static void Seed(TeamServer server, params (string Email, string Outcome)[] runs) =>
        File.WriteAllLines(
            Path.Combine(server.DataDir, "usage.jsonl"),
            runs.Select(r => JsonSerializer.Serialize(new
            {
                utc = DateTimeOffset.UtcNow.ToString("O"),
                provider = "codex",
                model = "m",
                role = "Architecture",
                stage = "TeamServer",
                seconds = 5.0,
                tokensIn = 100,
                tokensOut = 10,
                costUsd = (double?)null,
                outcome = r.Outcome,
                email = r.Email,
            })));

    [Fact]
    public async Task EverybodySeesTheirOwnSpendingAndNobodyElsesOnMeScope()
    {
        using var server = new TeamServer();
        Seed(server, ($"dev@{TeamServer.Domain}", "ok"), ($"dev@{TeamServer.Domain}", "ok"), ($"other@{TeamServer.Domain}", "ok"));

        var mine = await server.ClientFor($"dev@{TeamServer.Domain}").GetFromJsonAsync<UsageDto>("/api/usage");

        mine!.Scope.Should().Be("me");
        mine.Vendors.Should().ContainSingle().Which.Runs.Should().Be(2);
        mine.People.Should().BeEmpty("the personal view is not a directory of colleagues");
    }
}
