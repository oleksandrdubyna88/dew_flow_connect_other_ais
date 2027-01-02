using System.Text.Json;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3 of the "cons asks several consultants" plan (D4 to D7, D10): a caller with several consultants gets them all asked in ONE
/// <c>cons</c> call, in parallel, and the reply has a status and a row per consultant.
/// </summary>
/// <remarks>
/// The whole flow through the real service and the fake CLI standing in for codex, each consultant on its own model name. A caller with ONE
/// consultant gets today's reply, which every other scenario of this suite already holds byte for byte.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AGroupOfConsultantsIsAskedAtOnceTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";

    [Fact]
    public async Task TwoConsultantsAnswer_AndTheReplyHasAFenceAndARowForEach_InTheConfiguredOrder()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A: count the separator."), ["codex-b"] = new("Advice from B: print the field count.") });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"));

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("complete");
        Names(reply).Should().Equal("codex-a", "codex-b");
        Statuses(reply).Should().OnlyContain(s => s == "answered");
        var advice = Advise(reply);
        advice.Should().Contain("Advice from A").And.Contain("Advice from B");
        advice.IndexOf("Advice from A", StringComparison.Ordinal).Should().BeLessThan(advice.IndexOf("Advice from B", StringComparison.Ordinal), "the fences come in configured order");
        advice.Should().Contain("vendor=\"codex-a\"").And.Contain("model=\"m-codex-a\"").And.Contain("vendor=\"codex-b\"").And.Contain("model=\"m-codex-b\"");
        advice.Split("<consultant_advice ").Length.Should().Be(3, "two fences, each its own");
        reply.GetProperty("turnIndex").GetInt32().Should().Be(1);
        reply.GetProperty("maxTurns").GetInt32().Should().Be(5);
        reply.TryGetProperty("alert", out _).Should().BeFalse("nothing changed in the tree");
    }

    [Fact]
    public async Task ARefundableFailureThenASiblingsAnswer_DoesNotGiveTheCallBack()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("never said") { Exit = 1 }, ["codex-b"] = new("Advice from B.") { SleepMs = 1_500 } });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), callsPerSession: 1);

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("partial");
        Statuses(reply).Should().Equal("failed", "answered");
        Refusal(await Consult(service, Problem)).Should().Contain("cap", "the failed member's give-back is the group's to decide, and a sibling answered");
    }

    [Fact]
    public async Task TwoRowsOnOneRuntimeAtOnce_NeitherOverwritesTheOthersFiles()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice written by A.") { SleepMs = 300 }, ["codex-b"] = new("Advice written by B.") { SleepMs = 1500 } });
        var gates = new Gates(this);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var reply = await Consult(service, Problem);

        NoError(reply);
        var outputs = gates.Launches.Select(argv => argv[Array.IndexOf(argv, "-o") + 1]).ToList();
        outputs.Should().HaveCount(2).And.OnlyHaveUniqueItems("every launch writes its own file");
        // The second answers a second later: the first answer is not the end of the call.
        RecordsOf(reply.GetProperty("consultationId").GetString()!).Select(r => r.Turns.Single().Advice)
            .Should().Equal("Advice written by A.", "Advice written by B.");
    }
}
