using System.Globalization;

namespace CoaiMcp.Core.Work;

/// <summary>The three states of a work item (<see cref="WorkTables.Statuses"/>), computed — never read from a file as the answer.</summary>
public enum WorkStatus
{
    Open,
    InProgress,
    Done,
}

/// <summary>One coder job of a task, as the rule reads it. <see cref="RecordId"/> orders jobs that ended at the same instant; <see cref="Ended"/> is null while the job has not ended.</summary>
public sealed record CoderJobFact(string RecordId, string State, DateTimeOffset? Ended);

/// <summary>
/// One code-gate round, as the rule reads it: its verdict (<c>proceed</c>, <c>revise</c>, <c>good_enough</c>, <c>not_reviewed</c>), whether the caller resolved it, and when it ended
/// (null: not yet). <see cref="RecordId"/> orders rounds that ended at the same instant, so an ordinal comparison must order it (the reader zero-pads a numeric id).
/// </summary>
public sealed record GateRoundFact(string RecordId, string Verdict, bool Resolved, DateTimeOffset? Ended)
{
    /// <summary>When the caller resolved the round: the latest time a finding of it was decided, and never before <see cref="Ended"/>. Null: only <see cref="Ended"/> is known.</summary>
    public DateTimeOffset? ResolvedAt { get; init; }
}

/// <summary>
/// Everything the rule needs to know about one task: what its file declares, its coder jobs, the code-gate rounds named for the task, for its story and for its epic, and whether ANY event
/// (a round, a consultation, a question, a job) names the task itself.
/// </summary>
public sealed record TaskFacts(
    string Declared, IReadOnlyList<CoderJobFact> CoderJobs, IReadOnlyList<GateRoundFact> TaskGates, IReadOnlyList<GateRoundFact> StoryGates,
    IReadOnlyList<GateRoundFact> EpicGates, bool HasEvents)
{
    /// <summary>
    /// When the last work on the task itself ended: the latest end of an event that names the task and is not a code-gate round — a job of any role, a consultation, a question, a round of another
    /// stage. It is the earliest time the task can have been marked done. Null: no such event has ended.
    /// </summary>
    public DateTimeOffset? LastWork { get; init; }

    /// <summary>
    /// Whether such an event has NOT ended (coai code gate on E5, 2026-12-06, finding 5): work that is still going on is later than every gate, so no gate covers the task until the work ends and a
    /// gate is resolved after it. <see cref="OpenSince"/> is the earliest start of such work, when it has one.
    /// </summary>
    public bool HasOpenWork { get; init; }

    /// <summary>The earliest start of the work on the task that has not ended, or null.</summary>
    public DateTimeOffset? OpenSince { get; init; }
}

/// <summary>
/// What the rule decided. <see cref="NotGated"/>: green and no code gate covers it. <see cref="NotReviewed"/>: the gate that advanced it ended <c>not_reviewed</c>, which is never shown as a pass.
/// <see cref="GateOutcome"/> is the verdict of the deciding gate round (empty when none); <see cref="GreenBy"/> is <c>coder-job</c>, <c>declared</c> or empty.
/// </summary>
public sealed record WorkTaskStatus(WorkStatus Status, bool NotGated, bool NotReviewed, string Reason, string GateOutcome, string GreenBy);

/// <summary>The counts of the tasks below an item; the item is done only when every one of them is.</summary>
public sealed record WorkProgress(int Done, int InProgress, int Open, int NotGated)
{
    public int Total => Done + InProgress + Open;

    /// <summary>All of a non-empty set done is done; any started task, or any done one, is in progress; otherwise open. An item with no task is open: all of nothing is no reason.</summary>
    public WorkStatus Status
    {
        get
        {
            if (Total > 0 && Done == Total)
            {
                return WorkStatus.Done;
            }

            return Done + InProgress > 0 ? WorkStatus.InProgress : WorkStatus.Open;
        }
    }
}

