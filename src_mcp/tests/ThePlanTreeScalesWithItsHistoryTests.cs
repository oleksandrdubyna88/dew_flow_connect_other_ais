using System.Collections;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The numbers of every item are built from the events grouped by work item ONCE, never by reading all the events again for each item (coai code gate on E5, 2026-12-06, finding 6). A plan of
/// 1000 tasks with a history of 100 000 events is read a bounded number of times: the events are counted as they are read (<see cref="CountedEvents"/>), which no runner's speed changes. A
/// ceiling of time stays as a backstop for a runaway; the test run's memory cap (the runner's) is the bound of memory.
/// </summary>
public sealed class ThePlanTreeScalesWithItsHistoryTests
{
    private const int Epics = 10;
    private const int StoriesPerEpic = 10;
    private const int TasksPerStory = 10;
    private const int EventCount = 100_000;

    /// <summary>
    /// How many times the whole history may be read: each reader groups it once or twice (a lookup, an index that keeps a copy and groups it). A scan of every event for every item reads it
    /// about 1100 times (one per item of the tree).
    /// </summary>
    private const int MaxPasses = 10;

    /// <summary>
    /// A backstop for a runaway, never the measure of the shape: a wall clock depends on the runner (2026-12-06: about 1 s here, 3.3 s on a macOS runner of CI, where a 3 s bound failed; the
    /// scan of every event for every item took 15 s here).
    /// </summary>
    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(30);

    [Fact]
    public void ATreeOfAThousandTasks_WithAHundredThousandEvents_IsAnsweredInsideItsBound()
    {
        var (root, paths) = Plan();
        var events = new CountedEvents(History(paths));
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

        events.Reads.Should().BeLessThanOrEqualTo((long)MaxPasses * EventCount, "the rollups are built from the events grouped once by work item, never by reading them all for each item");
        clock.Elapsed.Should().BeLessThan(Ceiling, "a backstop for a runaway");
        using var answer = JsonDocument.Parse(buffer.ToArray());
        var feature = answer.RootElement.GetProperty("items")[0];
        feature.GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(EventCount / 2, "every round of the history is under the feature");
        feature.GetProperty("counts").GetProperty("total").GetInt32().Should().Be(Epics * StoriesPerEpic * TasksPerStory);
    }

    [Fact]
    public void TheReportOfAThousandItems_WithAHundredThousandEvents_IsAnsweredInsideItsBound()
    {
        var (root, paths) = Plan();
        var events = new CountedEvents(History(paths));
        var items = root.Walk().Select(node => new PlanReportMode.Item(node.Path, node.Parent, node.Level, node.Folder)).ToList();

        var clock = Stopwatch.StartNew();
        var text = PlanReportMode.Json("plan", items, events, new PlanEvents.LeftOut(0, 0));
        clock.Stop();

        events.Reads.Should().BeLessThanOrEqualTo((long)MaxPasses * EventCount, "the report groups the events once as well");
        clock.Elapsed.Should().BeLessThan(Ceiling, "a backstop for a runaway");
        using var answer = JsonDocument.Parse(Encoding.UTF8.GetBytes(text));
        answer.RootElement.GetProperty("items")[0].GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(EventCount / 2);
    }

    /// <summary>
    /// Gates on the EPICS and coder jobs on the tasks: every task reads the gates of its epic, so a status that turned them into facts again for each task would do that work a hundred times per
    /// epic (CodeRabbit on #1102). The facts of an item are made once; the ceiling is the bound here, because that work reads no event twice.
    /// </summary>
    [Fact]
    public void GatesOnTheEpics_AreTurnedIntoFactsOncePerEpic_NotOncePerTask()
    {
        var (root, paths) = Plan();
        var start = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var history = new List<PlanReportMode.Event>(EventCount);
        for (var n = 0; n < EventCount; n++)
        {
            var at = start.AddSeconds(n);
            history.Add(n % 2 == 0
                ? new PlanReportMode.Event($"plan/epoch-1/e{(n / 2 % Epics) + 1}-x", PlanReportMode.RoundKind, $"s{n}/CodeReview", at.AddDays(1), at.AddDays(1).AddSeconds(1))
                {
                    RecordId = n.ToString("D20", System.Globalization.CultureInfo.InvariantCulture),
                    Stage = "CodeReview",
                    Verdict = "proceed",
                    Resolved = true,
                }
                : new PlanReportMode.Event(paths[n / 2 % paths.Count], PlanReportMode.JobKind, $"j{n}", at, at.AddSeconds(1)) { RecordId = $"j{n}", Role = "coder", State = "succeeded" });
        }

        var events = new CountedEvents(history);

        var clock = Stopwatch.StartNew();
        var statuses = PlanTreeStatus.Of(root, events);
        clock.Stop();

        events.Reads.Should().BeLessThanOrEqualTo((long)MaxPasses * EventCount);
        clock.Elapsed.Should().BeLessThan(Ceiling, "a backstop for a runaway");
        statuses.Progress(root).Done.Should().Be(paths.Count, "every task is green, and its epic's latest gate, resolved after its jobs, covers it");
        statuses.GateFactsMade.Should().Be(EventCount / 2, "one fact for each gate round of an epic, made once; made again for each task it would be 100 times as many");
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

    /// <summary>The history, counting every event read from it, by index or by enumeration. It is no <see cref="IList{T}"/>, so no reader can copy it without reading each event.</summary>
    private sealed class CountedEvents(List<PlanReportMode.Event> events) : IReadOnlyList<PlanReportMode.Event>
    {
        internal long Reads { get; private set; }

        public int Count => events.Count;

        public PlanReportMode.Event this[int index]
        {
            get
            {
                Reads++;
                return events[index];
            }
        }

        public IEnumerator<PlanReportMode.Event> GetEnumerator()
        {
            foreach (var one in events)
            {
                Reads++;
                yield return one;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
