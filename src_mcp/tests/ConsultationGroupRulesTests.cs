using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, T1: the pure rules of a call that asks several consultants — the status, the order
/// of the fences, the cost sum, the give-back — as tables, so the fan-out has only IO left in it.
/// </summary>
public sealed class ConsultationGroupRulesTests
{
    private static GroupMember Member(string name, string status, int turn = 1) => new(name, "id-" + name, "vendor-" + name, "model-" + name, status)
    {
        Turn = turn,
        Fence = status == ConsultantStatuses.Answered ? $"<fence of {name}>" : string.Empty,
    };

    private static GroupMember Answered(string name, int turn = 1, double? cost = null) => Member(name, ConsultantStatuses.Answered, turn) with { CostUsd = cost };

    private static GroupMember Failure(string name, bool givesBack, string status = ConsultantStatuses.Failed, double? cost = null) =>
        Member(name, status) with { GivesTheCallBack = givesBack, CostUsd = cost };

    public static TheoryData<string[], string> Statuses => new()
    {
        { [ConsultantStatuses.Answered, ConsultantStatuses.Answered], "complete" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.Answered, ConsultantStatuses.Answered], "complete" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.TimedOut], "partial" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.Withheld], "partial" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.Refused], "partial" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.Failed, ConsultantStatuses.Answered], "partial" },
        { [ConsultantStatuses.TimedOut, ConsultantStatuses.Failed], "failed" },
        { [ConsultantStatuses.Withheld, ConsultantStatuses.Withheld], "failed" },
        { [ConsultantStatuses.Refused], "failed" },
        { [ConsultantStatuses.Answered, ConsultantStatuses.Skipped], "complete" },
        { [ConsultantStatuses.Skipped, ConsultantStatuses.Skipped], "failed" },
        { [], "failed" },
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public void TheCallsStatus_IsCompleteWhenEveryoneAskedAnswered_PartialWhenSomeDid_FailedWhenNoneDid(string[] memberStatuses, string expected) =>
        ConsultationGroup.StatusOf([.. memberStatuses.Select((status, at) => Member("c" + at, status))]).Should().Be(expected);

    public static TheoryData<ConsultFailure, string> FailureStatuses => new()
    {
        { new ConsultFailure.TreeChanged("the tree changed"), "withheld" },
        { new ConsultFailure.Timeout(), "timed_out" },
        { new ConsultFailure.Deadline(TimeSpan.FromMinutes(5)), "timed_out" },
        { new ConsultFailure.VendorRefused("no copy to stand in", "cure"), "refused" },
        { new ConsultFailure.Exit(1, "boom"), "failed" },
        { new ConsultFailure.Empty("nothing"), "failed" },
        { new ConsultFailure.Quota("out of quota"), "failed" },
        { new ConsultFailure.CommandDenied(), "failed" },
        { new ConsultFailure.RecordFailed("disk full"), "failed" },
    };

    [Theory]
    [MemberData(nameof(FailureStatuses))]
    public void AConsultantsOwnStatus_NamesWhatEndedItsTurn(ConsultFailure failure, string expected) =>
        ConsultationGroup.StatusOf(failure).Should().Be(expected);

    [Fact]
    public void TheFencesComeInTheOrderTheMembersAreGiven_AndOnlyAnsweredOnesHaveOne()
    {
        var advice = ConsultationGroup.Advice([Answered("a"), Failure("b", givesBack: true), Answered("c")]);

        advice.Should().Be("<fence of a>\n\n<fence of c>");
        ConsultationGroup.Advice([Answered("c"), Answered("a")]).Should().Be("<fence of c>\n\n<fence of a>", "the configured order is the order handed in, never an alphabetical one");
        ConsultationGroup.Advice([Failure("a", givesBack: true)]).Should().BeEmpty("nobody's advice is kept");
        ConsultationGroup.Advice([]).Should().BeEmpty();
    }

    [Fact]
    public void TheTurnIndexIsTheHighestTurnAnswered_AndAFailedConsultantsTurnDoesNotCount()
    {
        ConsultationGroup.TurnIndex([Answered("a", turn: 1), Answered("b", turn: 3), Failure("c", givesBack: true) with { Turn = 5 }]).Should().Be(3);
        ConsultationGroup.TurnIndex([Failure("c", givesBack: true) with { Turn = 5 }]).Should().Be(0);
    }

    public static TheoryData<double?[], double?> Costs => new()
    {
        { [0.5, null, 0.25], 0.75 },
        { [0.5, 0.25], 0.75 },
        { [null, null], null },
        { [0.0], 0.0 },
        { [null, 0.0], 0.0 },
        { [], null },
    };

    [Theory]
    [MemberData(nameof(Costs))]
    public void TheCostIsTheSumOfTheKnownShares_AndNullWhenNoneIsKnown_NeverZero(double?[] shares, double? expected) =>
        ConsultationGroup.CostUsd([.. shares.Select((cost, at) => Answered("c" + at, cost: cost))]).Should().Be(expected);

    [Fact]
    public void AFailedConsultantsKnownShareIsInTheSumToo_BecauseItWasBilled() =>
        ConsultationGroup.CostUsd([Answered("a", cost: 0.5), Failure("b", givesBack: true, cost: 0.25)]).Should().Be(0.75);

    public static TheoryData<string, bool> Refunds => new()
    {
        { "nobody answered and every failure gives the call back", true },
        { "one answered", false },
        { "a withheld consultant is a failure that keeps the call", false },
        { "a refusal before the launch is not part of the question", true },
        { "nothing was launched", false },
    };

    [Theory]
    [MemberData(nameof(Refunds))]
    public void TheGroupGivesTheCallBackOnlyWhenNobodyAnsweredAndEveryLaunchedFailureGivesItBack(string situation, bool expected)
    {
        IReadOnlyList<GroupMember> members = situation switch
        {
            "nobody answered and every failure gives the call back" => [Failure("a", true), Failure("b", true, ConsultantStatuses.TimedOut)],
            "one answered" => [Failure("a", true), Answered("b")],
            "a withheld consultant is a failure that keeps the call" => [Failure("a", true), Failure("b", false, ConsultantStatuses.Withheld)],
            "a refusal before the launch is not part of the question" => [Failure("a", true), Failure("b", true) with { Launched = false, Status = ConsultantStatuses.Refused }],
            _ => [Failure("a", true) with { Launched = false }],
        };

        ConsultationGroup.GivesTheCallBack(members).Should().Be(expected, situation);
    }

    [Fact]
    public void TheReply_CarriesTodaysNamesAndTheNewOnes_AndLeavesWhatIsAbsentOut()
    {
        var reply = ConsultationGroup.Reply("group-1", 5, [Answered("a", cost: 0.5), Failure("b", true, ConsultantStatuses.TimedOut) with { Reason = "too slow", Cure = "ask less" }], string.Empty, string.Empty);

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(reply, ServerJsonContext.Default.ConsultGroupAnswer));
        var root = json.RootElement;
        root.EnumerateObject().Select(p => p.Name).Should().Equal("consultationId", "status", "turnIndex", "maxTurns", "advice", "consultants", "costUsd");
        root.GetProperty("status").GetString().Should().Be("partial");
        root.GetProperty("costUsd").GetDouble().Should().Be(0.5);
        var rows = root.GetProperty("consultants").EnumerateArray().ToList();
        rows[0].EnumerateObject().Select(p => p.Name).Should().Equal("consultant", "id", "vendor", "model", "status", "turn", "seconds");
        rows[1].GetProperty("reason").GetString().Should().Be("too slow");
        rows[1].GetProperty("cure").GetString().Should().Be("ask less");
    }

    [Fact]
    public void TheReplyOfACallWhereNothingWasKept_HasNoAdvice_NoCost_AndTheAlertOnce()
    {
        var reply = ConsultationGroup.Reply("group-1", 5, [Failure("a", false, ConsultantStatuses.Withheld), Failure("b", false, ConsultantStatuses.Withheld)], "the tree changed", "held in memory");

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(reply, ServerJsonContext.Default.ConsultGroupAnswer));
        var root = json.RootElement;
        root.GetProperty("status").GetString().Should().Be("failed");
        root.TryGetProperty("advice", out _).Should().BeFalse();
        root.TryGetProperty("costUsd", out _).Should().BeFalse("absent is not zero");
        root.GetProperty("alert").GetString().Should().Be("the tree changed");
        root.GetProperty("note").GetString().Should().Be("held in memory");
    }

    [Fact]
    public void AMemberThatWasNeverLaunched_HasNoIdInTheReply()
    {
        var reply = ConsultationGroup.Reply("g", 5, [Failure("a", true) with { Id = string.Empty, Launched = false, Status = ConsultantStatuses.Refused }], string.Empty, string.Empty);

        reply.Consultants.Single().Id.Should().BeNull();
    }
}