/// <summary>
/// The status of a work item, by ONE pure rule (epoch 4 E5 s1 t3; <c>v2/epoch-4/e5-features-page/SPEC.md</c> section B). It reads facts and decides; it opens no file and no database, and coai
/// writes no status into a YAML file — the answer is computed again each time the tree is read.
/// </summary>
/// <remarks>
/// <para><b>The unit is a story</b> (issue #1161: a story is the last level of a plan). The rule still says "task" for the unit it judges, as its names and the scheduler's persisted names do:
/// <c>--plan-tree</c> gives it a story, with the story's own gates as <see cref="TaskFacts.TaskGates"/>, no <see cref="TaskFacts.StoryGates"/> and its epic's as <see cref="TaskFacts.EpicGates"/>.</para>
/// <para>A task is <b>done</b> when it is green AND the code gate that covers it advanced. <b>Green</b> is decided by the LATEST coder job of the task (it ended <c>succeeded</c>); a task with no
/// coder job is green when its file declares <c>status: done</c>. The <b>gate</b> is the LATEST code-gate round of the nearest item that has one — the task, else its story, else its epic — and it
/// must have ended <c>proceed</c>, <c>good_enough</c> or <c>not_reviewed</c> AND have been resolved.</para>
/// <para><b>A gate covers only the work before it</b> (coai plan gate on E5, 2026-12-06): it covers the task only when it was resolved AFTER the task's last coder job ended and after the last other
/// work on the task itself ended (<see cref="TaskFacts.LastWork"/>, the earliest time the task can have been marked done). A gate that is not later than that work does not cover it, whatever it said:
/// the task is <c>in-progress</c>, marked not gated. Work that has NOT ended (<see cref="TaskFacts.HasOpenWork"/>: a job, a consultation or a question still running) is later than every gate, so the
/// task stays not gated until it ends and a gate is resolved after it. A file that declares done with no event of the task has no time; the gate covers it.</para>
/// <para><b>The latest one wins</b>, by the end time and then by the record id; a record that has not ended is later than every one that has. So a later failed job, or a later round with findings, takes
/// <c>done</c> away, and a later success or a later round that proceeds gives it back. Green with no gate at all is <c>in-progress</c>, marked not gated; any event on the task, or a declared
/// <c>in-progress</c>, is in progress; every other task is open.</para>
/// </remarks>
public static class WorkStatusRule
{
    /// <summary>The state of a coder job that ended well (<c>RoleJobStates.Succeeded</c> of the server, spelled out here because this project does not reference it).</summary>
    public const string JobSucceeded = "succeeded";

    private const string Done = "done";
    private const string InProgress = "in-progress";

    private static readonly string[] AdvancingVerdicts = ["proceed", "good_enough", "not_reviewed"];

    /// <summary>The status of one task.</summary>
    public static WorkTaskStatus Task(TaskFacts facts)
    {
        var job = Latest(facts.CoderJobs, one => one.Ended, one => one.RecordId);
        if (GreenBy(job, facts) is not { } greenBy)
        {
            return NotGreen(facts, job);
        }

        var gate = Latest(NearestGates(facts), one => one.Ended, one => one.RecordId);

        return Uncovered(gate, greenBy, facts) ?? Outcome(gate!, greenBy);
    }

    /// <summary>What made the task green — its latest coder job, which wins over its file, or with no coder job its declared <c>done</c> — or null when it is not green.</summary>
    private static string? GreenBy(CoderJobFact? job, TaskFacts facts)
    {
        if (job is not null)
        {
            return job.State == JobSucceeded ? "coder-job" : null;
        }

        return facts.Declared == Done ? "declared" : null;
    }

    /// <summary>When the task was last worked on: the latest end of its coder jobs and of its other work (<see cref="TaskFacts.LastWork"/>); null when nothing of it has a time.</summary>
    private static DateTimeOffset? LastWork(TaskFacts facts) =>
        facts.CoderJobs.Select(one => one.Ended).Append(facts.LastWork).OfType<DateTimeOffset>().Select(at => (DateTimeOffset?)at).Max();

    /// <summary>
    /// Whether <paramref name="gate"/> is older than the work: it was resolved (or, with no resolve time, it ended) at or before the time the task was last worked on. Such a gate does not cover the
    /// task, whatever it said. A round with no end is later than everything, so it is never older.
    /// </summary>
    private static bool OlderThanTheWork(GateRoundFact gate, DateTimeOffset? lastWork) =>
        lastWork is { } work && (gate.ResolvedAt ?? gate.Ended) is { } covered && covered <= work;

