using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S1 of <c>todo/PLAN_cons_asks_several_consultants.md</c>: the setting can already NAME several consultants for a caller,
/// but asking them at once is E1.S3 — so until then <c>cons</c> asks the FIRST, runs exactly one consultant, and says in the
/// reply which others were configured and not asked.
/// </summary>
/// <remarks>
/// The whole flow through the real service and the fake CLI standing in for codex. A caller with ONE consultant gets today's
/// reply, which every other scenario of this suite already holds byte for byte.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ASeveralConfiguredConsultantsAskOnlyTheFirstForNowTests : ConsultScenarioBase
{
    private static IReadOnlyDictionary<string, ConsultantChoice> Several(params string[] also) => new Dictionary<string, ConsultantChoice>
    {
        [CallerIdentity.Claude] = new("codex", Runtime: "codex", ExecutablePath: FakeCliExe)
        {
            Also = [.. also.Select(name => new ConsultantChoice(name, Runtime: "codex", ExecutablePath: FakeCliExe))],
        },
    };

    [Fact]
    public async Task TheFirstConsultantIsAsked_OnceAndOnly_AndTheReplySaysWhoWasNot()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var service = Service(providers: [], consultants: Several("antigravity-2", "vibe-1"));

        var reply = await Consult(service, "The parser returns 3 where 4 is expected, after two fix attempts.");

        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());
        Advise(reply).Should().Contain(Advice).And.Contain("vendor=\"codex\"");
        Advise(reply).Should().Contain("not asked: antigravity-2, vibe-1", "the reply names the consultants that were configured and left out");
        new ConsultationStore(_data).All().Should().ContainSingle("only one consultant may run until the fan-out is built")
            .Which.Vendor.Should().Be("codex");
    }

    [Fact]
    public async Task OneConsultant_SaysNothingAboutOthers()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var service = Service(providers: [], consultants: Several());

        var reply = await Consult(service, "The parser returns 3 where 4 is expected, after two fix attempts.");

        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());
        Advise(reply).Should().NotContain("not asked");
    }

    [Fact]
    public async Task AFollowUp_OnTheOneConversationThatWasAsked_SaysNothingAboutOthers()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var service = Service(providers: [], consultants: Several("antigravity-2"));
        var first = await Consult(service, "The parser returns 3 where 4 is expected, after two fix attempts.");
        Answer("0198f2c1-first", "Look at how the separator is counted, then print the field count for a two-field input.");

        var second = await Consult(service, "I printed the field count and it is 3; the separator is counted as a field.", id: first.GetProperty("consultationId").GetString()!);

        second.TryGetProperty("error", out _).Should().BeFalse(second.ToString());
        second.GetProperty("turnIndex").GetInt32().Should().Be(2);
        Advise(second).Should().NotContain("not asked", "the follow-up continues the one conversation that exists");
    }
}
