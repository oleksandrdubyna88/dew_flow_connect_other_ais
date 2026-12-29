using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Roles;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s1 t3 — the judge's contract: its answer has ONE shape (<c>shared/judge-output.schema.json</c>), read strictly, with the gate's four severity words (d1); the three rules of the judge (S8) and a blank evidence text (S12)
/// are errors with a sentence (d2); and the schema file and the reader's tables say the same (d3).
/// </summary>
public sealed class AJudgeContractTests
{
    private static JsonObject Valid() => JsonNode.Parse("""
        {"status":"ok","verdict":"revise","summary":"The plan is sound but one rule is missing.",
         "findings":[{"id":"f1","severity":"major","title":"A rule is missing","detail":"The reader never checks the id.","evidence":[{"file":"src/a.cs","line":4,"text":"var id = x;"}],"fix":"check the id"},
                     {"id":"f2","severity":"nit","title":"A name","detail":"The name is unclear."}],
         "decision":{"chosen":"option A","why":"it is smaller","rejected":[{"option":"option B","why":"it needs a second reader"}]}}
        """)!.AsObject();

    private static JudgeRead ReadOf(JsonObject answer) => JudgeOutputReader.Read(JsonDocument.Parse(answer.ToJsonString()).RootElement);

    private static IReadOnlyList<string> ProblemsOf(JsonObject answer) => ReadOf(answer).Should().BeOfType<JudgeRead.Wrong>().Subject.Problems;

    private static JsonObject Finding(JsonObject answer, int index = 0) => answer["findings"]![index]!.AsObject();

    // ---------- d2 / S8: the three rules; S12: a blank evidence text ----------

    [Fact]
    public void D2_AnApproveWithABlockingFinding_IsAnError_WithASentence()
    {
        var answer = Valid();
        answer["verdict"] = "approve";
        Finding(answer)["severity"] = "blocking";

        var problems = ProblemsOf(answer);

        problems.Should().ContainSingle().Which.Should().StartWith("verdict:").And.Contain("\"approve\" cannot stand with a blocking finding").And.Contain("f1").And.Contain("\"revise\" or \"reject\"");
        answer["verdict"] = "revise";
        ReadOf(answer).Should().BeOfType<JudgeRead.Answer>("the same finding with a verdict that fits it reads clean");
        answer["verdict"] = "reject";
        ReadOf(answer).Should().BeOfType<JudgeRead.Answer>();
    }

    // ---------- d3: the schema file and the reader say the same ----------

    private static JsonElement Schema()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "judge-output.schema.json")));

        return document.RootElement.Clone();
    }

    private static IEnumerable<string> Keys(JsonElement def) => def.GetProperty("properties").EnumerateObject().Select(property => property.Name);

    private static IEnumerable<string> Required(JsonElement def) => def.GetProperty("required").EnumerateArray().Select(key => key.GetString()!);

    private static JsonElement Arm(string status) => Schema().GetProperty("allOf").EnumerateArray()
        .Single(arm => arm.GetProperty("if").GetProperty("properties").GetProperty("status").GetProperty("const").GetString() == status).GetProperty("then");

    private static JsonElement Defs(string name) => Schema().GetProperty("$defs").GetProperty(name);

    private static IEnumerable<string> Words(JsonElement list) => list.GetProperty("enum").EnumerateArray().Select(word => word.GetString()!);

    [Fact]
    public void D3_TheSchemaKeys_AreTheReadersKeys_ForEveryArmAndEveryDefinition()
    {
        var schema = Schema();

        Keys(schema).Should().BeEquivalentTo([.. JudgeOutputReader.OkKeys.Concat(JudgeOutputReader.RefusedKeys).Distinct()]);
        Keys(Arm("ok")).Should().BeEquivalentTo(JudgeOutputReader.OkKeys);
        Keys(Arm("refused")).Should().BeEquivalentTo(JudgeOutputReader.RefusedKeys);
        Required(Arm("ok")).Should().BeEquivalentTo("verdict", "summary", "findings");
        Required(Arm("refused")).Should().BeEquivalentTo("reason");
        Keys(Defs("finding")).Should().BeEquivalentTo(JudgeOutputReader.FindingKeys);
        Required(Defs("finding")).Should().BeEquivalentTo("id", "severity", "title", "detail");
        Keys(Defs("decision")).Should().BeEquivalentTo(JudgeOutputReader.DecisionKeys);
        Required(Defs("decision")).Should().BeEquivalentTo("chosen", "why");
        Keys(Defs("evidence")).Should().BeEquivalentTo(RoleOutputShape.EvidenceKeys);
        Required(Defs("evidence")).Should().BeEquivalentTo(RoleOutputShape.EvidenceKeys);
        var rejected = Defs("decision").GetProperty("properties").GetProperty("rejected").GetProperty("items");
        Keys(rejected).Should().BeEquivalentTo(JudgeOutputReader.RejectedKeys);
        Required(rejected).Should().BeEquivalentTo(JudgeOutputReader.RejectedKeys);
        foreach (var definition in new[] { schema, Arm("ok"), Arm("refused"), Defs("finding"), Defs("decision"), Defs("evidence"), rejected })
        {
            definition.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        }

        Words(schema.GetProperty("properties").GetProperty("status")).Should().Equal("ok", "refused");
    }
}