    private static string Utc(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    private static IReadOnlyList<GateRoundFact> NearestGates(TaskFacts facts)
    {
        if (facts.TaskGates.Count > 0)
        {
            return facts.TaskGates;
        }

        return facts.StoryGates.Count > 0 ? facts.StoryGates : facts.EpicGates;
    }

    /// <summary>A green task that no gate covers yet — there is none, work on it has not ended, or the gate is older than its last work — or null when the gate covers it.</summary>
    private static WorkTaskStatus? Uncovered(GateRoundFact? gate, string greenBy, TaskFacts facts)
    {
        if (gate is null)
        {
            return new WorkTaskStatus(WorkStatus.InProgress, true, false, "green, but no code gate has covered it yet", string.Empty, greenBy);
        }

        if (facts.HasOpenWork)
        {
            var since = facts.OpenSince is { } start ? $" that started at {Utc(start)}" : string.Empty;

            return new WorkTaskStatus(
                WorkStatus.InProgress, true, false,
                $"green, but work on it{since} has not ended (a job, a consultation, a question or a round of another stage); no gate covers it until that work ends and a later gate is resolved",
                string.Empty, greenBy);
        }

        return OlderGate(gate, greenBy, LastWork(facts));
    }

    private static WorkTaskStatus? OlderGate(GateRoundFact gate, string greenBy, DateTimeOffset? lastWork)
    {
        if (!OlderThanTheWork(gate, lastWork))
        {
            return null;
        }

        var covered = (gate.ResolvedAt ?? gate.Ended)!.Value;

        return new WorkTaskStatus(
            WorkStatus.InProgress, true, false, $"green, but the latest code gate round was resolved at {Utc(covered)}, before its last work ended at {Utc(lastWork!.Value)}; no gate covers that work yet",
            string.Empty, greenBy);
    }

    /// <summary>What the gate that covers a green task said: done when it advanced and was resolved.</summary>
    private static WorkTaskStatus Outcome(GateRoundFact gate, string greenBy)
    {
        if (!AdvancingVerdicts.Contains(gate.Verdict, StringComparer.Ordinal))
        {
            return new WorkTaskStatus(WorkStatus.InProgress, false, false, $"the latest code gate round ended '{gate.Verdict}', which does not advance the stage", gate.Verdict, greenBy);
        }

        if (!gate.Resolved)
        {
            return new WorkTaskStatus(WorkStatus.InProgress, false, false, $"the latest code gate round ended '{gate.Verdict}' and has not been resolved", gate.Verdict, greenBy);
        }

        return new WorkTaskStatus(WorkStatus.Done, false, gate.Verdict == "not_reviewed", string.Empty, gate.Verdict, greenBy);
    }

    private static WorkTaskStatus NotGreen(TaskFacts facts, CoderJobFact? job)
    {
        if (job is not null)
        {
            return new WorkTaskStatus(WorkStatus.InProgress, false, false, $"the latest coder job is {job.State}", string.Empty, string.Empty);
        }

        if (facts.Declared == InProgress)
        {
            return new WorkTaskStatus(WorkStatus.InProgress, false, false, "the file declares in-progress", string.Empty, string.Empty);
        }

        return facts.HasEvents
            ? new WorkTaskStatus(WorkStatus.InProgress, false, false, "a gate, a consultation or a job names the task, and it is not green", string.Empty, string.Empty)
            : new WorkTaskStatus(WorkStatus.Open, false, false, string.Empty, string.Empty, string.Empty);
    }

    /// <summary>The counts of the tasks' statuses, for the item above them.</summary>
    public static WorkProgress Count(IEnumerable<WorkTaskStatus> tasks)
    {
        var list = tasks.ToList();

        return new WorkProgress(
            list.Count(one => one.Status == WorkStatus.Done), list.Count(one => one.Status == WorkStatus.InProgress), list.Count(one => one.Status == WorkStatus.Open),
            list.Count(one => one.NotGated));
    }

    /// <summary>The spelling a file and the answer use: <c>open</c>, <c>in-progress</c>, <c>done</c>.</summary>
    public static string Name(WorkStatus status) => status switch
    {
        WorkStatus.Done => Done,
        WorkStatus.InProgress => InProgress,
        _ => "open",
    };

    /// <summary>The latest record: the greatest end time (no end is the greatest of all), then the greatest id by ordinal comparison; null for none.</summary>
    private static T? Latest<T>(IReadOnlyList<T> records, Func<T, DateTimeOffset?> ended, Func<T, string> id)
        where T : class =>
        records.Count == 0
            ? null
            : records.Aggregate((best, next) => Later(next, best, ended, id) ? next : best);

    private static bool Later<T>(T candidate, T best, Func<T, DateTimeOffset?> ended, Func<T, string> id)
    {
        var (a, b) = (ended(candidate) ?? DateTimeOffset.MaxValue, ended(best) ?? DateTimeOffset.MaxValue);

        return a != b ? a > b : string.CompareOrdinal(id(candidate), id(best)) > 0;
    }
}
