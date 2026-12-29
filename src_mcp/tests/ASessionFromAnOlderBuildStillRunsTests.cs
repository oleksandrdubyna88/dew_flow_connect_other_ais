using System.Text.Json;
using Xunit;
using CoaiMcp.Server;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// A session file written before a field existed still runs a round.
/// </summary>
/// <remarks>
/// <para>Reported 2026-09-06 as "coai mcp is dead": every `review_code` in every repository threw
/// <c>Value cannot be null. (Parameter 'first')</c> while `review_plan`, `status`, `resolve`, `open`
/// and `providers` all answered normally. The stack named
/// <c>Enumerable.Union</c> inside <c>RunStageAsync</c> — an extension method called on a null
/// receiver, which is `session.UsedPrompts` at the line that records which lenses a round spent.</para>
/// <para>The cause is data, not code: `UsedPrompts` arrived on 2026-09-01, and a session file
/// written before that has no such member. The property carries <c>= []</c>, and that initializer is
/// what nobody could rely on — so an old file loads with a null list and the NEXT round over that
/// session dies. New sessions were fine, which is why the plan stage looked healthy: it had just
/// created one.</para>
/// <para>Kept as a rule rather than a patch: a collection that came off disk is normalised where it
/// is declared, so no caller anywhere has to remember which build wrote the file it is reading.</para>
/// </remarks>
public sealed class ASessionFromAnOlderBuildStillRunsTests
{
    /// <summary>Exactly the shape found on disk: no `usedPrompts` member at all.</summary>
    private const string BeforeUsedPromptsExisted = """
        {
          "state": {
            "sessionId": "924f8ea0",
            "repoPath": "D:/rsd/dew_flow_connect_other_ais",
            "branch": "main",
            "stage": "CodeReview",
            "awaitingResolve": false
          },
          "rounds": [],
          "openedUtc": "2026-09-01T08:00:00Z",
          "pending": [],
          "planText": "SCOPE - something agreed at the plan stage"
        }
        """;

    [Fact]
    public void ASessionWrittenBeforeTheFieldExisted_HasAnEmptyListRatherThanNull()
    {
        var session = JsonSerializer.Deserialize(
            BeforeUsedPromptsExisted, ServerJsonContext.Default.PersistedSession);

        session.Should().NotBeNull();
        session!.UsedPrompts.Should().NotBeNull(
            "a null here killed every review_code in every repository on 2026-09-06");
        session.UsedPrompts.Should().BeEmpty();
    }
}
