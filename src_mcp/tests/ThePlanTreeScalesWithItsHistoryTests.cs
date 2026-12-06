using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The numbers of every item are built from the events grouped by work item ONCE, never by reading all the events again for each item (coai code gate on E5, 2026-12-06, finding 6). A plan of
/// 1000 tasks with a history of 100 000 events is answered inside a bound of time; the test run's memory cap (the runner's) is the bound of memory.
/// </summary>
public sealed class ThePlanTreeScalesWithItsHistoryTests
{
    private const int Epics = 10;
    private const int StoriesPerEpic = 10;
    private const int TasksPerStory = 10;
    private const int EventCount = 100_000;

    /// <summary>Measured 2026-12-06: the scan of every event for every item took 15 s for the tree here; the grouped answer passes in about a second, the building of the history included.</summary>
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(3);

    [Fact]
    public void ATreeOfAThousandTasks_WithAHundredThousandEvents_IsAnsweredInsideItsBound()
    {
        var (root, paths) = Plan();
        var events = History(paths);
        var report = new WorkReport(true, new WorkCounts(1, Epics, Epics * StoriesPerEpic, paths.Count), [], [], [], false);

        var clock = Stopwatch.StartNew();
        var statuses = PlanTreeStatus.Of(root, events);
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            PlanTreeJson.WriteItems(json, root, report, statuses, events);
            json.WriteEndObject();
        }

        clock.Stop();

        clock.Elapsed.Should().BeLessThan(Bound, "the rollups are built from the events grouped once by work item");
        using var answer = JsonDocument.Parse(buffer.ToArray());
        var feature = answer.RootElement.GetProperty("items")[0];
        feature.GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(EventCount / 2, "every round of the history is under the feature");
        feature.GetProperty("counts").GetProperty("total").GetInt32().Should().Be(Epics * StoriesPerEpic * TasksPerStory);
    }

    [Fact]
    public void TheReportOfAThousandItems_WithAHundredThousandEvents_IsAnsweredInsideItsBound()
    {
        var (root, paths) = Plan();
        var events = History(paths);
        var items = root.Walk().Select(node => new PlanReportMode.Item(node.Path, node.Parent, node.Level, node.Folder)).ToList();

        var clock = Stopwatch.StartNew();
        var text = PlanReportMode.Json("plan", items, events, new PlanEvents.LeftOut(0, 0));
        clock.Stop();

        clock.Elapsed.Should().BeLessThan(Bound, "the report groups the events once as well");
        using var answer = JsonDocument.Parse(Encoding.UTF8.GetBytes(text));
        answer.RootElement.GetProperty("items")[0].GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(EventCount / 2);
    }

    private static (PlanTreeNode Root, List<string> Tasks) Plan()
    {
        var tasks = new List<string>();
        var epics = new List<PlanTreeNode>();
        for (var e = 1; e <= Epics; e++)
        {
            var epic = $"plan/epoch-1/e{e}-x";
            var stories = new List<PlanTreeNode>();
            for (var s = 1; s <= StoriesPerEpic; s++)
            {
                var story = $"{epic}/stories/s{s}-x";
                var leaves = new List<PlanTreeNode>();
                for (var t = 1; t <= TasksPerStory; t++)
                {
                    var path = $"{story}/tasks/t{t}-x";
                    tasks.Add(path);
                    var task = new WorkTask($"t{t}-x", path, path, true, "a task", "code", 3, [], false, [], [new WorkDod("d1", "it works")], SecurityFlag.Absent);
                    leaves.Add(new PlanTreeNode(path, $"t{t}-x", story, "task", path, "a task", true, task, []));
                }

                stories.Add(new PlanTreeNode(story, $"s{s}-x", epic, "story", story, "a story", true, null, leaves));
            }

            epics.Add(new PlanTreeNode(epic, $"e{e}-x", "plan/epoch-1", "epic", epic, "an epic", true, null, stories));
        }

        var epoch = new PlanTreeNode("plan/epoch-1", "epoch-1", "plan", "epoch", "plan/epoch-1", "an epoch", true, null, epics);

        return (new PlanTreeNode("plan", "plan", string.Empty, "feature", string.Empty, "a plan", true, null, [epoch]), tasks);
    }

    /// <summary>Half code-gate rounds, half coder jobs, spread over every task, a minute apart.</summary>
    private static List<PlanReportMode.Event> History(List<string> tasks)
    {
        var start = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var events = new List<PlanReportMode.Event>(EventCount);
        for (var n = 0; n < EventCount; n++)
        {
            var at = start.AddMinutes(n);
            var item = tasks[n % tasks.Count];
            events.Add(n % 2 == 0
                ? new PlanReportMode.Event(item, PlanReportMode.RoundKind, $"s{n}/CodeReview", at, at.AddSeconds(30))
                {
                    RecordId = n.ToString("D20", System.Globalization.CultureInfo.InvariantCulture),
                    Stage = "CodeReview",
                    Verdict = "proceed",
                    Resolved = true,
                }
                : new PlanReportMode.Event(item, PlanReportMode.JobKind, $"j{n}", at, at.AddSeconds(30)) { RecordId = $"j{n}", Role = "coder", State = "succeeded" });
        }

        return events;
    }
}
