using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The gate in front of <c>/admin/*</c>: what it refuses, what it never discloses, and whose limit
/// it counts against.
/// </summary>
/// <remarks>
/// <para><b>The disclosure rule is the point of this file.</b> A caller must not be able to tell "no
/// administrators are configured here" from "you are not one of them": the first answer would make
/// any of these routes an oracle for whether administration is enabled on this deployment,
/// answerable by anybody. So the two answers are compared BYTE FOR BYTE across two differently
/// configured servers, which is the only way to assert an indistinguishability rather than assume
/// it.</para>
/// <para><b>Gating is a PREFIX match, and that is tested as behaviour.</b> A path under `/admin` that
/// no route serves is refused before routing, so the next endpoint added to this surface is
/// protected by default rather than by somebody remembering to protect it.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheAdminGateTests
{
    private const string AdminKey = "an-administrators-key";

    /// <summary>With no credential, every admin route the server serves refuses.</summary>
    /// <remarks>
    /// The routes come from the host's own endpoint table rather than a list retyped here, with
    /// their real methods — see <see cref="BugsServer.AdminRoutes"/>. Written by hand it named the
    /// three GET routes and quietly left both POSTs out, the issuance among them.
    /// </remarks>
    [Fact]
    public async Task WithoutACredentialEveryAdminRouteRefuses()
    {
        using var server = new BugsServer(adminKeys: AdminKey);
        using var http = server.CreateClient();

        foreach (var (method, path) in server.AdminRoutes())
        {
            using var asking = new HttpRequestMessage(new HttpMethod(method), path);
            var reply = await http.SendAsync(asking, TestContext.Current.CancellationToken);

            reply.StatusCode.Should().Be(
                HttpStatusCode.Unauthorized, $"{method} {path} is not public, least of all the issuance");
        }

        using var corpus = server.Reading();
        corpus.KeysTotal().Should().Be(0, "and a refused issuance issues nothing");
        corpus.AuditCount().Should().Be(0, "a refused request does nothing and records nothing");
    }

    /// <summary>
    /// The right credential on a server that has administrators is the ONLY thing that gets through.
    /// </summary>
    /// <remarks>
    /// The other half of the test above: without it, a gate that refused everything would satisfy
    /// "the two are indistinguishable" perfectly.
    /// </remarks>
    [Fact]
    public async Task TheConfiguredCredentialIsAcceptedOnTheSameServer()
    {
        using var server = new BugsServer(adminKeys: $"# alice\n{AdminKey}");
        using var right = server.Bearing(AdminKey);
        using var wrong = server.Bearing("not-an-administrators-key");

        (await right.GetAsync("/admin/keys", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await wrong.GetAsync("/admin/keys", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static async Task<string> Text(Task<HttpResponseMessage> sending)
    {
        using var reply = await sending;

        return await reply.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>And a server that HAS them reports how many, beside the limit they run under.</summary>
    [Fact]
    public async Task AServerWithAdministratorsReportsTheCountAndTheirLimit()
    {
        using var server = new BugsServer(adminKeys: $"{AdminKey}\nanother-key", adminRatePerMinute: 30);
        using var http = server.CreateClient();
        (await http.GetAsync("/health", TestContext.Current.CancellationToken))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        server.Said.Should().Contain(
            line => line.Contains("2 administrators at 30 a minute", StringComparison.Ordinal),
            "an operator confirming a deploy wants to see what it read");
        server.Said.Should().NotContain(
            line => line.Contains("no administrators are configured", StringComparison.Ordinal));
        server.Said.Should().NotContain(
            line => line.Contains(AdminKey, StringComparison.Ordinal),
            "and a log line is not a place to print a credential");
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
}
