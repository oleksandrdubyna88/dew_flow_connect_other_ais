using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Roles;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s1 t2 — the scout's contract: its answer has ONE shape (<c>shared/scout-output.schema.json</c>), read strictly (d1), a blank evidence text, claim or unknown line is an error that names the member (d2, S12), and the schema
/// file and the reader's tables say the same (d3). The contract tests of the BA and the coder are their own files and are not touched.
/// </summary>
public sealed class AScoutContractTests
{
    private static JsonObject Valid() => JsonNode.Parse("""
        {"status":"ok",
         "facts":[{"claim":"the router is pure","evidence":[{"file":"src/Router.cs","line":12,"text":"static class RoleRouter"},{"file":"src/Router.cs","line":30,"text":"no IO"}]},
                  {"claim":"a second fact","evidence":[{"file":"README.md","line":1,"text":"# Title"}]}],
         "files":["src/Router.cs","README.md"],
         "unknown":["where the bands are written"]}
        """)!.AsObject();

    private static ScoutRead ReadOf(JsonObject answer) => ScoutOutputReader.Read(JsonDocument.Parse(answer.ToJsonString()).RootElement);

    private static IReadOnlyList<string> ProblemsOf(JsonObject answer) => ReadOf(answer).Should().BeOfType<ScoutRead.Wrong>().Subject.Problems;

    private static JsonObject Fact(JsonObject answer, int index = 0) => answer["facts"]![index]!.AsObject();

    private static JsonObject Evidence(JsonObject answer, int fact = 0, int index = 0) => answer["facts"]![fact]!["evidence"]![index]!.AsObject();

    // ---------- d3: the schema file and the reader say the same ----------

    private static JsonElement Schema()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "scout-output.schema.json")));

        return document.RootElement.Clone();
    }

    private static IEnumerable<string> Keys(JsonElement def) => def.GetProperty("properties").EnumerateObject().Select(property => property.Name);

    private static IEnumerable<string> Required(JsonElement def) => def.GetProperty("required").EnumerateArray().Select(key => key.GetString()!);

    private static JsonElement Arm(string status) => Schema().GetProperty("allOf").EnumerateArray()
        .Single(arm => arm.GetProperty("if").GetProperty("properties").GetProperty("status").GetProperty("const").GetString() == status).GetProperty("then");

    private static JsonElement Defs(string name) => Schema().GetProperty("$defs").GetProperty(name);

    [Fact]
    public void D3_TheSchemaKeys_AreTheReadersKeys_ForEveryArmAndEveryDefinition()
    {
        var schema = Schema();

        Keys(schema).Should().BeEquivalentTo([.. ScoutOutputReader.OkKeys.Concat(ScoutOutputReader.RefusedKeys).Distinct()]);
        Keys(Arm("ok")).Should().BeEquivalentTo(ScoutOutputReader.OkKeys);
        Keys(Arm("refused")).Should().BeEquivalentTo(ScoutOutputReader.RefusedKeys);
        Required(Arm("ok")).Should().BeEquivalentTo("facts", "files", "unknown");
        Required(Arm("refused")).Should().BeEquivalentTo("reason");
        Keys(Defs("fact")).Should().BeEquivalentTo(ScoutOutputReader.FactKeys);
        Required(Defs("fact")).Should().BeEquivalentTo(ScoutOutputReader.FactKeys);
        Keys(Defs("evidence")).Should().BeEquivalentTo(RoleOutputShape.EvidenceKeys);
        Required(Defs("evidence")).Should().BeEquivalentTo(RoleOutputShape.EvidenceKeys);
        foreach (var definition in new[] { schema, Arm("ok"), Arm("refused"), Defs("fact"), Defs("evidence") })
        {
            definition.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        }

        schema.GetProperty("properties").GetProperty("status").GetProperty("enum").EnumerateArray().Select(status => status.GetString()).Should().Equal("ok", "refused");
    }
}
