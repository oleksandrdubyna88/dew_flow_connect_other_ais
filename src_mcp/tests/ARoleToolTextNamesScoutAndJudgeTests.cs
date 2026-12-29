using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t3 — what a main AI reads about the scout and the judge: over real stdio the description of <c>start_role</c> names both, what each takes (<c>brief</c>, optional <c>taskFile</c>) and what each answers; the refusal of
/// an unknown role lists them; there is no new tool (d1). <c>role_status</c> returns the envelope exactly as <c>result.json</c> holds it (d2).
/// </summary>
/// <remarks>The wire is a real <c>coai-mcp</c> on stdio; the status check runs the real service, runner and tree check over FakeCli, so no model is called. In the serial <c>fakecli-env</c> collection.</remarks>
[Collection("fakecli-env")]
public sealed class ARoleToolTextNamesScoutAndJudgeTests
{

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
