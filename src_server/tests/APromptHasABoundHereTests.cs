using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The prompt is bounded HERE, by this server, and not only by whoever sent it.
/// </summary>
/// <remarks>
/// <para><see cref="AcceptedRoles"/> already says the rule this exists to keep: <i>"the client applies
/// the same rules so it never offers an id this server would refuse, but a client is not a boundary —
/// anything reaching the endpoints is checked here."</i> The role was checked that way and the prompt
/// was not: <c>Refusal</c> asked whether it was empty and nothing else, so the only thing standing
/// between this box and a 30 MB body was nginx — which refuses with an HTML page the shim reads as an
/// unparseable vendor failure. A wall, on the one endpoint whose whole design is that a refusal
/// explains itself.</para>
/// <para><b>Two limits, because they answer different questions.</b> Kestrel's
/// <c>MaxRequestBodySize</c> refuses an oversized body WITHOUT READING IT, which is what protects a
/// 1.5 GB box from a payload it was never going to accept; <c>Refusal</c> measures the prompt and
/// produces the sentence a person can act on. A single check after deserialization would have
/// buffered the whole thing first, which is a bound that protects nothing. (Two reviewers,
/// independently, on plan 5's plan round.)</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class APromptHasABoundHereTests
{
    private const string Vendors = """
        [{ "id": "codex", "runtime": "codex", "models": ["gpt-5.6-luna"], "slots": ["a"] }]
        """;

    private static TeamServer WithVendors()
    {
        var server = new TeamServer();
        File.WriteAllText(Path.Combine(server.DataDir, "vendors.json"), Vendors);

        return server;
    }

    /// <summary>Up from the test binary until the folder holding `deploy/` is found.</summary>
    private static string RepoRoot()
    {
        var at = AppContext.BaseDirectory;
        while (at is { Length: > 0 } && !Directory.Exists(Path.Combine(at, "deploy")))
        {
            at = Path.GetDirectoryName(at);
        }

        return at ?? AppContext.BaseDirectory;
    }
}
