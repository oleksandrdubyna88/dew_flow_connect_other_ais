using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D13): a call that asks several consultants keeps each one's health under ITS OWN key —
/// <c>&lt;kind&gt;</c> for the caller's first consultant (today's files, unchanged) and <c>also-&lt;kind&gt;-&lt;name&gt;</c> for each further one — so a further
/// consultant's failure never marks the first one's row; and the preflight says <c>cons</c> is available when at least one consultant can be asked.
/// </summary>
[Collection("fakecli-env")]
public sealed class AHealthIsKeptPerConsultantTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";

    private string Health(string name) => Path.Combine(_data, "consultations", "health", name);

    private JsonElement Read(string name) => JsonDocument.Parse(File.ReadAllText(Health(name))).RootElement.Clone();

    [Fact]
    public async Task AFurtherConsultantsFailure_IsKeptUnderItsOwnKey_AndTheFirstOnesRowIsLeftAlone()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("never said") { Exit = 1 } });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"));

        NoError(await Consult(service, Problem));

        File.Exists(Health("also-claude-codex-b.failure.json")).Should().BeTrue("the further consultant's failure lives under its own key");
        Read("also-claude-codex-b.failure.json").GetProperty("vendor").GetString().Should().Be("codex-b");
        File.Exists(Health("claude.failure.json")).Should().BeFalse("the first consultant did not fail: its row must not show another consultant's failure");
        Read("claude.answer.json").GetProperty("vendor").GetString().Should().Be("codex-a", "today's file name, for the first consultant");
        File.Exists(Health("also-claude-codex-b.answer.json")).Should().BeFalse();
    }

    [Fact]
    public async Task AFurtherConsultantsAnswer_IsKeptUnderItsOwnKey()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("never said") { Exit = 1 }, ["codex-b"] = new("Advice from B.") });
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"));

        NoError(await Consult(service, Problem));

        Read("also-claude-codex-b.answer.json").GetProperty("vendor").GetString().Should().Be("codex-b");
        Read("claude.failure.json").GetProperty("vendor").GetString().Should().Be("codex-a");
        File.Exists(Health("claude.answer.json")).Should().BeFalse("the first consultant did not answer");
    }

    [Fact]
    public async Task TheSurveyFileIsRefreshedForTheConsultantThatAnswered_NotForTheFirstRow()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(new Dictionary<string, Says> { ["codex-a"] = new("Advice from A."), ["codex-b"] = new("Advice from B.") });
        Directory.CreateDirectory(Path.GetDirectoryName(Health("consultants.json"))!);
        File.WriteAllText(Health("consultants.json"), """
            { "consultants": [
              { "callerKind": "claude", "vendor": "codex-a", "model": "m-codex-a" },
              { "callerKind": "codex", "vendor": "claude", "model": "" },
              { "callerKind": "claude", "consultant": "codex-b", "vendor": "codex-b", "model": "m-codex-b" } ] }
            """);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"));
        var before = JsonNode.Parse(File.ReadAllText(Health("consultants.json")))!["consultants"]!.AsArray();
        before[2]!["lastAnswer"].Should().BeNull();

        NoError(await Consult(service, Problem));

        var rows = JsonNode.Parse(File.ReadAllText(Health("consultants.json")))!["consultants"]!.AsArray();
        ((string?)rows[0]!["lastAnswer"]?["vendor"]).Should().Be("codex-a", "the first row carries the first consultant's answer");
        ((string?)rows[2]!["lastAnswer"]?["vendor"]).Should().Be("codex-b", "the further row carries its own");
    }

    [Fact]
    public async Task ThePreflightSaysConsIsAvailable_WhenAtLeastOneConsultantCanBeAsked()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("nobody", Runtime: "no-such-runtime"), Choice("codex-a")],
        };
        var service = Service(providers: [], consultants: map);

        var preflight = service.ConsultPreflight();

        preflight.Available.Should().BeTrue(preflight.Reason);
        preflight.Reason.Should().BeEmpty();
    }

    [Fact]
    public async Task WhenNoConsultantCanBeAsked_ThePreflightIsTheSentenceACallWouldRefuseWith()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var map = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("nobody-one", Runtime: "no-such-runtime"), new ConsultantChoice("nobody-two", Runtime: "no-such-runtime")],
        };
        var service = Service(providers: [], consultants: map);

        var preflight = service.ConsultPreflight();
        var refused = Refusal(await Consult(service, Problem));

        preflight.Available.Should().BeFalse();
        preflight.Reason.Should().Be(refused, "the preflight says exactly what the call would refuse with");
    }

    [Fact]
    public void OneConsultantsPreflightIsTheSentenceItAlwaysWas()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var service = Service(providers: [], consultants: new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new("nobody", Runtime: "no-such-runtime")],
        });

        var preflight = service.ConsultPreflight();

        preflight.Available.Should().BeFalse();
        preflight.Reason.Should().Contain("no-such-runtime").And.NotContain("none of the consultants");
    }
}
