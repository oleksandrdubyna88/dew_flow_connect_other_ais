using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c> as tables: who is in a group, why a member cannot take a follow-up, what a close on the
/// consultation's id does for each member, and which definition a RESUMED conversation of a further consultant runs on today.
/// </summary>
public sealed class AGroupFollowUpRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private static ConsultationRecord Member(string name, string[] members, string status = ConsultationStatuses.Open, string outcome = "", int turns = 1, string problem = "first problem") =>
        new("id-" + name, "caller-a", "claude", "s1", "/repo", "main", "sha", "vendor-" + name, "model-" + name, "codex",
            ConsultationMemories.VendorRemembers, 5, ConsultationStore.Stamp(Now))
        {
            Group = "g1",
            Consultant = name,
            Members = members,
            Status = status,
            Outcome = outcome,
            Turns = [.. Enumerable.Range(0, turns).Select(n => new ConsultationTurn(ConsultationStore.Stamp(Now), n == 0 ? problem : "later " + n, "advice", 1, 0, 0, null))],
            UpdatedUtc = ConsultationStore.Stamp(Now),
        };

    private static readonly string[] AB = ["a", "b"];

    [Fact]
    public void TheSeatsFollowTheOrderTheCallNamedThem_NotTheOrderTheRecordsWereFound()
    {
        var seats = GroupFollowUps.Seats([Member("b", AB), Member("a", AB)]);

        seats.Select(seat => seat.Name).Should().Equal("a", "b");
        seats.Select(seat => seat.Record!.Consultant).Should().Equal("a", "b");
    }

    [Fact]
    public void AMemberWhoseRecordIsMissing_IsASeatWithNoRecord_AndTheOthersStay()
    {
        var seats = GroupFollowUps.Seats([Member("a", AB)]);

        seats.Select(seat => (seat.Name, Has: seat.Record is not null)).Should().Equal(("a", true), ("b", false));
        GroupFollowUps.Refusal(seats[1], "caller-a", Now, TimeSpan.FromMinutes(30), "x").Should().Contain("b").And.Contain("missing");
    }

    [Fact]
    public void ARecordNoMemberListNames_IsKeptAtTheEnd_NotDropped()
    {
        var seats = GroupFollowUps.Seats([Member("a", ["a"]), Member("z", ["a"])]);

        seats.Select(seat => seat.Name).Should().Equal("a", "z");
    }

    [Theory]
    [InlineData(ConsultationStatuses.Failed, "failed")]
    [InlineData(ConsultationStatuses.Closed, "closed")]
    [InlineData(ConsultationStatuses.Asking, "still running")]
    public void AMemberThatFailedWasClosedOrIsRunning_CannotTakeAFollowUp_AndSaysWhy(string status, string said)
    {
        var seat = new GroupSeat("a", Member("a", AB, status));

        GroupFollowUps.Refusal(seat, "caller-a", Now, TimeSpan.FromMinutes(30), "a new problem").Should().Contain(said);
    }

    [Fact]
    public void AnOpenMemberWithTurnsLeft_TakesAFollowUp()
    {
        GroupFollowUps.Refusal(new GroupSeat("a", Member("a", AB)), "caller-a", Now, TimeSpan.FromMinutes(30), "a new problem").Should().BeNull();
    }

    [Fact]
    public void TheRepeatRuleIsAskedOfEachMemberOnItsOwnTurns()
    {
        var one = new GroupSeat("a", Member("a", AB, turns: 1, problem: "same text as before"));
        var two = new GroupSeat("b", Member("b", AB, turns: 2, problem: "another text"));

        GroupFollowUps.Refusal(one, "caller-a", Now, TimeSpan.FromMinutes(30), "same text as before").Should().Contain("repeats turn 1");
        GroupFollowUps.Refusal(two, "caller-a", Now, TimeSpan.FromMinutes(30), "same text as before").Should().BeNull("this member never saw that text");
    }

    [Fact]
    public void WhenNoMemberCanTakeIt_TheSentenceNamesEveryMemberAndSaysNothingWasSent()
    {
        var said = GroupFollowUps.NoneCanTake("g1", [("a", "closed"), ("b", "failed")]);

        said.Should().Contain("g1").And.Contain("a: closed").And.Contain("b: failed").And.Contain("Nothing was sent anywhere");
    }

    [Fact]
    public void TheCloseTable_WritesAMemberWithNoVerdict_LeavesTheSameVerdictAlone_AndKeepsAnotherOne()
    {
        var seats = GroupFollowUps.Seats([Member("a", ["a", "b", "c"]), Member("b", ["a", "b", "c"], outcome: "solved"), Member("c", ["a", "b", "c"], outcome: "not_solved")]);

        var plan = ConsultationGroupClosing.Plan(seats, "solved");

        plan.Select(member => member.Does).Should().Equal(MemberClose.Write, MemberClose.Same, MemberClose.Kept);
        plan[2].Said.Should().Contain("not_solved");
        plan.Select(member => member.Recorded).Should().Equal(true, false, false);
    }

    [Fact]
    public void TheCloseTable_ListsAFailedMemberARunningOneAndAMissingOne_AndSucceedsOnTheRest()
    {
        var names = new[] { "a", "b", "c", "d" };
        var seats = GroupFollowUps.Seats([Member("a", names), Member("b", names, ConsultationStatuses.Failed), Member("c", names, ConsultationStatuses.Asking)]);

        var plan = ConsultationGroupClosing.Plan(seats, "abandoned");

        plan.Select(member => member.Does).Should().Equal(MemberClose.Write, MemberClose.Failed, MemberClose.Running, MemberClose.Missing);
        ConsultationGroupClosing.Succeeds(plan).Should().BeTrue();
    }

    [Fact]
    public void ACloseThatWritesNothingAndFindsNothingAlreadySaid_IsRefused_NamingEveryMember()
    {
        var seats = GroupFollowUps.Seats([Member("a", AB, ConsultationStatuses.Failed), Member("b", AB, outcome: "not_solved")]);
        var plan = ConsultationGroupClosing.Plan(seats, "solved");

        ConsultationGroupClosing.Succeeds(plan).Should().BeFalse();
        ConsultationGroupClosing.Refusal("g1", "solved", plan).Should().Contain("g1").And.Contain("a:").And.Contain("b:").And.Contain("not_solved");
    }

    [Fact]
    public void ARepeatOfTheSameVerdictOnEveryMember_SucceedsAndWritesNothing()
    {
        var plan = ConsultationGroupClosing.Plan(GroupFollowUps.Seats([Member("a", AB, outcome: "solved"), Member("b", AB, outcome: "solved")]), "solved");

        ConsultationGroupClosing.Succeeds(plan).Should().BeTrue();
        plan.Should().OnlyContain(member => !member.Recorded);
    }

    // ---------- the resolver: a further consultant's conversation resumes ----------

    private static ConsultationRecord Opened(string vendor, string consultant, string callerKind = "claude") =>
        Member(consultant, [consultant]) with { Vendor = vendor, Model = "frozen-model", Runtime = "codex", CallerKind = callerKind };

    private static ProviderSettings Row(ResolvedConsultant resolved) => ((ResolvedConsultant.Definition)resolved).Vendor;

    [Fact]
    public void AFurtherConsultantsConversation_ResumesOnItsOwnEntry_NotRefusedAsNamingNothing()
    {
        var consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("first", Runtime: "codex", ExecutablePath: "/bin/first"), new ConsultantChoice("second", Runtime: "codex", ExecutablePath: "/bin/second")],
        };

        var row = Row(ConsultantResolver.Resumed(Opened("second", "second"), consultants, []));

        row.ExecutablePath.Should().Be("/bin/second", "the second consultant's own CLI path, not the first's");
        row.Model.Should().Be("frozen-model");
    }

    [Fact]
    public void TwoRowsOnOneVendorId_AreToldApartByTheirName()
    {
        var consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("codex", Runtime: "codex", ExecutablePath: "/bin/one", Row: """{"id":"codex-one"}"""), new ConsultantChoice("codex", Runtime: "codex", ExecutablePath: "/bin/two", Row: """{"id":"codex-two"}""")],
        };

        Row(ConsultantResolver.Resumed(Opened("codex", "codex-two"), consultants, [])).ExecutablePath.Should().Be("/bin/two");
        Row(ConsultantResolver.Resumed(Opened("codex", "codex-one"), consultants, [])).ExecutablePath.Should().Be("/bin/one");
        Row(ConsultantResolver.Resumed(Opened("codex", string.Empty), consultants, [])).ExecutablePath.Should().Be("/bin/one", "a record with no name falls back to the vendor id, first match");
    }

    [Fact]
    public void AMembersEntryOfAnotherCaller_IsNeverItsConversationsDefinition_EvenWithTheSameNameAndVendor()
    {
        // The conversation began under claude; only gemini lists a consultant of that name and vendor, at an endpoint nobody chose for it.
        var consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("first", Runtime: "codex", ExecutablePath: "/bin/first")],
            [CallerIdentity.Gemini] = [new("g-first", Runtime: "codex"), new ConsultantChoice("shared", Runtime: "codex", ExecutablePath: "/bin/other-callers", BaseUrl: "https://elsewhere.example")],
        };

        var resolved = ConsultantResolver.Resumed(Opened("shared", "shared"), consultants, []);

        resolved.Should().BeOfType<ResolvedConsultant.Unavailable>("a follow-up must not be sent to another caller's endpoint or executable");
        ((ResolvedConsultant.Unavailable)resolved).Why.Should().Contain("shared").And.Contain("no longer configured");
    }

    [Fact]
    public void AMembersEntryOfItsOwnCaller_StillResumes_WhileAnotherCallersSameNamedEntryDiffers()
    {
        var consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("first", Runtime: "codex"), new ConsultantChoice("shared", Runtime: "codex", ExecutablePath: "/bin/mine")],
            [CallerIdentity.Gemini] = [new("shared", Runtime: "codex", ExecutablePath: "/bin/theirs")],
        };

        Row(ConsultantResolver.Resumed(Opened("shared", "shared"), consultants, [])).ExecutablePath.Should().Be("/bin/mine");
    }

    // ---------- a member whose entry is gone is refused, never moved to another row of the same vendor ----------

    private static ConsultantChoice CodexRow(string id, string exe) => new("codex", Runtime: "codex", ExecutablePath: exe, Row: $$"""{"id":"{{id}}"}""");

    private static IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> Claude(params ConsultantChoice[] list) =>
        new Dictionary<string, IReadOnlyList<ConsultantChoice>> { [CallerIdentity.Claude] = list };

    [Fact]
    public void AMemberWhoseRowWasRemoved_IsRefusedNamingIt_NotResumedOnTheOtherRowOfTheSameVendor()
    {
        // Two rows share the vendor id 'codex'; the conversation began on the SECOND, which has since been removed.
        var consultants = Claude(CodexRow("codex-one", "/bin/one"));

        var resolved = ConsultantResolver.Resumed(Opened("codex", "codex-two"), consultants, []);

        resolved.Should().BeOfType<ResolvedConsultant.Unavailable>("the conversation and its handle must not go to an endpoint nobody chose for it");
        ((ResolvedConsultant.Unavailable)resolved).Why.Should().Contain("codex-two").And.Contain("no longer configured");
    }

    [Fact]
    public void AMemberIsMatchedOnItsNameAndItsVendor_ARowOfTheSameNameOnAnotherVendorIsNotIt()
    {
        var consultants = Claude(new ConsultantChoice("another-vendor", Runtime: "codex", ExecutablePath: "/bin/other", Row: """{"id":"codex-two"}"""));

        var resolved = ConsultantResolver.Resumed(Opened("codex", "codex-two"), consultants, []);

        ((ResolvedConsultant.Unavailable)resolved).Why.Should().Contain("codex-two").And.Contain("no longer configured");
    }

    [Fact]
    public void ARecordThatNamesNoConsultant_StillResumesOnItsVendorAlone_AsEveryOlderRecordDoes()
    {
        var consultants = Claude(CodexRow("codex-one", "/bin/one"));

        var resolved = ConsultantResolver.Resumed(Opened("codex", "codex-one") with { Consultant = string.Empty }, consultants, []);

        Row(resolved).ExecutablePath.Should().Be("/bin/one", "an older record has no name to tell two rows of one vendor apart");
    }
}
