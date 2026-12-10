using System.Text.Json;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D4 to D7, D10): a caller with several consultants gets them all asked in ONE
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
    public async Task TheCountAndTheRecordsOfAGroupReadTheInjectedClock_NotTheMachinesOwn()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("Advice from B.") });
        var pinned = new DateTimeOffset(2020, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), clock: new FixedClock(pinned));

        var reply = await Consult(service, Problem);

        NoError(reply);
        RecordsOf(reply.GetProperty("consultationId").GetString()!).Should().OnlyContain(
            record => record.StartedUtc == ConsultationStore.Stamp(pinned.UtcDateTime), "the opening instant is the clock's");
        UsedAfterOneMoreTake(_data, CallerId).Should().Be(1, "the call was counted at the pinned 2020 instant, a window that is long over when this probe takes its call");
    }

    [Fact]
    public async Task TheRecordsOfOneCall_ShareTheGroup_AndEachNamesTheWholeGroup()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("Advice from B."), ["codex-c"] = new("Advice from C.") });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b", "codex-c"));

        var reply = await Consult(service, Problem);

        NoError(reply);
        var group = reply.GetProperty("consultationId").GetString()!;
        var records = RecordsOf(group);
        records.Select(r => r.Consultant).Should().Equal("codex-a", "codex-b", "codex-c");
        records.Should().OnlyContain(r => r.Members.SequenceEqual(new[] { "codex-a", "codex-b", "codex-c" }), "membership is on every record");
        records.Select(r => r.Id).Should().OnlyHaveUniqueItems().And.NotContain(group, "the group's id is the call's, each consultant has its own");
        records.Select(r => r.Id).Should().Equal(Names(reply).Select(n => Row(reply, n).GetProperty("id").GetString()!), "the reply's rows name the records");
        records.Should().OnlyContain(r => r.Status == ConsultationStatuses.Open && r.Turns.Count == 1);
    }

    [Fact]
    public async Task EveryMemberRecordIsWrittenBeforeTheFirstConsultantIsLaunched()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("A."), ["codex-b"] = new("B.") });
        var gates = new Gates(this, ModelOf("codex-a"), ModelOf("codex-b"));
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredAsync("codex-a");
        var records = new ConsultationStore(_data).All();

        records.Should().HaveCount(2, "both members were written under the lock before any consultant was launched");
        records.Select(r => r.Consultant).Should().BeEquivalentTo("codex-a", "codex-b");
        records.Should().OnlyContain(r => r.Members.Count == 2 && r.Group.Length > 0);
        gates.Release("codex-a");
        gates.Release("codex-b");
        NoError(await call);
    }

    [Fact]
    public async Task OneConsultantTimesOut_TheCallIsPartial_TheOthersAdviceIsKept_AndTheCallIsNotGivenBack()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("never said") { SleepMs = 20_000 } });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), callsPerSession: 1, reviewerTimeout: TimeSpan.FromSeconds(2));

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("partial");
        Statuses(reply).Should().Equal("answered", "timed_out");
        Advise(reply).Should().Contain("Advice from A").And.NotContain("never said");
        Row(reply, "codex-b").GetProperty("reason").GetString().Should().NotBeNullOrWhiteSpace();
        Row(reply, "codex-b").GetProperty("cure").GetString().Should().NotBeNullOrWhiteSpace();
        Row(reply, "codex-a").TryGetProperty("reason", out _).Should().BeFalse("an answered consultant has nothing to explain");
        var next = await Consult(service, Problem);
        Refusal(next).Should().Contain("cap", "a partial call stays spent");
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
    public async Task NobodyAnswered_AndEveryFailureGivesTheCallBack_TheCallIsGivenBackOnce()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("never said") { Exit = 1 }, ["codex-b"] = new("never said") { Exit = 1 }, ["codex-c"] = new("never said") { Exit = 1 } });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b", "codex-c"));
        new ConsultCallCounter(_data).TryTake(CallerId, 10, DateTime.UtcNow).Allowed.Should().BeTrue("an earlier call of the caller, so a second give-back would show");

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("failed");
        reply.TryGetProperty("advice", out _).Should().BeFalse("nobody advised");
        Statuses(reply).Should().OnlyContain(s => s == "failed");
        UsedAfterOneMoreTake(_data, CallerId).Should().Be(2, "one call was taken and handed back once: the earlier call and this probe remain");
    }

    [Fact]
    public async Task OneCallTakesOneFromTheCap_WhateverTheNumberOfConsultants()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("A."), ["codex-b"] = new("B."), ["codex-c"] = new("C.") });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b", "codex-c"));

        NoError(await Consult(service, Problem));

        UsedAfterOneMoreTake(_data, CallerId).Should().Be(2, "one call, three consultants: this probe is the second take");
    }

    [Fact]
    public async Task TwoRowsOnOneRuntimeAtOnce_NeitherOverwritesTheOthersFiles()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice written by A.") { SleepMs = 300 }, ["codex-b"] = new("Advice written by B.") { SleepMs = 300 } });
        var gates = new Gates(this);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var reply = await Consult(service, Problem);

        NoError(reply);
        var outputs = gates.Launches.Select(argv => argv[Array.IndexOf(argv, "-o") + 1]).ToList();
        outputs.Should().HaveCount(2).And.OnlyHaveUniqueItems("every launch writes its own file");
        RecordsOf(reply.GetProperty("consultationId").GetString()!).Select(r => r.Turns.Single().Advice)
            .Should().Equal("Advice written by A.", "Advice written by B.");
    }

    [Fact]
    public async Task AConsultantThatCannotBeAsked_IsRefusedByName_AndTheOthersAreAsked()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A.") });
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("codex-a", Model: ModelOf("codex-a"), Runtime: "codex", ExecutablePath: FakeCliExe), new ConsultantChoice("nobody", Runtime: "no-such-runtime")],
        };
        var service = Service(providers: [], consultants: map);

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.GetProperty("status").GetString().Should().Be("partial");
        Statuses(reply).Should().Equal("answered", "refused");
        Row(reply, "nobody").GetProperty("reason").GetString().Should().Contain("no-such-runtime");
        RecordsOf(reply.GetProperty("consultationId").GetString()!).Should().ContainSingle("a consultant that was never launched has no conversation");
    }

    [Fact]
    public async Task WhenNoConsultantCanBeAsked_TheCallIsRefusedBeforeAnythingIsCounted()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("nobody-one", Runtime: "no-such-runtime"), new ConsultantChoice("nobody-two", Runtime: "no-such-runtime")],
        };
        var service = Service(providers: [], consultants: map);

        var reply = await Consult(service, Problem);

        Refusal(reply).Should().Contain("nobody-one").And.Contain("nobody-two");
        new ConsultationStore(_data).All().Should().BeEmpty();
        UsedAfterOneMoreTake(_data, CallerId).Should().Be(1, "nothing was counted");
    }

    [Fact]
    public async Task OneConsultantConfigured_RepliesAsToday_WithNoStatusAndNoRows()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A.") });
        var service = Service(providers: [], consultants: Consultants("codex-a"));

        var reply = await Consult(service, Problem);

        NoError(reply);
        reply.EnumerateObject().Select(p => p.Name).Should().Equal("consultationId", "turnIndex", "maxTurns", "advice");
        new ConsultationStore(_data).All().Should().ContainSingle().Which.Group.Should().BeEmpty();
    }

    [Fact]
    public async Task AFollowUpOnTheFirstConsultantsOwnId_ContinuesThatOneAlone_AsToday()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("Advice from B.") });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"));
        var first = await Consult(service, Problem);
        var aId = Row(first, "codex-a").GetProperty("id").GetString()!;

        var second = await Consult(service, "I printed the field count and it is 3; the separator is counted as a field.", id: aId);

        NoError(second);
        second.TryGetProperty("status", out _).Should().BeFalse("a follow-up on one consultant's own id is today's single reply");
        second.GetProperty("consultationId").GetString().Should().Be(aId);
        second.GetProperty("turnIndex").GetInt32().Should().Be(2);
        Advise(second).Should().Contain("vendor=\"codex-a\"");
    }
}
