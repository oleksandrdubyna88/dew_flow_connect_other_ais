using System.Text.Json;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D8, D9, D10): the consultation's id — the group's — follows up and closes EVERY member
/// that can still take it; a member's own id still acts on that one alone, the SECOND consultant included.
/// </summary>
/// <remarks>The whole flow through the real service and the fake CLI, each consultant on its own model name (<see cref="ConsultGroupScenarioBase"/>).</remarks>
[Collection("fakecli-env")]
public sealed class AGroupIsFollowedUpAndClosedTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";
    private const string Verified = "I printed the field count and it is 3: the separator is counted as a field.";

    private static readonly Dictionary<string, Says> Both = new()
    {
        ["codex-a"] = new("Advice from A."),
        ["codex-b"] = new("Advice from B."),
    };

    /// <summary>The first call of a caller whose consultants are a and b: its reply, and the service that made it.</summary>
    private async Task<(PanelService Service, JsonElement First, string Group)> OpenedAsync(int callsPerSession = 10)
    {
        Script(Both);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), callsPerSession: callsPerSession);
        var first = await Consult(service, Problem);
        NoError(first);

        return (service, first, first.GetProperty("consultationId").GetString()!);
    }

    private static string IdOf(JsonElement reply, string name) => Row(reply, name).GetProperty("id").GetString()!;

    [Fact]
    public async Task AFollowUpOnTheConsultationsId_IsSentToEveryMember_EachInItsOwnFence_AndCountsOneCall()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();

        var second = await Consult(service, Verified, id: group);

        NoError(second);
        second.GetProperty("consultationId").GetString().Should().Be(group);
        second.GetProperty("status").GetString().Should().Be("complete");
        Names(second).Should().Equal("codex-a", "codex-b");
        Statuses(second).Should().OnlyContain(s => s == "answered");
        second.GetProperty("turnIndex").GetInt32().Should().Be(2);
        Row(second, "codex-a").GetProperty("turn").GetInt32().Should().Be(2);
        IdOf(second, "codex-a").Should().Be(IdOf(first, "codex-a"), "a member keeps its own id");
        IdOf(second, "codex-b").Should().Be(IdOf(first, "codex-b"));
        Advise(second).Split("<consultant_advice ").Length.Should().Be(3, "two fences, each its own");
        Advise(second).Should().Contain("turn=\"2/5\"").And.Contain("vendor=\"codex-a\"").And.Contain("vendor=\"codex-b\"");
        RecordsOf(group).Should().OnlyContain(r => r.Turns.Count == 2 && r.Status == ConsultationStatuses.Open);
        UsedAfterOneMoreTake(_data, CallerId).Should().Be(3, "the first call and the follow-up took one each, whatever the number of consultants; this probe is the third");
    }

    [Fact]
    public async Task AFollowUpOnTheSecondConsultantsOwnId_ContinuesThatOneAlone_AsToday()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        var bId = IdOf(first, "codex-b");

        var second = await Consult(service, Verified, id: bId);

        NoError(second);
        second.TryGetProperty("status", out _).Should().BeFalse("a follow-up on one consultant's own id is today's single reply");
        second.GetProperty("consultationId").GetString().Should().Be(bId);
        second.GetProperty("turnIndex").GetInt32().Should().Be(2);
        Advise(second).Should().Contain("vendor=\"codex-b\"").And.NotContain("codex-a");
        RecordsOf(group).Select(r => r.Turns.Count).Should().Equal([1, 2], "only the second consultant took the turn");
    }

    [Fact]
    public async Task AMemberThatWasClosedInBetween_IsSkippedWithItsReason_AndTheOthersAnswer()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        NoError(await Close(service, IdOf(first, "codex-b"), "solved"));
        var gates = new Gates(this);
        service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var second = await Consult(service, Verified, id: group);

        NoError(second);
        second.GetProperty("status").GetString().Should().Be("complete", "a skipped member was not asked in this call");
        Statuses(second).Should().Equal("answered", "skipped");
        Row(second, "codex-b").GetProperty("reason").GetString().Should().Contain("closed");
        Row(second, "codex-b").GetProperty("id").GetString().Should().Be(IdOf(first, "codex-b"));
        Advise(second).Should().Contain("vendor=\"codex-a\"").And.NotContain("codex-b");
        gates.Launches.Should().ContainSingle("only the member that could answer was launched");
    }

    [Fact]
    public async Task ARepeatedProblem_IsRefusedPerMember_NotForTheWholeGroup()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        NoError(await Consult(service, Verified, id: IdOf(first, "codex-b")));

        var third = await Consult(service, Verified, id: group);

        NoError(third);
        Statuses(third).Should().Equal("answered", "skipped");
        Row(third, "codex-b").GetProperty("reason").GetString().Should().Contain("repeats turn 2");
        Row(third, "codex-a").GetProperty("turn").GetInt32().Should().Be(2, "the first consultant never saw that text");
    }

    [Fact]
    public async Task WhenNoMemberCanTakeTheFollowUp_ItIsAnError_AndNothingIsCounted()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, _, group) = await OpenedAsync();

        var again = await Consult(service, Problem, id: group);

        Refusal(again).Should().Contain("codex-a").And.Contain("codex-b").And.Contain("repeats turn 1");
        UsedAfterOneMoreTake(_data, CallerId).Should().Be(2, "the refused follow-up counted nothing: the first call and this probe");
        RecordsOf(group).Should().OnlyContain(r => r.Turns.Count == 1);
    }

    [Fact]
    public async Task ACloseOnTheConsultationsId_RecordsTheOutcomeOnEveryMember()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();

        var closed = await Close(service, group, "solved", "the separator was it");

        NoError(closed);
        closed.GetProperty("id").GetString().Should().Be(group);
        closed.GetProperty("outcome").GetString().Should().Be("solved");
        closed.GetProperty("recorded").GetBoolean().Should().BeTrue();
        var rows = closed.GetProperty("consultants").EnumerateArray().ToList();
        rows.Select(r => r.GetProperty("consultant").GetString()).Should().Equal("codex-a", "codex-b");
        rows.Select(r => r.GetProperty("id").GetString()).Should().Equal(IdOf(first, "codex-a"), IdOf(first, "codex-b"));
        rows.Should().OnlyContain(r => r.GetProperty("recorded").GetBoolean());
        RecordsOf(group).Should().OnlyContain(r => r.Outcome == "solved" && r.Status == ConsultationStatuses.Closed);
    }

    [Fact]
    public async Task ThePersonsDoor_TakesEitherId_ThroughTheSameMethod()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();

        var one = JsonDocument.Parse(await service.CloseConsultByHandAsync(_repo, IdOf(first, "codex-b"), "abandoned", string.Empty, TestContext.Current.CancellationToken)).RootElement;
        var all = JsonDocument.Parse(await service.CloseConsultByHandAsync(_repo, group, "abandoned", "by hand", TestContext.Current.CancellationToken)).RootElement;

        NoError(one);
        NoError(all);
        all.GetProperty("consultants").GetArrayLength().Should().Be(2);
        RecordsOf(group).Should().OnlyContain(r => r.Outcome == "abandoned" && r.OutcomeBy == "person");
    }

    [Fact]
    public async Task ACloseOnOneMembersOwnId_ClosesThatOneAlone_TheSecondConsultantIncluded()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();

        var closed = await Close(service, IdOf(first, "codex-b"), "not_solved");

        NoError(closed);
        closed.TryGetProperty("consultants", out _).Should().BeFalse("a close on a member's own id answers as today");
        RecordsOf(group).Select(r => r.Outcome).Should().Equal(["", "not_solved"]);
    }

    [Fact]
    public async Task CloseOneThenEveryone_KeepsTheFirstVerdict_SaysSo_AndRecordsTheRest()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        NoError(await Close(service, IdOf(first, "codex-b"), "solved"));

        var closed = await Close(service, group, "not_solved");

        NoError(closed);
        closed.GetProperty("recorded").GetBoolean().Should().BeTrue("the first consultant's verdict was written now");
        var rows = closed.GetProperty("consultants").EnumerateArray().ToDictionary(r => r.GetProperty("consultant").GetString()!);
        rows["codex-a"].GetProperty("recorded").GetBoolean().Should().BeTrue();
        rows["codex-b"].GetProperty("recorded").GetBoolean().Should().BeFalse();
        rows["codex-b"].GetProperty("said").GetString().Should().Contain("solved", "the verdict it already carries is named");
        RecordsOf(group).Select(r => r.Outcome).Should().Equal("not_solved", "solved");
    }

    [Fact]
    public async Task ARepeatOfTheSameGroupClose_WritesNothing_AndSucceeds()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, _, group) = await OpenedAsync();
        NoError(await Close(service, group, "solved"));
        var ended = RecordsOf(group).Select(r => r.EndedUtc).ToList();

        var again = await Close(service, group, "solved");

        NoError(again);
        again.GetProperty("recorded").GetBoolean().Should().BeFalse();
        RecordsOf(group).Select(r => r.EndedUtc).Should().Equal(ended);
    }

    [Fact]
    public async Task AFollowUpOnAShortSet_NamesTheMissingMember_AndActsOnTheOnesItFound()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        File.Delete(Path.Combine(_data, "consultations", IdOf(first, "codex-b") + ".json"));

        var second = await Consult(service, Verified, id: group);

        NoError(second);
        Names(second).Should().Equal("codex-a", "codex-b");
        Statuses(second).Should().Equal("answered", "skipped");
        Row(second, "codex-b").GetProperty("reason").GetString().Should().Contain("record").And.Contain("missing");
        Advise(second).Should().Contain("vendor=\"codex-a\"");
    }

    [Fact]
    public async Task ACloseOnAShortSet_NamesTheMissingMember_AndRecordsTheOnesItFound()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();
        File.Delete(Path.Combine(_data, "consultations", IdOf(first, "codex-b") + ".json"));

        var closed = await Close(service, group, "abandoned");

        NoError(closed);
        var rows = closed.GetProperty("consultants").EnumerateArray().ToDictionary(r => r.GetProperty("consultant").GetString()!);
        rows["codex-a"].GetProperty("recorded").GetBoolean().Should().BeTrue();
        rows["codex-b"].GetProperty("recorded").GetBoolean().Should().BeFalse();
        rows["codex-b"].GetProperty("said").GetString().Should().Contain("missing");
        RecordsOf(group).Should().ContainSingle().Which.Outcome.Should().Be("abandoned");
    }

    private static ConsultantChoice Entry(string id) => new("codex", Model: ModelOf(id), Runtime: "codex", ExecutablePath: FakeCliExe, Row: $$"""{"id":"{{id}}"}""");

    private static IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> Claude(params ConsultantChoice[] list) =>
        new Dictionary<string, IReadOnlyList<ConsultantChoice>> { [CallerIdentity.Claude] = list };

    [Fact]
    public async Task AMemberWhoseRowWasRemoved_IsSkippedByName_AndItsOwnIdIsRefused_NeitherIsServedByTheOtherRowOfTheSameVendor()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(Both);
        var first = await Consult(Service(providers: [], consultants: Claude(Entry("codex-a"), Entry("codex-b"))), Problem);
        NoError(first);
        var group = first.GetProperty("consultationId").GetString()!;
        var gates = new Gates(this);
        var afterwards = Service(providers: [], consultants: Claude(Entry("codex-a")), launcher: gates.Launcher);

        var whole = await Consult(afterwards, Verified, id: group);
        var alone = await Consult(afterwards, Verified, id: IdOf(first, "codex-b"));

        NoError(whole);
        Statuses(whole).Should().Equal("answered", "skipped");
        Row(whole, "codex-b").GetProperty("reason").GetString().Should().Contain("codex-b").And.Contain("no longer configured");
        Refusal(alone).Should().Contain("codex-b").And.Contain("no longer configured");
        gates.Launches.Should().ContainSingle("only the member whose row is still configured was launched — the other row of the same vendor never took the conversation");
    }

    [Fact]
    public async Task StatusListsTheConsultantAndTheGroupOfEachOpenConversation()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAsync();

        await service.OpenAsync(_repo, "main");
        var status = JsonDocument.Parse(await service.StatusAsync(_repo, "main")).RootElement;

        var listed = status.GetProperty("consultations").EnumerateArray().ToList();
        listed.Should().HaveCount(2);
        listed.Select(c => c.GetProperty("consultant").GetString()).Should().BeEquivalentTo("codex-a", "codex-b");
        listed.Should().OnlyContain(c => c.GetProperty("group").GetString() == group);
        listed.Select(c => c.GetProperty("id").GetString()).Should().BeEquivalentTo(IdOf(first, "codex-a"), IdOf(first, "codex-b"));
    }

    [Fact]
    public async Task StatusOfAConversationAskedAlone_HasNeitherMember()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(Both);
        var service = Service(providers: [], consultants: Consultants("codex-a"));
        NoError(await Consult(service, Problem));

        await service.OpenAsync(_repo, "main");
        var status = JsonDocument.Parse(await service.StatusAsync(_repo, "main")).RootElement;

        var listed = status.GetProperty("consultations").EnumerateArray().Single();
        listed.TryGetProperty("consultant", out _).Should().BeFalse("today's row, byte for byte");
        listed.TryGetProperty("group", out _).Should().BeFalse();
    }

    [Fact]
    public async Task AClose_StampsTheEndAndTheUpdateFromTheServicesClock_NotTheMachinesOwn()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (_, _, group) = await OpenedAsync();
        var pinned = new DateTimeOffset(2031, 5, 6, 7, 8, 9, TimeSpan.Zero);
        var closing = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), clock: new FixedClock(pinned));

        NoError(await Close(closing, group, "solved"));

        var stamp = ConsultationStore.Stamp(pinned.UtcDateTime);
        RecordsOf(group).Should().OnlyContain(r => r.EndedUtc == stamp && r.UpdatedUtc == stamp, "a close reads the clock the service was given");
    }
}
