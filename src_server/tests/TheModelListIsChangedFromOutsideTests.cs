using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>An admin changes which models a vendor offers, from the settings page (issue #1292).</summary>
[Collection(ServerCollection.Name)]
public sealed class TheModelListIsChangedFromOutsideTests
{
    private const string File_ = """
        [{ "id": "codex", "runtime": "codex", "Models": ["gpt-6.3-astra"], "slots": ["a"], "note": "kept <by hand>" },
         { "id": "google", "runtime": "antigravity", "models": ["gemini-4-neon-high"], "slots": ["a"] }]
        """;

    private static TeamServer Server(string on = "true")
    {
        var server = new TeamServer(new Dictionary<string, string?> { ["Coai__RemoteManagement"] = on });
        File.WriteAllText(PathOf(server), File_);

        return server;
    }

    private static string PathOf(TeamServer server) => Path.Combine(server.DataDir, "vendors.json");

    private static HttpClient Admin(TeamServer server) => server.ClientFor($"boss@{TeamServer.Domain}");

    private static async Task<string> RevisionOf(HttpClient client) =>
        (await client.GetFromJsonAsync<CatalogDto>("/api/catalog"))!.ModelsRevision;

    private static Task<HttpResponseMessage> Save(HttpClient client, string vendor, string revision, params string[] models) =>
        client.PutAsJsonAsync($"/api/vendors/{vendor}/models", new ModelListRequestDto(models, revision));

    [Fact]
    public async Task ASavedListIsOfferedAtOnceAndNothingElseInTheFileMoves()
    {
        using var server = Server();
        var admin = Admin(server);

        var saved = await Save(admin, "codex", await RevisionOf(admin), "gpt-6.4-astra", "gpt-6.3-astra");

        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        var catalog = await admin.GetFromJsonAsync<CatalogDto>("/api/catalog");
        catalog!.Vendors[0].Models.Should().Equal("gpt-6.4-astra", "gpt-6.3-astra");
        (await saved.Content.ReadFromJsonAsync<ModelListDto>())!.ModelsRevision.Should().Be(
            catalog.ModelsRevision, "the next save on the same card must not meet its own save as somebody else's");
        var file = JsonNode.Parse(File.ReadAllText(PathOf(server)))!;
        ((string?)file[0]!["note"]).Should().Be("kept <by hand>");
        file[0]!.AsObject().Should().HaveCount(5, "a list that a hand wrote as Models is replaced, and no second one stands beside it");
        file[1]!.ToJsonString().Should().Be(JsonNode.Parse(File_)![1]!.ToJsonString());
    }

    [Theory]
    [InlineData("""[{ "id": "codex", "runtime": "codex", "models": ["gpt-6.3-mini"], "slots": ["a"] }]""", "stale_revision")]
    [InlineData("""[{ "id": "codex", "runtime": "codex", "models": [""", "file_invalid")]
    [InlineData("""[{ "id": "codex", "runtime": "codex", "models": ["gpt-6.3-mini"], "slots": ["a"] }, null]""", "file_invalid")]
    public async Task AnEditMadeOnTheMachineMeanwhileIsNeverOverwritten(string edited, string reason)
    {
        using var server = Server();
        var admin = Admin(server);
        var seen = await RevisionOf(admin);
        File.WriteAllText(PathOf(server), edited);

        var answer = await Save(admin, "codex", seen, "gpt-6.4-astra");

        answer.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await answer.Content.ReadFromJsonAsync<ModelListConflictDto>())!.Reason.Should().Be(reason);
        File.ReadAllText(PathOf(server)).Should().Be(edited);
    }

    [Fact]
    public async Task AHalfFinishedEditIsNotOverwrittenByASaveThatSawTheListBeforeIt()
    {
        // The catalog keeps offering the last good list while the file is broken, so the page shows a list that the file does not hold.
        using var server = Server();
        var admin = Admin(server);
        await RevisionOf(admin);
        const string broken = """[{ "id": "codex" """;
        File.WriteAllText(PathOf(server), broken);

        var answer = await Save(admin, "codex", await RevisionOf(admin), "gpt-6.4-astra");

        answer.StatusCode.Should().Be(HttpStatusCode.Conflict);
        File.ReadAllText(PathOf(server)).Should().Be(broken);
    }

    [Theory]
    [InlineData("dev", "true", "Coai:Admins")]
    [InlineData("boss", "false", "Coai:RemoteManagement")]
    public async Task OnlyAnAdminOfAServerThatAllowsItChangesAnything(string who, string on, string setting)
    {
        using var server = Server(on);
        var client = server.ClientFor($"{who}@{TeamServer.Domain}");

        var answer = await Save(client, "codex", await RevisionOf(client), "gpt-6.4-astra");

        answer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).Should().Contain(setting);
        File.ReadAllText(PathOf(server)).Should().Be(File_);
        (await client.GetFromJsonAsync<CatalogDto>("/api/catalog"))!.Manage!.Models.Should().BeFalse("no page may draw a button that is refused");
    }

    [Theory]
    [InlineData("codex", "--dangerously-skip-permissions")]
    [InlineData("codex", "gpt-6.4 astra")]
    [InlineData("codex", "gpt-6.4-astra\n")]
    [InlineData("codex", "Claude-Opus-5-6")]
    [InlineData("google", "claude-opus-5-6")]
    [InlineData("google", "gpt-6.4-astra")]
    [InlineData("codex", "gpt-6.4-astra", "GPT-6.4-astra")]
    [InlineData("codex")]
    public async Task ANameThatCouldBeAnOptionOrRunOnTheWrongAccountIsRefused(string vendor, params string[] models)
    {
        using var server = Server();
        var admin = Admin(server);

        var answer = await Save(admin, vendor, await RevisionOf(admin), models);

        answer.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        File.ReadAllText(PathOf(server)).Should().Be(File_);
    }

    [Fact]
    public async Task OneModelWrittenInTwoCasesIsOneRequest()
    {
        using var server = Server();
        var client = server.ClientFor($"dev@{TeamServer.Domain}");
        Task<HttpResponseMessage> Ask(string model) => client.PostAsJsonAsync(
            "/api/reviews", new ReviewRequestDto("codex", model, "review this", "Architecture", 60, IdempotencyKey: "one-question-1"));

        var first = await (await Ask("gpt-6.3-astra")).Content.ReadFromJsonAsync<ReviewAcceptedDto>();
        var second = await Ask("GPT-6.3-Astra");

        second.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await second.Content.ReadFromJsonAsync<ReviewAcceptedDto>())!.Id.Should().Be(first!.Id);
    }
}
