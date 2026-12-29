using System.Text.Json;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Consultation;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s2 t5 (V30, V31, V34; <c>SPEC_CHANGES.md</c> section Q): the pure parts — the shape of a codex model name, the choice of the newest model of a family from a list, the strict reading of the list, the names of a tool list that are shown. Each row of the rule is one case here;
/// the job that asks the installed CLI is in <see cref="ACodexModelNameIsResolvedAtJobStartTests"/>.
/// </summary>
public sealed class ACodexModelListTests
{

    private static CodexListedModel Listed(string slug, string visibility = "list") => new(slug, visibility);

    private static CodexToolList.ToolRead Whole(IEnumerable<string> names) => new([.. names], true);

    [Fact]
    public void TheJudgement_PassesFewerNames_AndRefusesAnOutsideName_TwoReadsThatDiffer_AndAnEmptyList()
    {
        var all = CodexToolList.Known;
        CodexToolList.Judge(Whole(all), Whole(all)).ToolList.Should().BeEmpty();
        CodexToolList.Judge(Whole(all.Take(9)), Whole(all.Take(9))).Should().Match<CodexToolList.Judgement>(j => j.ToolList.Length == 0 && j.NoProjectTools.Length == 0 && j.Absent.Count == 2 && j.Reason.Length == 0);
        CodexToolList.Judge(Whole(all.Take(1)), Whole(all.Take(1))).Absent.Should().HaveCount(10);
        var outside = CodexToolList.Judge(Whole([.. all, "collaboration.spawn_agent"]), Whole(all));
        outside.ToolList.Should().Contain("1 name(s) outside the known set").And.NotContain("collaboration.spawn_agent", "the two reads differ: a count and no name (A4-M2)");
        outside.Reason.Should().Be("unknown-tool");
        outside.ToolListUnavailable.Should().BeTrue("entry 2.2: before the first launch a tool outside the set fails over");
        outside.NoProjectTools.Should().NotBeEmpty("the two reads differ here, so the boundary row is red too and wins");
        var agents = CodexToolList.Judge(Whole([.. all, "collaboration.spawn_agent"]), Whole([.. all, "collaboration.spawn_agent"]));
        agents.ToolList.Should().Contain("collaboration.spawn_agent").And.Contain("an agent tool");
        var same = CodexToolList.Judge(Whole([.. all, "mcp__x__y"]), Whole([.. all, "mcp__x__y"]));
        same.ToolList.Should().Contain("an MCP tool");
        same.NoProjectTools.Should().BeEmpty("the same names in both reads: only the tool row is red");
        CodexToolList.Judge(Whole(all), Whole(all.Take(9))).NoProjectTools.Should().Contain("not the one of the worktree");
        CodexToolList.Judge(Whole([]), Whole([])).Should().Match<CodexToolList.Judgement>(j => j.ToolListUnavailable && j.ToolList.Length > 0 && j.NoProjectTools.Length == 0 && j.Reason == "inventory-not-whole");
        CodexToolList.Judge(CodexToolList.ToolRead.Unreadable, CodexToolList.ToolRead.Unreadable).ToolListUnavailable.Should().BeTrue();
        CodexToolList.Judge(Whole(all), Whole([])).Should().Match<CodexToolList.Judgement>(j => !j.ToolListUnavailable && j.NoProjectTools.Length > 0 && j.Reason == "inventory-not-whole");
        CodexToolList.Judge(new(all, false), Whole(all)).ToolList.Should().NotBeEmpty("a read that is not whole passes nothing, even when it holds only known names");
    }

    // ---------- V36: the inventory is read whole, or it is not read ----------

    private static string Report(string execDescription, params string[] more)
    {
        var tools = new List<object> { new { name = "functions", tools = new object[] { new { name = "exec", description = execDescription }, new { name = "wait", description = "" } } } };
        tools.AddRange(more.Select(name => (object)new { name }));

        return JsonSerializer.Serialize(new object[] { new { type = "message", role = "developer", content = "x" }, new { type = "additional_tools", tools } });
    }

