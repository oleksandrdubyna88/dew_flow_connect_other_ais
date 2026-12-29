using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The code gate of 2026-12-10 on E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D7, D10): the call is counted before its setup — the head, the
/// snapshot, the shaped tree, the group index and every member's record — and a setup that fails must return the take once, leave no member <c>asking</c> and
/// answer an <c>{"error"}</c> naming the step. A cap of ONE makes a take that was kept visible: the next call is refused by the cap.
/// </summary>
/// <remarks>Real service, real git, the fake CLI. The faults are the two seams the production code has: the store's projection after a record's file is written
/// (a disk that fills up mid-group) and a launcher that refuses <c>git status</c> (a checkout that cannot be read).</remarks>
[Collection("fakecli-env")]
public sealed class ACallThatCannotBeSetUpLeavesNothingBehindTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";

    private static readonly Dictionary<string, Says> Both = new()
    {
        ["codex-a"] = new("Advice from A."),
        ["codex-b"] = new("Advice from B."),
    };

    /// <summary>A store whose projection fails once, after the first record's file is written — a data directory that stops being writable mid-group.</summary>
    private ConsultationStore StoreThatFailsAfterTheFirstRecord()
    {
        var writes = 0;

        return new ConsultationStore(_data, projected: _ =>
        {
            if (Interlocked.Increment(ref writes) == 1)
            {
                throw new IOException("the disk is full");
            }
        });
    }

    [Fact]
    public async Task ASetupThatFailsAfterTheFirstRecord_GivesTheCallBackOnce_LeavesNoMemberAsking_AndNamesWhatFailed()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(Both);
        var gates = new Gates(this);
        var failing = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), callsPerSession: 1, launcher: gates.Launcher, store: StoreThatFailsAfterTheFirstRecord());

        var failed = await Consult(failing, Problem);

        Refusal(failed).Should().Contain("could not be set up").And.Contain("the record of codex-a").And.Contain("the disk is full").And.Contain("not counted");
        gates.Launches.Should().BeEmpty("nothing was launched for a call that could not be set up");
        var records = new ConsultationStore(_data).All();
        records.Should().NotBeEmpty("the first record had been written").And.OnlyContain(record => record.Status == ConsultationStatuses.Failed, "no member of half a group stays asking");

        var next = await Consult(Service(providers: [], consultants: Consultants("codex-a", "codex-b"), callsPerSession: 1), Problem);

        NoError(next);
        next.GetProperty("status").GetString().Should().Be("complete", "the cap of one was not spent by the call that failed");
    }
}
