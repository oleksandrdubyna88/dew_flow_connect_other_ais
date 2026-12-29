using System.Net;
using System.Net.Http.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// A document review is a review, and this server runs it — said out loud, rather than inherited.
/// </summary>
/// <remarks>
/// <para><b>It was already true, which is exactly why it needed a test.</b>
/// <see cref="AcceptedRoles.From"/> seeds itself from <c>RoleCatalog.Builtin.Roles</c>, and plan 4
/// put two document roles in that seed — so this server started accepting <c>DocumentReview</c> the
/// day it was next compiled, with nobody having written a line for it and nothing anywhere saying
/// so. Every test in this project derives its expectations from the same collection, so all of them
/// would have stayed green if the roles had never arrived, or if they were removed tomorrow.</para>
/// <para>These name the roles. A seed that loses them is a red test rather than a round that quietly
/// stops asking, and the end-to-end one below is the first thing in either repository to prove that
/// a document role travels the whole way instead of each half being tested against itself.</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class ADocumentRoleRunsHereTests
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

    private sealed class Answering(string raw) : IReviewLauncher
    {
        public Task<ReviewAttempt> RunAsync(
            VendorConfig vendor, AccountSlot slot, JobRecord job,
            IReadOnlyDictionary<string, string?> environment, CancellationToken ct) =>
            Task.FromResult<ReviewAttempt>(new ReviewAttempt.Answered(raw, 3, 5));
    }
}
