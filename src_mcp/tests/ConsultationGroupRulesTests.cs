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

    public static TheoryData<double?[], double?> Costs => new()
    {
        { [0.5, null, 0.25], 0.75 },
        { [0.5, 0.25], 0.75 },
        { [null, null], null },
        { [0.0], 0.0 },
        { [null, 0.0], 0.0 },
        { [], null },
    };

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
}
