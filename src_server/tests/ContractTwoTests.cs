using System.Net;
using System.Net.Http.Json;
using CoaiServer;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// Contract 2 (research/PLAN_one_model_catalog.md, epic 2, story 5): a review request may carry the row's effort and the
/// person's system prompt, and the server decides what it TAKES — and says what it did not.
/// </summary>
/// <remarks>
/// <para>The client composes the whole prompt and the server relays it, so taking a system prompt means placing it
/// before the prompt's own finding contract, which stays last. It is taken only when the operator allows it (off by
/// default), is held in memory only — the job store keeps nothing on disk — and its record carries a hash, never the
/// text.</para>
/// <para>Effort is applied where the vendor's runtime lists levels (claude), clamped to the operator's cap, and dropped
/// with its reason where it is unmeasured (codex).</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class ContractTwoTests
{
    private const string Vendors = """
        [{ "id": "claude", "runtime": "claude", "models": ["opus"], "slots": ["a"] },
         { "id": "codex", "runtime": "codex", "models": ["gpt-5.6-luna"], "slots": ["b"] }]
        """;

    private const string Prompt = "You are an independent reviewer.\n\n## The finding contract\n\nReturn ONLY a JSON object.";

    private static TeamServer Server(IDictionary<string, string?>? settings = null)
    {
        var server = new TeamServer(settings);
        File.WriteAllText(Path.Combine(server.DataDir, "vendors.json"), Vendors);

        return server;
    }

    private static ReviewRequestDto Request(string vendor = "claude", string model = "opus", string prompt = Prompt) =>
        new(vendor, model, prompt, "Architecture", 60);

    private static async Task<(ReviewAcceptedDto Accepted, JobRecord Job, HttpResponseMessage Response)> Submit(TeamServer server, ReviewRequestDto request)
    {
        var response = await server.ClientFor($"dev@{TeamServer.Domain}").PostAsJsonAsync("/api/reviews", request);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        var accepted = (await response.Content.ReadFromJsonAsync<ReviewAcceptedDto>())!;
        var job = server.Services.GetRequiredService<JobStore>().Find(accepted.Id, $"dev@{TeamServer.Domain}")!;

        return (accepted, job, response);
    }
}
