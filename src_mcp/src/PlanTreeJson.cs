using System.Text.Json;
using CoaiMcp.Core.Work;

namespace CoaiMcp;

/// <summary>
/// Writes the <c>items</c> of <c>--plan-tree</c>, and the errors and notes of the validator that no item names. A plan text (a title, a dod item, an error sentence) is data: it is written as a JSON string and
/// nothing reads it as markup or as a command.
/// </summary>
internal static class PlanTreeJson
{
    internal static void WriteItems(Utf8JsonWriter json, PlanTreeNode root, WorkReport report, PlanTreeStatus statuses, IReadOnlyList<PlanReportMode.Event> events)
    {
        var nodes = root.Walk().ToList();
        var errors = report.Errors.ToLookup(error => error.Node, StringComparer.Ordinal);
        var named = nodes.Select(node => node.ErrorNode).ToHashSet(StringComparer.Ordinal);
        var notes = report.Notes.Where(note => nodes.Any(node => NamesTheItem(note, node))).ToList();
        var index = new PlanEventIndex(events);

        json.WriteStartArray("items");
        foreach (var node in nodes)
        {
            WriteItem(json, node, errors[node.ErrorNode], report.Notes.Where(note => NamesTheItem(note, node)), statuses, index);
        }

        json.WriteEndArray();
        json.WriteStartArray("errors");
        foreach (var error in report.Errors.Where(error => !named.Contains(error.Node)))
        {
            WriteError(json, error);
        }

        json.WriteEndArray();
        json.WriteStartArray("notes");
        foreach (var note in report.Notes.Except(notes))
        {
            json.WriteStringValue(note);
        }

        json.WriteEndArray();
    }

    /// <summary>A note that names a story starts with its folder path and a colon (<c>WorkStoryRules.Notes</c>).</summary>
    private static bool NamesTheItem(string note, PlanTreeNode node) =>
        node.Level == "story" && node.ErrorNode.Length > 0 && note.StartsWith(node.ErrorNode + ": ", StringComparison.Ordinal);

    private static void WriteItem(
        Utf8JsonWriter json, PlanTreeNode node, IEnumerable<WorkError> errors, IEnumerable<string> notes, PlanTreeStatus statuses, PlanEventIndex events)
    {
        json.WriteStartObject();
        json.WriteString("path", node.Path);
        json.WriteString("parent", node.Parent);
        json.WriteString("level", node.Level);
        json.WriteString("folder", node.Folder);
        json.WriteString("title", node.Title);
        json.WriteBoolean("loaded", node.Loaded);
        if (node.Story is { } story)
        {
            WriteStory(json, story, statuses.Stories[node.Path]);
        }
        else
        {
            WriteParentStatus(json, statuses.Progress(node));
        }

        json.WriteStartArray("errors");
        foreach (var error in errors)
        {
            WriteError(json, error);
        }

        json.WriteEndArray();
        json.WriteStartArray("notes");
        foreach (var note in notes)
        {
            json.WriteStringValue(note);
        }

        json.WriteEndArray();
        json.WriteStartObject("report");
        PlanTotals.Of(events.Own(node.Path)).Write(json);
        json.WriteEndObject();
        json.WriteStartObject("rollup");
        PlanTotals.Of(events.Below(node.Path)).Write(json);
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteStory(Utf8JsonWriter json, WorkStory story, WorkTaskStatus status)
    {
        json.WriteString("kind", story.Kind);
        json.WriteNumber("complexity", story.Complexity);
        if (story.Security == SecurityFlag.Absent)
        {
            json.WriteNull("security");
        }
        else
        {
            json.WriteBoolean("security", story.Security == SecurityFlag.True);
        }

        json.WriteStartArray("dependsOn");
        foreach (var id in story.DependsOn)
        {
            json.WriteStringValue(id);
        }

        json.WriteEndArray();
        json.WriteStartArray("dod");
        foreach (var item in story.Dod)
        {
            json.WriteStartObject();
            json.WriteString("id", item.Id);
            json.WriteString("item", item.Item);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteString("declaredStatus", story.Status);
        json.WriteString("status", WorkStatusRule.Name(status.Status));
        json.WriteString("statusReason", status.Reason);
        json.WriteBoolean("statusMismatch", story.Status.Length > 0 && story.Status != WorkStatusRule.Name(status.Status));
        json.WriteBoolean("notGated", status.NotGated);
        json.WriteBoolean("notReviewed", status.NotReviewed);
        json.WriteString("gateOutcome", status.GateOutcome);
        json.WriteString("greenBy", status.GreenBy);
    }

    private static void WriteParentStatus(Utf8JsonWriter json, WorkProgress progress)
    {
        json.WriteString("status", WorkStatusRule.Name(progress.Status));
        json.WriteStartObject("counts");
        json.WriteNumber("done", progress.Done);
        json.WriteNumber("inProgress", progress.InProgress);
        json.WriteNumber("open", progress.Open);
        json.WriteNumber("total", progress.Total);
        json.WriteNumber("notGated", progress.NotGated);
        json.WriteEndObject();
    }

    private static void WriteError(Utf8JsonWriter json, WorkError error)
    {
        json.WriteStartObject();
        json.WriteString("code", error.Code);
        json.WriteString("path", error.Path);
        json.WriteString("node", error.Node);
        json.WriteString("message", error.Message);
        json.WriteEndObject();
    }
}
