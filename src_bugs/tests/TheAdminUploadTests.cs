using System.Net;
using System.Net.Http.Json;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// An administrator may upload, down a path of its own that counts nothing.
/// </summary>
/// <remarks>
/// <para><b>Why a separate path and not <see cref="Corpus.Accept"/> with a different id.</b>
/// `Accept` re-checks that the key is in force INSIDE its transaction, against `api_keys` — and an
/// administrator is deliberately not a row there. So "an admin key may also upload", as the plan
/// first wrote it, was either a rejection, a silent weakening of that guard, or an uncounted write
/// through a guard that happened not to fire. All three reviewers refused to let it stand.</para>
/// <para><b>The re-check is not bypassed; it does not apply.</b> It guards a race a contributor key
/// really has — a `--revoke` one-shot committing between the gate and the write, in another process,
/// against the same file. An administrator's credentials are read once at startup and are immutable
/// for the process's lifetime, because rotation means editing the secret and redeploying, which
/// RESTARTS this server. There is no window for the set to change in.
/// <see cref="AccceptRefusesWhatAcceptAdminStores"/> is that difference as a test.</para>
/// <para><b>An administrator's uploads are invisible to the Users tab</b>, which is a real cost and
/// is asserted here rather than left to be discovered: there is no key row to count against, so
/// story 3's tab must say so out loud.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheAdminUploadTests
{
    private const string AdminKey = "an-administrators-key";

    /// <summary>An administrator may comment too, on the same route, and still counts against nobody.</summary>
    /// <remarks>
    /// The commented route shares one handler with the plain one and differs in a single flag, so
    /// the administrator's path through it is a branch nothing else here walks: it reaches
    /// <see cref="Corpus.AcceptAdmin"/> rather than <see cref="Corpus.Accept"/>, and a comment lost
    /// on that one path would be lost exactly where nobody is watching for it.
    /// </remarks>
    [Fact]
    public async Task AnAdministratorsCommentIsStoredAndStillCountsAgainstNoKey()
    {
        using var server = new BugsServer(adminKeys: AdminKey);
        using var http = server.Bearing(AdminKey);

        var reply = await http.PostAsJsonAsync(
            "/ingest/commented", OneCommentedPair, TestContext.Current.CancellationToken);

        reply.StatusCode.Should().Be(HttpStatusCode.OK);
        var db = Path.Combine(server.DataDir, "coai-bugs.db");
        TestSql.Scalar(db, "SELECT comment FROM quarantine").Should().Be("we hit this in the field");
        TestSql.Scalar(db, "SELECT COUNT(*) FROM api_keys").Should().Be(
            "0", "commenting is not a reason to invent a key row either");
    }

    /// <summary>The same pair as <see cref="OnePair"/>, with words an administrator typed.</summary>
    private static readonly object OneCommentedPair = new
    {
        items = new[]
        {
            new
            {
                language = "CSharp",
                skeletonBefore = "method_1(var_1) { }",
                skeletonAfter = "method_1(var_1) { lock (var_2) { } }",
                comment = "we hit this in the field",
            },
        },
    };

    /// <summary>A key that is nobody's is still nobody's, whichever store is asked.</summary>
    [Fact]
    public async Task AKeyThatIsNeitherAContributorNorAnAdministratorIsRefused()
    {
        using var server = new BugsServer(adminKeys: AdminKey);
        using var http = server.Bearing("neither-of-those-things");

        var reply = await http.PostAsJsonAsync("/ingest", OnePair, TestContext.Current.CancellationToken);

        reply.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        TestSql.Scalar(Path.Combine(server.DataDir, "coai-bugs.db"), "SELECT COUNT(*) FROM quarantine")
            .Should().Be("0");
    }

    private static object Pair(int at) => new
    {
        items = new[]
        {
            new
            {
                language = "CSharp",
                skeletonBefore = $"method_{at}(var_1) {{ }}",
                skeletonAfter = $"method_{at}(var_1) {{ lock (var_2) {{ }} }}",
            },
        },
    };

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

    private sealed record Answer(IReadOnlyList<Item> Items);

    private sealed record Item(string EntryId, string Took, string Why);
}
