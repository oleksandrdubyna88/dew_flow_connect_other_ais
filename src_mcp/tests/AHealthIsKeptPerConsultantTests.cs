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
}
