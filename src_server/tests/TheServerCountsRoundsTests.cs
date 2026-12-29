using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>The trailing 5 h and 24 h windows, and several windows answered from one scan (story 5.1).</summary>
public sealed class SeveralWindowsTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 11, 12, 0, 0, TimeSpan.Zero);

    private static UsageLine At(int minutesAgo, string round) =>
        new(Now.AddMinutes(-minutesAgo), "dev@example.com", "codex", "m", "Architecture", "ok", 5, 100, 10, null)
        {
            Round = round,
            ClientAttempt = "first",
            Job = round,
        };

    [Fact]
    public void APersonalAnswer_WithSeveralWindows_IsTheCallersOwn()
    {
        var mine = new UsageLine(Now.AddMinutes(-5), "dev@example.com", "codex", "m", "Architecture", "ok", 5, 1, 1, null) { Round = "00000000000000000000000000000001" };
        var theirs = mine with { Email = "other@example.com", Round = "00000000000000000000000000000002" };
        var windows = ((WindowsAsked.Read)UsageWindow.Several("5h", Now)).Windows;

        var answer = UsageEndpoints.Answer(
            _ => new UsageScan([mine, theirs], 0),
            new UsageAsk(UsageWindow.Range("today", Now)!, UsageScope.Me, windows),
            new Caller("dev@example.com", "", IsAdmin: false),
            Now);

        var five = answer.Windows!.Single();
        five.Vendors.Single().Rounds.Should().Be(1, "a person's windows count their own rounds, never a colleague's");
        five.People.Should().BeEmpty("the personal view is not a directory of colleagues, in a window either");
    }
}

/// <summary><c>GET /api/usage?windows=…</c> through the real host (story 5.1).</summary>
[Collection(ServerCollection.Name)]
public sealed class RoundCountsEndpointTests
{

    private static void Seed(TeamServer server, params object[] lines) =>
        File.WriteAllLines(Path.Combine(server.DataDir, "usage.jsonl"), lines.Select(l => JsonSerializer.Serialize(l)));

    private static async Task<JsonNode> Get(TeamServer server, string email, string query)
    {
        var response = await server.ClientFor(email).GetAsync($"/api/usage{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }
}
