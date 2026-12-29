using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Coder;
using CoaiMcp.Core.Work;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s3 t1 — the coder's contract: its report has ONE shape (<c>shared/coder-report.schema.json</c>), read strictly against the dod ids of its task, the schema file and the reader say the same (d1); and the prompt holds
/// the task, its dod, and the rules of the worktree, with a person's override in <c>RolePrompts</c> used first (d2).
/// </summary>
public sealed class ACoderContractTests
{
    private static readonly string[] TaskDod = ["d1", "d2"];

    private static CoderRead ReadOf(JsonObject answer, params string[] dodIds) =>
        CoderReportReader.Read(JsonDocument.Parse(answer.ToJsonString()).RootElement, dodIds.Length == 0 ? TaskDod : dodIds);

    private static IReadOnlyList<string> ProblemsOf(JsonObject answer, params string[] dodIds) => ReadOf(answer, dodIds).Should().BeOfType<CoderRead.Wrong>().Subject.Problems;

    // ---------- d1: the schema file and the reader say the same ----------

    private static JsonElement Schema()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "coder-report.schema.json")));

        return document.RootElement.Clone();
    }

    private static IEnumerable<string> Keys(JsonElement def) => def.GetProperty("properties").EnumerateObject().Select(property => property.Name);

    private static IEnumerable<string> Required(JsonElement def) => def.GetProperty("required").EnumerateArray().Select(key => key.GetString()!);

    /// <summary>The <c>then</c> of the arm whose status is <paramref name="status"/>: what the schema asks of that arm alone.</summary>
    private static JsonElement Arm(string status) => Schema().GetProperty("allOf").EnumerateArray()
        .Single(arm => arm.GetProperty("if").GetProperty("properties").GetProperty("status").GetProperty("const").GetString() == status).GetProperty("then");

    [Fact]
    public void TheSchemaKeys_AreTheReadersKeys_ForEveryArmAndForTheDodEntry()
    {
        var schema = Schema();
        var dod = schema.GetProperty("$defs").GetProperty("dodReport");

        Keys(schema).Should().BeEquivalentTo("status", "reason", "dod", "notes");
        Keys(schema).Should().BeEquivalentTo([.. CoderReportReader.OkKeys.Concat(CoderReportReader.RefusedKeys).Distinct()]);
        Keys(Arm("ok")).Should().BeEquivalentTo(CoderReportReader.OkKeys);
        Keys(Arm("refused")).Should().BeEquivalentTo(CoderReportReader.RefusedKeys);
        Keys(dod).Should().BeEquivalentTo(CoderReportReader.DodKeys);
        Required(dod).Should().BeEquivalentTo(CoderReportReader.DodKeys, "every key of a dod entry is required");
        schema.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        dod.GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        Arm("ok").GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        Arm("refused").GetProperty("additionalProperties").GetBoolean().Should().BeFalse();
        schema.GetProperty("properties").GetProperty("status").GetProperty("enum").EnumerateArray().Select(status => status.GetString()).Should().Equal("ok", "refused");
    }

    // ---------- d2: the prompt ----------

    private static readonly CoderPromptInputs Inputs = new(
        "v2/epoch-3/e2-coder-one-task/stories/s3-coder-role-case/tasks/t1-coder-contract/task.yaml",
        "t1-coder-contract",
        "The coder's contract: a schema, a reader",
        "code",
        ["shared/coder-report.schema.json", "src_mcp/core/Coder/CoderReport.cs"],
        [new WorkDod("d1", "the reader accepts an ok report and a refusal"), new WorkDod("d2", "the prompt holds the task")]);
}
