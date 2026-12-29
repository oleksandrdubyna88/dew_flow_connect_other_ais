using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S6 of <c>todo/PLAN_the_plan_gate_reads_the_committed_plan_E1.md</c>: every completed PLAN round records what it
/// reviewed — where the text came from, the commit, the blob, the bytes and the id of the text sent — in its session file,
/// and <c>status</c> shows it. A round that reviewed no plan, or was written before the field, has none.
/// </summary>
/// <remarks>
/// The field is nullable and never normalised, as <c>Caller</c> is: absent means "not recorded", and an empty record would
/// say "recorded as nothing" — which a save on every progress tick would write over every old round.
/// </remarks>
[Collection("fakecli-env")]
public sealed class APlanRoundRecordsWhatItReviewedTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";
    private const string Plan = "# PLAN — recorded\n\n1. one\n2. two\n";

    private const string Scope = """
        # SCOPE

        The reviewer's own words must survive a failure. A reviewer that falls over is recorded with
        an outcome and nothing else, so the round summary says "unparseable" without the text that
        would not parse, and the same answer replayed by hand goes through cleanly.

        When it is done: the raw answer is kept beside the session, the refusal names the file, and
        a failed reviewer still reports what it consumed. Constraint: no new dependency.
        """;

    private SessionStore Store => new(_data, Defaults().Rounds.Catalog);

    private static PlanInput Committed(string path) => new(string.Empty, path, string.Empty);

    private async Task<string> Rev(string spec)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", spec], _repo));
        result.ExitCode.Should().Be(0, result.StdErr);

        return result.StdOut.Trim();
    }

    private RoundRecord RoundOf(string stage) =>
        Store.Load(_repo, Branch)!.Rounds.Single(r => r.Stage == stage);
}