    private static string RecordedReport(string model)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "codex-tool-reports", model + ".json")));

        return document.RootElement.GetProperty("report").GetRawText();
    }

    private static string Changed(string model, Action<System.Text.Json.Nodes.JsonArray> change)
    {
        var report = System.Text.Json.Nodes.JsonNode.Parse(RecordedReport(model))!.AsArray();
        change(report);

        return report.ToJsonString();
    }

    private static System.Text.Json.Nodes.JsonObject ToolsItem(System.Text.Json.Nodes.JsonArray report) => report.Select(item => item!.AsObject()).Single(item => item["type"]?.GetValue<string>() == "additional_tools");

    private static System.Text.Json.Nodes.JsonObject Exec(System.Text.Json.Nodes.JsonArray report) =>
        ToolsItem(report)["tools"]!.AsArray().Select(item => item!.AsObject()).Single(item => item["name"]!.GetValue<string>() == "functions")["tools"]!.AsArray().Select(item => item!.AsObject()).Single(item => item["name"]!.GetValue<string>() == "exec");

    public static TheoryData<string, Action<System.Text.Json.Nodes.JsonArray>> OneChange => new()
    {
        { "1: a second additional_tools item", report => report.Add(System.Text.Json.Nodes.JsonNode.Parse(ToolsItem(report).ToJsonString())) },
        { "1: a member tools of another item", report => report.Add(new System.Text.Json.Nodes.JsonObject { ["type"] = "message", ["tools"] = new System.Text.Json.Nodes.JsonArray() }) },
        { "1: tools of the item is not an array", report => ToolsItem(report)["tools"] = "none" },
        { "2: an element that is not an object", report => ToolsItem(report)["tools"]!.AsArray().Add("apply_patch") },
        { "2: an element with no name", report => ToolsItem(report)["tools"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject { ["type"] = "custom" }) },
        { "2: a nested element with no name", report => ToolsItem(report)["tools"]!.AsArray().Select(item => item!.AsObject()).Single(item => item["name"]!.GetValue<string>() == "functions")["tools"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject()) },
        { "2: a member tools that is not an array", report => ToolsItem(report)["tools"]!.AsArray().Add(new System.Text.Json.Nodes.JsonObject { ["name"] = "x", ["tools"] = "no" }) },
        { "3: functions.exec twice", report => ToolsItem(report)["tools"]!.AsArray().Select(item => item!.AsObject()).Single(item => item["name"]!.GetValue<string>() == "functions")["tools"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse(Exec(report).ToJsonString())) },
        { "3: the description of functions.exec is not a string", report => Exec(report)["description"] = 5 },
        { "3: functions.exec has no description", report => Exec(report).Remove("description") },
        { "4: a carriage return after the name", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>().Replace("### `write_stdin`", "### `write_stdin`\r", StringComparison.Ordinal) },
        { "4: a space after the name", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>().Replace("### `write_stdin`", "### `write_stdin` ", StringComparison.Ordinal) },
        { "4: spaces before the heading", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>().Replace("### `write_stdin`", "  ### `write_stdin`", StringComparison.Ordinal) },
        { "4: a tab before the heading", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>().Replace("### `write_stdin`", "\t### `write_stdin`", StringComparison.Ordinal) },
        { "4: a heading of another level with a backtick", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>() + "\n## `hidden_tool`" },
        { "4: a heading of the fourth level", report => Exec(report)["description"] = Exec(report)["description"]!.GetValue<string>() + "\n#### `hidden_tool`" },
        { "5: no line matches", report => Exec(report)["description"] = "Run JavaScript." },
    };

    [Theory]
    [MemberData(nameof(OneChange))]
    public void ARecordedReportChangedInOnePlace_IsNotWhole_InBothCopiesTheEntryIsModelUnavailable_InOneCopyItIsTheBoundary(string what, Action<System.Text.Json.Nodes.JsonArray> change)
    {
        var read = CodexToolList.Read(Changed("gpt-6.1-terra", change));
        var good = CodexToolList.Read(RecordedReport("gpt-6.1-terra"));

        read.IsAList.Should().BeFalse(what);
        CodexToolList.Judge(read, read).Should().Match<CodexToolList.Judgement>(j => j.ToolList.Length > 0 && j.ToolListUnavailable && j.Reason == "inventory-not-whole" && j.ShownNames.Length == 0, what);
        var one = CodexToolList.Judge(good, read);
        one.NoProjectTools.Should().NotBeEmpty(what + ": in one copy the two reads are not the same, and that row is the boundary row");
    }
}
