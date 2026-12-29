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

    // ---------- --plan-tree: the rule over the real tables ----------

    private JsonElement Tree(string path)
    {
        var (code, answer, err) = _rig.Tree();
        code.Should().Be(0, err);

        return PlanTreeRig.Item(answer, path);
    }
}
