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

    [Theory]
    [InlineData(ConsultationStatuses.Failed, "failed")]
    [InlineData(ConsultationStatuses.Closed, "closed")]
    [InlineData(ConsultationStatuses.Asking, "still running")]
    public void AMemberThatFailedWasClosedOrIsRunning_CannotTakeAFollowUp_AndSaysWhy(string status, string said)
    {
        var seat = new GroupSeat("a", Member("a", AB, status));

        GroupFollowUps.Refusal(seat, "caller-a", Now, TimeSpan.FromMinutes(30), "a new problem").Should().Contain(said);
    }

    // ---------- the resolver: a further consultant's conversation resumes ----------

    private static ConsultationRecord Opened(string vendor, string consultant, string callerKind = "claude") =>
        Member(consultant, [consultant]) with { Vendor = vendor, Model = "frozen-model", Runtime = "codex", CallerKind = callerKind };

    private static ProviderSettings Row(ResolvedConsultant resolved) => ((ResolvedConsultant.Definition)resolved).Vendor;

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
}
