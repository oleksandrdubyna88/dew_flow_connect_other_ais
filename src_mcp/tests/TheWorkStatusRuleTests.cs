using System.Text.Json;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E5 s1 t3: the status of an item is computed when the tree is read, by ONE pure rule. A task is done when it is green (the LATEST coder job ended succeeded, or, with no coder job, its file says
/// done) AND the LATEST code-gate round of the nearest item that has one advanced and was resolved. A later failure takes done away. Nothing is written into a YAML file.
/// </summary>
public sealed class TheWorkStatusRuleTests : IDisposable
{
    private readonly PlanTreeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static DateTimeOffset At(int minute) => new(2026, 12, 2, 10, minute, 0, TimeSpan.Zero);

    private static CoderJobFact Job(string id, string state, int? end) => new(id, state, end is { } minute ? At(minute) : null);

    private static GateRoundFact Gate(string id, string verdict, int? end, bool resolved = true, int? resolvedAt = null) =>
        new(id, verdict, resolved, end is { } minute ? At(minute) : null) { ResolvedAt = resolvedAt is { } at ? At(at) : null };

    private static TaskFacts Facts(
        string declared = "", CoderJobFact[]? jobs = null, GateRoundFact[]? task = null, GateRoundFact[]? story = null, GateRoundFact[]? epic = null, bool events = false, int? lastWork = null) =>
        new(declared, jobs ?? [], task ?? [], story ?? [], epic ?? [], events || lastWork is not null || jobs is { Length: > 0 } || task is { Length: > 0 })
        {
            LastWork = lastWork is { } at ? At(at) : null,
        };

    public sealed record Row(string Name, TaskFacts Facts, WorkStatus Status, bool NotGated, string ReasonHas)
    {
        public override string ToString() => Name;
    }

    public static TheoryData<Row> Table =>
    [
        new Row("nothing at all is open", Facts(), WorkStatus.Open, false, string.Empty),
        new Row("a file that says in-progress is in progress", Facts("in-progress"), WorkStatus.InProgress, false, "in-progress"),
        new Row("a file that says open, with a consultation, is in progress", Facts("open", events: true), WorkStatus.InProgress, false, string.Empty),
        new Row("an event of any kind makes it in progress", Facts(events: true), WorkStatus.InProgress, false, string.Empty),
        new Row("declared done and its code gate proceed is done", Facts("done", task: [Gate("1", "proceed", 5)]), WorkStatus.Done, false, string.Empty),
        new Row("declared done with no code gate is in progress, not gated", Facts("done"), WorkStatus.InProgress, true, "gate"),
        new Row("a coder job that succeeded and a gate that proceed is done", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 2)]), WorkStatus.Done, false, string.Empty),
        new Row("a coder job that succeeded with no gate is in progress, not gated", Facts(jobs: [Job("a", "succeeded", 1)]), WorkStatus.InProgress, true, "gate"),
        new Row("a gate that proceed and was never resolved is not an advance", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 2, resolved: false)]), WorkStatus.InProgress, false, "resolved"),
        new Row("good_enough that was resolved advances", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "good_enough", 2)]), WorkStatus.Done, false, string.Empty),
        new Row("not_reviewed that was resolved advances", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "not_reviewed", 2)]), WorkStatus.Done, false, string.Empty),
        new Row("a gate with findings (revise) does not advance", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "revise", 2)]), WorkStatus.InProgress, false, "revise"),
        new Row("SEQUENCE job succeeded, gate proceed, job failed: the later failure takes done away", Facts(jobs: [Job("a", "succeeded", 1), Job("b", "failed", 3)], task: [Gate("1", "proceed", 2)]), WorkStatus.InProgress, false, "failed"),
        new Row("SEQUENCE gate proceed, gate with findings: the later round takes done away", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 2), Gate("2", "revise", 3)]), WorkStatus.InProgress, false, "revise"),
        new Row("a later success wins over an earlier failure", Facts(jobs: [Job("a", "failed", 1), Job("b", "succeeded", 2)], task: [Gate("1", "proceed", 3)]), WorkStatus.Done, false, string.Empty),
        new Row("a later gate that proceed wins over an earlier one with findings", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "revise", 2), Gate("2", "proceed", 3)]), WorkStatus.Done, false, string.Empty),
        new Row("the latest coder job beats the file: declared done, latest job failed", Facts("done", jobs: [Job("a", "failed", 1)], task: [Gate("1", "proceed", 2)]), WorkStatus.InProgress, false, "failed"),
        new Row("a coder job that is still running is not green", Facts(jobs: [Job("a", "succeeded", 1), Job("b", "running", null)], task: [Gate("1", "proceed", 2)]), WorkStatus.InProgress, false, "running"),
        new Row("a failed job and no file status is in progress", Facts(jobs: [Job("a", "failed", 1)]), WorkStatus.InProgress, false, "failed"),
        new Row("the same end time: the higher record id is the later one (proceed last)", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("2", "proceed", 5), Gate("1", "revise", 5)]), WorkStatus.Done, false, string.Empty),
        new Row("the same end time: the higher record id is the later one (revise last)", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 5), Gate("2", "revise", 5)]), WorkStatus.InProgress, false, "revise"),
        new Row("the same end time for two jobs: the higher record id decides", Facts(jobs: [Job("b", "failed", 1), Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 2)]), WorkStatus.InProgress, false, "failed"),
        new Row("a round that has no end yet is the latest of all", Facts(jobs: [Job("a", "succeeded", 1)], task: [Gate("1", "proceed", 2), Gate("2", "revise", null)]), WorkStatus.InProgress, false, "revise"),
        new Row("the nearest item that has a gate decides: the story's revise beats the epic's proceed", Facts("done", story: [Gate("1", "revise", 2)], epic: [Gate("2", "proceed", 3)], events: false), WorkStatus.InProgress, false, "revise"),
        new Row("no gate on the task or the story: the epic's gate covers it", Facts("done", epic: [Gate("2", "proceed", 3)]), WorkStatus.Done, false, string.Empty),
        new Row("the task's own gate beats the story's: revise on the task, proceed on the story", Facts("done", task: [Gate("1", "revise", 2)], story: [Gate("2", "proceed", 3)]), WorkStatus.InProgress, false, "revise"),
        new Row("a story gate covers a task that has none", Facts("done", story: [Gate("1", "proceed", 3)]), WorkStatus.Done, false, string.Empty),
        new Row("WORK AFTER AN OLDER GATE: a coder job that succeeded after the gate proceed is in progress, not gated", Facts(jobs: [Job("a", "succeeded", 5)], task: [Gate("1", "proceed", 2)]), WorkStatus.InProgress, true, "before"),
        new Row("WORK AFTER AN OLDER GATE: declared done, and the task was worked on after its epic's gate proceed", Facts("done", epic: [Gate("1", "proceed", 3)], lastWork: 6), WorkStatus.InProgress, true, "before"),
        new Row("WORK AFTER AN OLDER GATE: an older gate with findings does not cover newer work either", Facts(jobs: [Job("a", "succeeded", 5)], task: [Gate("1", "revise", 2)]), WorkStatus.InProgress, true, "before"),
        new Row("a gate resolved at the instant the work ended does not cover it: resolved AFTER is the rule", Facts(jobs: [Job("a", "succeeded", 4)], task: [Gate("1", "proceed", 4)]), WorkStatus.InProgress, true, "before"),
        new Row("a gate that ended before the job but was RESOLVED after it covers it", Facts(jobs: [Job("a", "succeeded", 4)], task: [Gate("1", "proceed", 3, resolvedAt: 5)]), WorkStatus.Done, false, string.Empty),
        new Row("the last work on the task is later than its job: the gate must be later than both", Facts(jobs: [Job("a", "succeeded", 2)], task: [Gate("1", "proceed", 3)], lastWork: 4), WorkStatus.InProgress, true, "before"),
    ];

    [Theory]
    [MemberData(nameof(Table))]
    public void TheRule_IsATable(Row row)
    {
        var verdict = WorkStatusRule.Task(row.Facts);

        verdict.Status.Should().Be(row.Status, row.Name + " — " + verdict.Reason);
        verdict.NotGated.Should().Be(row.NotGated, row.Name);
        if (row.ReasonHas.Length > 0)
        {
            verdict.Reason.Should().Contain(row.ReasonHas, row.Name);
        }
    }

    [Fact]
    public void ANotReviewedGate_IsSaidSo_AndIsNeverAPass()
    {
        var verdict = WorkStatusRule.Task(Facts("done", task: [Gate("1", "not_reviewed", 2)]));

        verdict.Status.Should().Be(WorkStatus.Done, "the stage advanced");
        verdict.NotReviewed.Should().BeTrue("the report of the item says that nobody reviewed it");
        verdict.GateOutcome.Should().Be("not_reviewed");
        WorkStatusRule.Task(Facts("done", task: [Gate("1", "proceed", 2)])).NotReviewed.Should().BeFalse();
    }

    [Fact]
    public void TheProgress_OfAnItemIsTheCountOfItsTasks_AndItIsDoneOnlyWhenEveryTaskIs()
    {
        WorkTaskStatus Of(WorkStatus status, bool notGated = false) => new(status, notGated, false, string.Empty, string.Empty, string.Empty);

        var mixed = WorkStatusRule.Count([Of(WorkStatus.Done), Of(WorkStatus.InProgress, notGated: true), Of(WorkStatus.Open), Of(WorkStatus.Open)]);
        mixed.Should().Be(new WorkProgress(1, 1, 2, 1));
        mixed.Total.Should().Be(4);
        mixed.Status.Should().Be(WorkStatus.InProgress);
        WorkStatusRule.Count([Of(WorkStatus.Done), Of(WorkStatus.Done)]).Status.Should().Be(WorkStatus.Done);
        WorkStatusRule.Count([Of(WorkStatus.Open), Of(WorkStatus.Open)]).Status.Should().Be(WorkStatus.Open);
        WorkStatusRule.Count([Of(WorkStatus.Done), Of(WorkStatus.Open)]).Status.Should().Be(WorkStatus.InProgress, "a story with one task done and one open has started and is not done");
        WorkStatusRule.Count([]).Status.Should().Be(WorkStatus.Open, "an item with no task is not done: all of nothing is not a reason");
    }

    // ---------- --plan-tree: the rule over the real tables ----------

    private JsonElement Tree(string path)
    {
        var (code, answer, err) = _rig.Tree();
        code.Should().Be(0, err);

        return PlanTreeRig.Item(answer, path);
    }

    [Fact]
    public void ATaskThatIsDeclaredDone_WithItsCodeGateAdvanced_IsDone_AndItsParentsCountIt()
    {
        _rig.WriteTask(WorkPlan.Story, "t1-one", "status: done\n");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));

        var (code, answer, err) = _rig.Tree();

        code.Should().Be(0, err);
        var one = PlanTreeRig.Item(answer, PlanTreeRig.TaskOne);
        one.GetProperty("status").GetString().Should().Be("done");
        one.GetProperty("declaredStatus").GetString().Should().Be("done");
        one.GetProperty("statusMismatch").GetBoolean().Should().BeFalse("the two agree");
        one.GetProperty("gateOutcome").GetString().Should().Be("proceed");
        PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo).GetProperty("status").GetString().Should().Be("open");
        var story = PlanTreeRig.Item(answer, PlanTreeRig.Story);
        story.GetProperty("status").GetString().Should().Be("in-progress", "one task of two is done");
        var counts = story.GetProperty("counts");
        (counts.GetProperty("done").GetInt32(), counts.GetProperty("inProgress").GetInt32(), counts.GetProperty("open").GetInt32(), counts.GetProperty("total").GetInt32()).Should().Be((1, 0, 1, 2));
        var feature = PlanTreeRig.Item(answer, PlanTreeRig.Feature).GetProperty("counts");
        (feature.GetProperty("done").GetInt32(), feature.GetProperty("open").GetInt32(), feature.GetProperty("total").GetInt32()).Should().Be((1, 2, 3));
    }

    [Fact]
    public void WhenEveryTaskIsDone_TheStoryTheEpicTheEpochAndTheFeatureAreDone()
    {
        foreach (var (story, id) in new[] { (WorkPlan.Story, "t1-one"), (WorkPlan.Story, "t2-two"), ("epoch-1/e1-core/stories/s2-second", "t1-three") })
        {
            _rig.WriteTask(story, id, "status: done\n");
        }

        _rig.Round(PlanTreeRig.Story, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), session: "a");
        _rig.Round(PlanTreeRig.StoryTwo, "CodeReview", "good_enough", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(9), session: "b");

        var (_, answer, _) = _rig.Tree();

        foreach (var path in new[] { PlanTreeRig.TaskOne, PlanTreeRig.TaskTwo, PlanTreeRig.TaskThree, PlanTreeRig.Story, PlanTreeRig.StoryTwo, PlanTreeRig.Epic, PlanTreeRig.Epoch, PlanTreeRig.Feature })
        {
            PlanTreeRig.Item(answer, path).GetProperty("status").GetString().Should().Be("done", path);
        }
    }

    [Fact]
    public void SequenceJobSucceeded_GateProceed_JobFailed_TakesDoneAway_AndTheMarkSaysTheFileAndTheRuleDiffer()
    {
        _rig.WriteTask(WorkPlan.Story, "t1-one", "status: done\n");
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), id: "r-a");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8));
        _rig.Job(PlanTreeRig.TaskOne, "failed", PlanTreeRig.Stamp(9), PlanTreeRig.Stamp(12), id: "r-b");

        var one = Tree(PlanTreeRig.TaskOne);

        one.GetProperty("status").GetString().Should().Be("in-progress");
        one.GetProperty("statusReason").GetString().Should().Contain("failed");
        one.GetProperty("declaredStatus").GetString().Should().Be("done");
        one.GetProperty("statusMismatch").GetBoolean().Should().BeTrue("the file says done and the rule says in progress");
    }

    [Fact]
    public void SequenceGateProceed_ThenGateWithFindings_TakesDoneAway_AndAThirdRoundThatProceedsGivesItBack()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8));
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "revise", PlanTreeRig.Stamp(9), PlanTreeRig.Stamp(11));

        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("in-progress");

        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(12), PlanTreeRig.Stamp(14));

        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("done");
    }

    [Fact]
    public void AGreenTaskWithNoCodeGate_IsInProgressAndMarkedNotGated_AndAPlanGateIsNoCodeGate()
    {
        _rig.WriteTask(WorkPlan.Story, "t1-one", "status: done\n");
        _rig.Round(PlanTreeRig.TaskOne, "PlanReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));

        var one = Tree(PlanTreeRig.TaskOne);

        one.GetProperty("status").GetString().Should().Be("in-progress");
        one.GetProperty("notGated").GetBoolean().Should().BeTrue();
        PlanTreeRig.Item(_rig.Tree().Answer, PlanTreeRig.Story).GetProperty("counts").GetProperty("notGated").GetInt32().Should().Be(1);
    }

    [Fact]
    public void AGateOfTheStory_CoversATaskThatHasNone_AndANotReviewedGateIsMarked()
    {
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        _rig.Round(PlanTreeRig.Story, "CodeReview", "not_reviewed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8));

        var two = Tree(PlanTreeRig.TaskTwo);

        two.GetProperty("status").GetString().Should().Be("done");
        two.GetProperty("notReviewed").GetBoolean().Should().BeTrue("a gate that advanced without a review is never shown as a pass");
        two.GetProperty("gateOutcome").GetString().Should().Be("not_reviewed");
    }

    [Fact]
    public void WorkThatFinishesAfterAnOlderGate_LeavesTheTaskNotGated_UntilAGateIsResolvedAfterIt()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), id: "r-a");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8));
        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("done", "the gate was resolved after the work");

        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(10), PlanTreeRig.Stamp(20), id: "r-b");
        var after = Tree(PlanTreeRig.TaskOne);

        after.GetProperty("status").GetString().Should().Be("in-progress", "the work ended after the only gate, so no gate has covered it");
        after.GetProperty("notGated").GetBoolean().Should().BeTrue("the page says \"not gated\"");
        after.GetProperty("statusReason").GetString().Should().Contain("before");

        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(15), PlanTreeRig.Stamp(18), decided: PlanTreeRig.Stamp(25));
        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("done", "a round that ended before the work but was resolved after it covers it");
    }

    [Fact]
    public void ATaskDeclaredDone_ThatWasWorkedOnAfterItsStorysGate_IsNotGated()
    {
        _rig.WriteTask(WorkPlan.Story, "t1-one", "status: done\n");
        _rig.Round(PlanTreeRig.Story, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("done", "no work on the task is recorded after the story's gate");

        _rig.Cons(PlanTreeRig.TaskOne, PlanTreeRig.Stamp(10), PlanTreeRig.Stamp(12));
        var after = Tree(PlanTreeRig.TaskOne);

        after.GetProperty("status").GetString().Should().Be("in-progress");
        after.GetProperty("notGated").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public void AConsultationThatHasNotEnded_KeepsTheTaskNotGated_UntilItEndsAndALaterGateIsResolved()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), id: "r-a");
        _rig.Cons(PlanTreeRig.TaskOne, PlanTreeRig.Stamp(6), string.Empty, id: "c-open");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(10), PlanTreeRig.Stamp(12));
        var open = Tree(PlanTreeRig.TaskOne);

        open.GetProperty("status").GetString().Should().Be("in-progress", "a consultation that started before the gate and has not ended is work no gate has covered");
        open.GetProperty("notGated").GetBoolean().Should().BeTrue();
        open.GetProperty("statusReason").GetString().Should().Contain("has not ended");

        _rig.EndCons("c-open", PlanTreeRig.Stamp(20));
        var ended = Tree(PlanTreeRig.TaskOne);
        ended.GetProperty("status").GetString().Should().Be("in-progress", "the only gate was resolved before the consultation ended");
        ended.GetProperty("notGated").GetBoolean().Should().BeTrue();

        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(25), PlanTreeRig.Stamp(26));
        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("done", "a gate resolved after the consultation ended covers it");
    }

    [Fact]
    public void AJobOfAnotherRoleThatHasNotEnded_KeepsTheTaskNotGated()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), id: "r-a");
        _rig.Job(PlanTreeRig.TaskOne, "running", PlanTreeRig.Stamp(6), string.Empty, role: "tester", id: "r-open");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(10), PlanTreeRig.Stamp(12));
        var open = Tree(PlanTreeRig.TaskOne);

        open.GetProperty("status").GetString().Should().Be("in-progress");
        open.GetProperty("notGated").GetBoolean().Should().BeTrue("a job that has not ended is work the gate did not see");
    }

    [Fact]
    public void AGateThatWasNeverResolved_IsNotAnAdvance()
    {
        _rig.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), resolved: false);

        Tree(PlanTreeRig.TaskOne).GetProperty("status").GetString().Should().Be("in-progress");
    }

    [Fact]
    public void ReadingTheTree_WritesNoYamlFile_AndTheDatabaseIsNotChanged()
    {
        _rig.WriteTask(WorkPlan.Story, "t1-one", "status: done\n");
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        string Snapshot() => string.Join('\n', Directory.EnumerateFiles(_rig.FeatureFolder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Select(file => file + "|" + File.GetLastWriteTimeUtc(file).Ticks + "|" + File.ReadAllText(file).GetHashCode(StringComparison.Ordinal)));
        var before = Snapshot();
        var database = Path.Combine(_rig.Data, CoaiMcp.Store.RoundsDb.FileName);
        var databaseBefore = File.GetLastWriteTimeUtc(database).Ticks;

        var (code, _, err) = _rig.Tree();

        code.Should().Be(0, err);
        Snapshot().Should().Be(before, "the status is computed on read; coai writes no YAML file");
        File.GetLastWriteTimeUtc(database).Ticks.Should().Be(databaseBefore);
    }

    [Fact]
    public void TheTree_CarriesTheReportNumbersOfPlanReport_ForEveryItem()
    {
        _rig.Round(PlanTreeRig.TaskOne, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(10), tokensIn: 5, tokensOut: 2);
        _rig.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(15));

        var (_, tree, _) = _rig.Tree();
        var (_, report, _) = _rig.Report();

        foreach (var item in report.GetProperty("items").EnumerateArray())
        {
            var path = item.GetProperty("path").GetString()!;
            var mine = PlanTreeRig.Item(tree, path);
            mine.GetProperty("report").GetProperty("wallSeconds").GetDouble().Should().Be(item.GetProperty("wallSeconds").GetDouble(), path);
            mine.GetProperty("report").GetProperty("rounds").GetInt32().Should().Be(item.GetProperty("rounds").GetInt32(), path);
            mine.GetProperty("rollup").GetProperty("wallSeconds").GetDouble().Should().Be(item.GetProperty("rollup").GetProperty("wallSeconds").GetDouble(), path);
        }

        PlanTreeRig.Item(tree, PlanTreeRig.Story).GetProperty("rollup").GetProperty("wallSeconds").GetDouble().Should().Be(15 * 60);
    }
}
