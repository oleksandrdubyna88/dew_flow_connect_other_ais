using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The five admin routes, over real HTTP, against the real serializer.
/// </summary>
/// <remarks>
/// <para>Same reason as <see cref="TheRouteTests"/>: the decisions are unit-tested, and what only an
/// HTTP test can see is the bearer header, the status codes, and above all the AOT JSON binding. Six
/// new shapes went into <c>BugsJson</c> for this story, and a serializer context that compiles
/// perfectly can still bind nothing at runtime — which is how a released `coai-server` once answered
/// 500 to everything.</para>
/// <para>Every test here reads its answers as a READER of the API does — through anonymous record
/// shapes declared at the bottom — rather than through the server's own wire types. A test that
/// deserialised with `AdminWire` would agree with the server about a field it had renamed.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheAdminRoutesTests
{
    /// <summary>The credential an administrator presents in these tests.</summary>
    private const string AdminKey = "an-administrators-key";

    /// <summary>A second one, so "an administrator" is never "the administrator".</summary>
    private const string OtherAdminKey = "another-administrators-key";

    private const string Configured = $"# alice\n{AdminKey}\n# bob\n{OtherAdminKey}";

    [Fact]
    public async Task IssuingAKeyReturnsItOnceAndStoresOnlyItsHash()
    {
        using var server = new BugsServer(adminKeys: Configured);
        using var http = server.Bearing(AdminKey);

        var reply = await http.PostAsJsonAsync(
            "/admin/keys", new { note = "for the tuesday workshop" }, TestContext.Current.CancellationToken);

        reply.StatusCode.Should().Be(HttpStatusCode.Created);
        reply.Headers.Location!.ToString().Should().StartWith("/admin/keys/");
        var issued = await Read<Issued>(reply);
        issued.Key.Should().NotBeNullOrWhiteSpace("this is the ONE response that carries a key");
        issued.Note.Should().Be("for the tuesday workshop");
        issued.CreatedUtc.Should().Be("2026-09-17T10:00:00.0000000Z", "stamped from the injected clock");

        // The key really is a key: it authenticates an ingest. That is the whole point of the
        // response, and a test that only checked the string was non-empty would pass for a stub.
        using var ingesting = server.Bearing(issued.Key);
        var used = await ingesting.PostAsJsonAsync("/ingest", OnePair, TestContext.Current.CancellationToken);
        used.StatusCode.Should().Be(HttpStatusCode.OK);

        using var corpus = server.Reading();
        corpus.KeyFor(issued.Key, BugsServer.Secret).Should().Be(
            issued.Id, "the stored hash must be of the key that was handed out, not of something else");
    }

    /// <summary>The audit names the administrator who acted, by their derived id.</summary>
    [Fact]
    public async Task TheAuditNamesWhichAdministratorActed()
    {
        using var server = new BugsServer(adminKeys: Configured);
        using var alice = server.Bearing(AdminKey);
        using var bob = server.Bearing(OtherAdminKey);
        var issued = await Issue(alice, "a contributor");
        (await Post<Revocation>(bob, $"/admin/keys/{issued.Id}/revoke")).Changed.Should().BeTrue();

        var trail = await Get<AuditPage>(alice, "/admin/audit");

        trail.Items.Should().HaveCount(2);
        trail.Items[0].Action.Should().Be("revoke", "newest first");
        trail.Items[0].AdminId.Should().Be(AdminId.Of(Corpus.HashOf(OtherAdminKey, BugsServer.Secret)).Value);
        trail.Items[0].Target.Should().Be(issued.Id);
        trail.Items[0].AtUtc.Should().Be(
            "2026-09-17T10:00:00.0000000Z", "an exact time: this is a log about administrators");
        trail.Items[1].Action.Should().Be("issue");
        trail.Items[1].AdminId.Should().Be(AdminId.Of(Corpus.HashOf(AdminKey, BugsServer.Secret)).Value);
        trail.Items[1].AdminId.Should().NotBe(
            trail.Items[0].AdminId, "two administrators must not be one row in the trail");
    }

    /// <summary>No admin response but the one issuance carries a key or a hash — asserted over all five.</summary>
    /// <remarks>
    /// The rule is stated once in `AdminWire` and enforced by the shapes having no field for a
    /// credential. This asserts it from OUTSIDE, on the bytes each route actually answers, because
    /// the rule is about what reaches a reader and not about a type declaration.
    /// </remarks>
    [Fact]
    public async Task OnlyTheIssuanceResponseEverCarriesACredential()
    {
        using var server = new BugsServer(adminKeys: Configured);
        using var http = server.Bearing(AdminKey);
        var issued = await Issue(http, "a contributor");
        using (var ingesting = server.Bearing(issued.Key))
        {
            await ingesting.PostAsJsonAsync("/ingest", OnePair, TestContext.Current.CancellationToken);
        }

        var hash = Corpus.HashOf(issued.Key, BugsServer.Secret);
        var adminHash = Corpus.HashOf(AdminKey, BugsServer.Secret);
        foreach (var route in new[] { "/admin/keys", "/admin/audit", "/admin/active" })
        {
            var body = await Body(http, route);
            body.Should().NotBeEmpty($"{route} must have answered something for this to prove anything");
            body.Should().NotContain(issued.Key, $"{route} must not carry a contributor's key");
            body.Should().NotContain(hash, $"{route} must not carry its hash either");
            body.Should().NotContain(AdminKey, $"{route} must not carry an administrator's key");
            body.Should().NotContain(adminHash, $"{route} must not carry an administrator's hash");
        }

        var revocation = await Body(http, $"/admin/keys/{issued.Id}/revoke", post: true);
        revocation.Should().NotContain(issued.Key).And.NotContain(hash);
    }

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

    /// <summary>Issues a key and insists it worked, so a test's setup cannot fail silently.</summary>
    internal static async Task<Issued> Issue(HttpClient http, string note)
    {
        var reply = await http.PostAsJsonAsync(
            "/admin/keys", new { note }, TestContext.Current.CancellationToken);
        reply.StatusCode.Should().Be(HttpStatusCode.Created, "the issuance is this test's setup");

        return await Read<Issued>(reply);
    }

    internal static async Task<T> Get<T>(HttpClient http, string route)
    {
        var reply = await http.GetAsync(route, TestContext.Current.CancellationToken);
        reply.StatusCode.Should().Be(HttpStatusCode.OK, $"{route} must answer");

        return await Read<T>(reply);
    }

    private static async Task<T> Post<T>(HttpClient http, string route)
    {
        var reply = await http.PostAsync(route, content: null, TestContext.Current.CancellationToken);
        reply.StatusCode.Should().Be(HttpStatusCode.OK, $"{route} must answer");

        return await Read<T>(reply);
    }

    private static async Task<string> Body(HttpClient http, string route, bool post = false)
    {
        var reply = post
            ? await http.PostAsync(route, content: null, TestContext.Current.CancellationToken)
            : await http.GetAsync(route, TestContext.Current.CancellationToken);

        return await reply.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<T> Read<T>(HttpResponseMessage reply) =>
        (await reply.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken))!;

    /// <summary>The shapes as a READER of this API sees them, never the server's own wire types.</summary>
    internal sealed record Issued(string Id, string Key, string Note, string CreatedUtc);

    internal sealed record Revocation(string Id, string RevokedUtc, bool Changed);

    internal sealed record AuditListed(long Id, string AdminId, string Action, string Target, string AtUtc);

    internal sealed record AuditPage(IReadOnlyList<AuditListed> Items, int Limit, string? NextBefore);
}
