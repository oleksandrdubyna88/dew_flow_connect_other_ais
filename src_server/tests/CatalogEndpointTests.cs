using System.Net;
using System.Net.Http.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Core.Rounds;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

[Collection(ServerCollection.Name)]
public sealed class CatalogEndpointTests
{
    private const string Vendors = """
        [{ "id": "codex", "runtime": "codex", "models": ["gpt-5.6-luna"], "slots": ["a", "b"] }]
        """;

    /// <summary>
    /// The shipped roles a Team server RUNS: the plan and result stages. The feature stage's role
    /// stays on the machine that asked in this version (D10 of the feature-review plan), so the
    /// catalog must not advertise it — see <see cref="AcceptedRolesTests"/>.
    /// </summary>
    private static IEnumerable<string> ShippedHere =>
        RoleCatalog.Builtin.Roles.Where(r => r.Stage is RoleStages.Plan or RoleStages.Result).Select(r => r.Id);

    [Fact]
    public async Task TheCatalogNamesTheModelsTheOperatorAllowsAndCountsTheAccounts()
    {
        using var server = new TeamServer();
        File.WriteAllText(Path.Combine(server.DataDir, "vendors.json"), Vendors);

        var catalog = await server.ClientFor($"dev@{TeamServer.Domain}")
            .GetFromJsonAsync<CatalogDto>("/api/catalog");

        var vendor = catalog!.Vendors.Should().ContainSingle().Subject;
        vendor.Id.Should().Be("codex");
        vendor.Models.Should().ContainSingle().Which.Should().Be("gpt-5.6-luna");
        vendor.Slots.Total.Should().Be(2);
        // Nothing has ever been signed in on a throwaway data directory, so both accounts say so
        // rather than claiming to be ready — that is what tells the operator to run `login`.
        vendor.Slots.NeedsSignIn.Should().Be(2);
        vendor.Slots.Ready.Should().Be(0);
    }

    // ---------- story 3: the catalog says which roles this server will run ----------

    private static TeamServer WithRoles(IDictionary<string, string?>? config = null)
    {
        var server = new TeamServer(config);
        File.WriteAllText(Path.Combine(server.DataDir, "vendors.json"), Vendors);

        return server;
    }

    [Fact]
    public async Task WhatTheCatalogSAYSIsWhatTheGateACCEPTS()
    {
        // The failure this test exists for: a DTO property filled from somewhere other than the
        // instance the gates refuse with — or from nowhere, which is likelier — leaves a client
        // excluding a role this server runs perfectly well, with every other test still green.
        // So the two are compared against each other rather than against a literal.
        // (codex, plan 3's plan round.)
        using var server = WithRoles(new Dictionary<string, string?> { ["Coai:ExtraRoles"] = "Requirements,Brief" });
        var client = server.ClientFor($"dev@{TeamServer.Domain}");

        var catalog = await client.GetFromJsonAsync<CatalogDto>("/api/catalog");

        foreach (var role in catalog!.Roles)
        {
            var submitted = await client.PostAsJsonAsync(
                "/api/reviews",
                new ReviewRequestDto("codex", "gpt-5.6-luna", "review this", role, 60));

            submitted.StatusCode.Should().Be(HttpStatusCode.Accepted, role);
        }
    }

    [Fact]
    public async Task EveryRoleTheGateACCEPTSIsOneTheCatalogNAMES()
    {
        // The other direction, and the one the first version of this test missed: checking only that
        // every advertised role is accepted passes a catalog that UNDER-reports. Configure two and
        // list one, and a client silently stops offering a role this server runs perfectly well.
        // (codex and gemini, story 3's plan round.)
        using var server = WithRoles(new Dictionary<string, string?> { ["Coai:ExtraRoles"] = "Requirements,Brief" });
        var client = server.ClientFor($"dev@{TeamServer.Domain}");

        var catalog = await client.GetFromJsonAsync<CatalogDto>("/api/catalog");

        catalog!.Roles.Should().BeEquivalentTo(
            ShippedHere.Concat(["Requirements", "Brief"]),
            "the catalog is the whole accepted set, not a sample of it");
    }
}
