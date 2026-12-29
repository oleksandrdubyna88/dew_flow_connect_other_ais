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

    private static string IdOf(JsonElement reply, string name) => Row(reply, name).GetProperty("id").GetString()!;

    private static ConsultantChoice Entry(string id) => new("codex", Model: ModelOf(id), Runtime: "codex", ExecutablePath: FakeCliExe, Row: $$"""{"id":"{{id}}"}""");

    private static IReadOnlyDictionary<string, IReadOnlyList<ConsultantChoice>> Claude(params ConsultantChoice[] list) =>
        new Dictionary<string, IReadOnlyList<ConsultantChoice>> { [CallerIdentity.Claude] = list };
}
