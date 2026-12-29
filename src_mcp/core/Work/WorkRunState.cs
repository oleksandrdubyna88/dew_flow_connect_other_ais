namespace CoaiMcp.Core.Work;

/// <summary>The states of a task of a run (epoch 3 E5 s5 t1; SPEC section D): five that are not at an end, and the nine end states.</summary>
public static class WorkTaskStates
{
    /// <summary>Not started: every edge may not be merged yet, or no slot was free.</summary>
    public const string Waiting = "waiting";

    /// <summary>Its coder job is live.</summary>
    public const string Running = "running";

    /// <summary>The coder job ended green and the code round runs.</summary>
    public const string Gate = "gate";

    /// <summary>The code round has findings that await their resolution.</summary>
    public const string Pending = "pending";

    /// <summary>The gate advanced; the task is in the lane (the candidate, its checks and the advance).</summary>
    public const string Lane = "lane";

    public const string Merged = "merged";
    public const string Failed = "failed";
    public const string Blocked = "blocked";
    public const string MergeConflict = "merge-conflict";
    public const string CandidateRed = "candidate-red";
    public const string FindingsAccepted = "findings-accepted";
    public const string GateRefused = "gate-refused";
    public const string NotStarted = "not-started";
    public const string Interrupted = "interrupted";

    /// <summary>The nine end states of SPEC section D.</summary>
    public static IReadOnlyList<string> EndStates { get; } = [Merged, Failed, Blocked, MergeConflict, CandidateRed, FindingsAccepted, GateRefused, NotStarted, Interrupted];

    /// <summary>The end states a task takes through <see cref="WorkEvent.Ended"/>: what its own job, gate or lane said.</summary>
    public static IReadOnlyList<string> OwnEnds { get; } = [Failed, MergeConflict, CandidateRed, FindingsAccepted, GateRefused];

    public static bool IsEnd(string state) => EndStates.Contains(state);

    /// <summary>Between the start of a task and its end: its coder job, its gate or its lane has it.</summary>
    public static bool IsLive(string state) => state is Running or Gate or Pending or Lane;
}

/// <summary>
/// One task of a run. <see cref="ChildJobId"/> is the coder job (empty before it was started; kept after it ended), <see cref="LastChildState"/> what the recovery or the loop last saw of it, <see cref="NoSlotRetries"/> how many times it was put back for <c>no-slot</c>, and
/// <see cref="Root"/> — for a blocked task — the first task that did not merge.
/// </summary>
public sealed record WorkTaskState(string Node, string State, string Reason, string ChildJobId, string LastChildState, int NoSlotRetries, string Root)
{
    public bool IsEnd => WorkTaskStates.IsEnd(State);
}

/// <summary>An event that moves a run (SPEC section D). Closed: the loop cannot invent one.</summary>
public abstract record WorkEvent
{
    private WorkEvent()
    {
    }

    /// <summary>The name a refusal quotes.</summary>
    public abstract string Name { get; }

    /// <summary>The task the event is about, or empty for an event of the whole run.</summary>
    public virtual string Task => string.Empty;

    /// <summary>A coder job was made for the task; its id was written down before the job started.</summary>
    public sealed record Started(string Node, string ChildJobId) : WorkEvent
    {
        public override string Name => "started";

        public override string Task => Node;
    }

    /// <summary>The coder job ended green: the task goes to its gate.</summary>
    public sealed record JobGreen(string Node) : WorkEvent
    {
        public override string Name => "job-green";

        public override string Task => Node;
    }

    /// <summary>The code round has findings that await their resolution.</summary>
    public sealed record GatePending(string Node) : WorkEvent
    {
        public override string Name => "gate-pending";

        public override string Task => Node;
    }

    /// <summary>The gate advanced: the task goes to the lane.</summary>
    public sealed record GatePassed(string Node) : WorkEvent
    {
        public override string Name => "gate-passed";

        public override string Task => Node;
    }

    /// <summary>The integration branch holds the candidate of the task.</summary>
    public sealed record Merged(string Node, string Candidate) : WorkEvent
    {
        public override string Name => "merged";

        public override string Task => Node;
    }

    /// <summary>The task ends, with one of <see cref="WorkTaskStates.OwnEnds"/> and a reason.</summary>
    public sealed record Ended(string Node, string State, string Reason) : WorkEvent
    {
        public override string Name => "ended";

        public override string Task => Node;
    }

    /// <summary>The coder job ended <c>no-slot</c> (R8): the task is put back in line, three times at most; after that it is <c>failed</c>.</summary>
    public sealed record NoSlot(string Node) : WorkEvent
    {
        public override string Name => "no-slot";

        public override string Task => Node;
    }

    /// <summary>The coder job of the task was REFUSED by the start (no room now: no free heavy slot, or not the memory for it) and no job was made: the task is put back in line, and this is not a try that counts (R8 counts the jobs that ended no-slot). <see cref="Reason"/> is the sentence of the refusal (no free slot, or not the memory): the waiting task keeps it as its reason, so a person who polls work_status sees why no coder starts; the next start clears it.</summary>
    public sealed record Requeued(string Node, string Reason) : WorkEvent
    {
        public override string Name => "requeued";

        public override string Task => Node;
    }

    /// <summary>The recovery of a run that died (plan gate F3): every task that is not at an end is <c>interrupted</c>. <see cref="ChildStates"/> is the last state of each child job the recovery saw, by task node.</summary>
    public sealed record Recovered(IReadOnlyDictionary<string, string> ChildStates) : WorkEvent
    {
        public override string Name => "recovered";
    }

    /// <summary>The run was cancelled (R6, R9).</summary>
    public sealed record Cancelled : WorkEvent
    {
        public override string Name => "cancelled";
    }

    /// <summary>The run's clock ended (R9).</summary>
    public sealed record TimedOut : WorkEvent
    {
        public override string Name => "timed-out";
    }

    /// <summary>The run stops for a reason of its own (<c>base-red</c>, <c>integration-moved</c>): no task goes on.</summary>
    public sealed record Stopped(string Word, string Reason) : WorkEvent
    {
        public override string Name => "stopped";
    }
}

/// <summary>What <see cref="WorkRunState.Apply"/> answers: the next state, or the refusal by name.</summary>
public abstract record WorkTransition
{
    private WorkTransition()
    {
    }

    public sealed record Moved(WorkRunState State) : WorkTransition;

    /// <summary>The event is not legal now. <see cref="Event"/> is its name; <see cref="Sentence"/> says which rule it broke. The state is not changed.</summary>
    public sealed record Refused(string Event, string Sentence) : WorkTransition;
}

/// <summary>
/// The states of the tasks of a run and the events that move them (epoch 3 E5 s5 t1; SPEC section D). Pure and never changed in place: <see cref="Apply"/> answers a new state or a refusal by name, and <see cref="Next"/> answers the tasks to start now.
/// </summary>
/// <remarks>
/// <para><b>A task that does not merge blocks only its dependants</b> (R2): when a task ends in a state other than merged, every task that waits for it — directly or through other tasks — and is not at an end becomes <c>blocked</c> with the name of the first task that did not merge. No other task changes.</para>
/// <para><b>The order and the rule of together</b> (R1, <see cref="Next"/>): the ready tasks come in the order of <see cref="WorkGraph.Ready"/>; a task starts only when <see cref="WorkGraph.MayRunTogether"/> holds with every task between its start and its end and with every task chosen before it; a <c>parallel: false</c> task
/// starts alone and, when it is the next in order, holds the rest back until the live tasks are over.</para>
/// <para><b>The outcome</b>: <c>running</c> while a task is not at an end; <c>done</c> when every task merged, else <c>partial</c>. A run that was cancelled or timed out makes every task that was not at an end <c>not-started</c> (R9); a run that stopped for its own reason does the same and says <c>failed</c>; a run that was recovered makes
/// them <c>interrupted</c> and says <c>lost</c>. Clean lines 1 and 2: once the run is over every task has one end state and a reason, and <see cref="Head"/> is the candidate of the last <c>merged</c> event — a task is merged only by that event, from the lane.</para>
/// </remarks>
public sealed class WorkRunState
{
    /// <summary>The most times a coder job that ended <c>no-slot</c> is started again (R8).</summary>
    public static readonly int MostNoSlotRetries = 3;

    private readonly WorkGraph _graph;
    private readonly IReadOnlyList<WorkTaskState> _tasks;
    private readonly IReadOnlySet<string> _outsideMerged;

    private WorkRunState(WorkGraph graph, IReadOnlyList<WorkTaskState> tasks, IReadOnlySet<string> outsideMerged, string head, string end, string stop)
    {
        _graph = graph;
        _tasks = tasks;
        _outsideMerged = outsideMerged;
        Head = head;
        End = end;
        Stop = stop;
    }

    /// <summary>The tasks, in the order of the plan.</summary>
    public IReadOnlyList<WorkTaskState> Tasks => _tasks;

    /// <summary>The integration head the state knows: the start commit, then the candidate of each <c>merged</c> event.</summary>
    public string Head { get; }

    /// <summary>Empty while the run goes on; else <c>cancelled</c>, <c>timeout</c>, <c>failed</c> or <c>lost</c>.</summary>
    public string End { get; }

    /// <summary>The stop word of a run that ended <c>failed</c> (<c>base-red</c>…); empty otherwise.</summary>
    public string Stop { get; }

    /// <summary>The outcome: <c>running</c>, <c>done</c>, <c>partial</c>, <c>cancelled</c>, <c>timeout</c>, <c>failed</c> or <c>lost</c>.</summary>
    public string Outcome => End.Length > 0 ? End : _tasks.Any(task => !task.IsEnd) ? "running" : _tasks.All(task => task.State == WorkTaskStates.Merged) ? "done" : "partial";

    /// <summary>Whether the run is over: every task is at an end.</summary>
    public bool IsOver => _tasks.All(task => task.IsEnd);

    /// <summary>The task <paramref name="node"/>, or null.</summary>
    public WorkTaskState? Task(string node) => _tasks.FirstOrDefault(task => task.Node == node);

    /// <summary>
    /// The state at the start of a run. <paramref name="merged"/> holds the task nodes the integration branch already holds (R5) — those of the scope start <c>merged</c>, and the others are the outside tasks that are merged; a scope task that waits for an outside task that is not in it starts <c>blocked</c> with
    /// the name of that task (G6), and so do the tasks that wait for it. <paramref name="head"/> is the start commit.
    /// </summary>
    public static WorkRunState Start(WorkGraph graph, IReadOnlySet<string> merged, string head)
    {
        var tasks = new List<WorkTaskState>();
        foreach (var task in graph.Stories)
        {
            if (merged.Contains(task.Node))
            {
                tasks.Add(new WorkTaskState(task.Node, WorkTaskStates.Merged, "already merged on the integration branch", string.Empty, string.Empty, 0, string.Empty));

                continue;
            }

            var outside = graph.Outside(task.Node).FirstOrDefault(wait => !merged.Contains(wait));
            tasks.Add(outside is null
                ? new WorkTaskState(task.Node, WorkTaskStates.Waiting, string.Empty, string.Empty, string.Empty, 0, string.Empty)
                : Blocked(task.Node, outside, "is outside the scope and is not merged"));
        }

        var outsideMerged = merged.Where(node => !graph.Contains(node)).ToHashSet(StringComparer.Ordinal);

        return new WorkRunState(graph, Spread(graph, tasks), outsideMerged, head, string.Empty, string.Empty);
    }

    /// <summary>The state as it was written down (<c>run.json</c> and the task files): a new process reads the same state.</summary>
    public static WorkRunState Restore(WorkGraph graph, IReadOnlySet<string> outsideMerged, IReadOnlyList<WorkTaskState> tasks, string head, string end, string stop) =>
        new(graph, [.. graph.Stories.Select(task => tasks.FirstOrDefault(known => known.Node == task.Node) ?? new WorkTaskState(task.Node, WorkTaskStates.Waiting, string.Empty, string.Empty, string.Empty, 0, string.Empty))], outsideMerged, head, end, stop);

    /// <summary>The outside tasks that were merged when the run started (they are not tasks of the scope).</summary>
    public IReadOnlySet<string> OutsideMerged => _outsideMerged;

    // ---------- Next ----------

    /// <summary>
    /// R1: the tasks to start now (<paramref name="freeSlots"/> heavy slots are free; at most <paramref name="maxParallel"/> tasks are running): the ready tasks that wait, in the order of the graph, each only when it may run together with every live task and every task chosen before it.
    /// Never more than <c>maxParallel</c> running, and a <c>parallel: false</c> task alone.
    /// </summary>
    public IReadOnlyList<WorkStory> Next(int freeSlots, int maxParallel)
    {
        var running = _tasks.Count(task => task.State == WorkTaskStates.Running);
        var room = Math.Min(freeSlots, maxParallel - running);
        if (End.Length > 0 || room <= 0)
        {
            return [];
        }

        var mergedNow = MergedSet();
        var live = _tasks.Where(task => WorkTaskStates.IsLive(task.State)).Select(task => task.Node).ToList();
        var chosen = new List<WorkStory>();
        foreach (var ready in _graph.Ready(mergedNow).Where(task => Task(task.Node)?.State == WorkTaskStates.Waiting))
        {
            if (chosen.Count >= room)
            {
                break;
            }

            var others = live.Concat(chosen.Select(task => task.Node)).ToList();
            if (others.All(other => _graph.MayRunTogether(ready.Node, other)))
            {
                chosen.Add(ready);
                if (!ready.Parallel)
                {
                    break;
                }

                continue;
            }

            if (!ready.Parallel)
            {
                // It starts alone, and it is next in order: nothing that comes after it goes first.
                break;
            }
        }

        return chosen;
    }

    private HashSet<string> MergedSet()
    {
        var merged = new HashSet<string>(_outsideMerged, StringComparer.Ordinal);
        foreach (var task in _tasks.Where(task => task.State == WorkTaskStates.Merged))
        {
            merged.Add(task.Node);
        }

        return merged;
    }

    // ---------- Apply ----------

    /// <summary>Applies an event. Answers the new state, or a refusal that names the event and the rule; the state is not changed either way.</summary>
    public WorkTransition Apply(WorkEvent evt)
    {
        if (End.Length > 0)
        {
            return Refuse(evt, $"the run is over ({End}); nothing moves any more");
        }

        return evt switch
        {
            WorkEvent.Started started => Start(started),
            WorkEvent.JobGreen green => Move(evt, green.Node, [WorkTaskStates.Running], WorkTaskStates.Gate),
            WorkEvent.GatePending pending => Move(evt, pending.Node, [WorkTaskStates.Gate], WorkTaskStates.Pending),
            WorkEvent.GatePassed passed => Move(evt, passed.Node, [WorkTaskStates.Gate, WorkTaskStates.Pending], WorkTaskStates.Lane),
            WorkEvent.Merged merged => Merge(merged),
            WorkEvent.Ended ended => EndOne(ended),
            WorkEvent.NoSlot noSlot => PutBack(noSlot),
            WorkEvent.Requeued requeued => Requeue(requeued),
            WorkEvent.Recovered recovered => EndRun("lost", string.Empty, WorkTaskStates.Interrupted, task => Recovered(task, recovered.ChildStates)),
            WorkEvent.Cancelled => EndRun("cancelled", string.Empty, WorkTaskStates.NotStarted, _ => "the run was cancelled before the task was done"),
            WorkEvent.TimedOut => EndRun("timeout", string.Empty, WorkTaskStates.NotStarted, _ => "the run's clock ended before the task was done"),
            WorkEvent.Stopped stopped when stopped.Word.Length > 0 && stopped.Reason.Length > 0 => EndRun("failed", stopped.Word, WorkTaskStates.NotStarted, _ => $"the run stopped ({stopped.Word}): {stopped.Reason}"),
            WorkEvent.Stopped => Refuse(evt, "a stop has a word and a reason"),
            _ => Refuse(evt, "this event is not known"),
        };
    }

    private WorkTransition Start(WorkEvent.Started started)
    {
        if (Task(started.Node) is not { } task)
        {
            return Refuse(started, $"'{started.Node}' is no task of this run");
        }

        if (task.State != WorkTaskStates.Waiting)
        {
            return Refuse(started, $"a task is started from waiting, and {started.Node} is {task.State}");
        }

        if (started.ChildJobId.Length == 0)
        {
            return Refuse(started, "the id of the child job is written down before the job is started: it is not empty");
        }

        if (!_graph.Ready(MergedSet()).Any(ready => ready.Node == started.Node))
        {
            return Refuse(started, $"{started.Node} waits for a task that is not merged");
        }

        var live = _tasks.Where(other => WorkTaskStates.IsLive(other.State)).Select(other => other.Node).ToList();
        if (live.FirstOrDefault(other => !_graph.MayRunTogether(started.Node, other)) is { } clash)
        {
            return Refuse(started, $"{started.Node} may not run together with {clash}: a task that is not parallel runs alone, and two tasks that share a file or a path never run together (the rule of together)");
        }

        return Replace(task with { State = WorkTaskStates.Running, ChildJobId = started.ChildJobId, Reason = string.Empty });
    }

    private WorkTransition Move(WorkEvent evt, string node, string[] from, string to)
    {
        if (Task(node) is not { } task)
        {
            return Refuse(evt, $"'{node}' is no task of this run");
        }

        return from.Contains(task.State)
            ? Replace(task with { State = to })
            : Refuse(evt, $"{node} is {task.State}; the event {evt.Name} is legal from {string.Join(" or ", from)}");
    }

    private WorkTransition Requeue(WorkEvent.Requeued requeued)
    {
        if (Task(requeued.Node) is not { } task)
        {
            return Refuse(requeued, $"'{requeued.Node}' is no task of this run");
        }

        return task.State == WorkTaskStates.Running
            ? Replace(task with { State = WorkTaskStates.Waiting, Reason = requeued.Reason })
            : Refuse(requeued, $"{requeued.Node} is {task.State}; the event {requeued.Name} is legal from {WorkTaskStates.Running}");
    }

    private WorkTransition Merge(WorkEvent.Merged merged)
    {
        if (Task(merged.Node) is not { } task)
        {
            return Refuse(merged, $"'{merged.Node}' is no task of this run");
        }

        if (task.State != WorkTaskStates.Lane)
        {
            return Refuse(merged, $"a task is merged from the lane, and {merged.Node} is {task.State}: no half merge");
        }

        if (merged.Candidate.Length == 0)
        {
            return Refuse(merged, "a merge names the candidate commit that the branch now holds");
        }

        return Replace(task with { State = WorkTaskStates.Merged, Reason = $"merged as {merged.Candidate}" }, head: merged.Candidate);
    }

    private WorkTransition EndOne(WorkEvent.Ended ended)
    {
        if (Task(ended.Node) is not { } task)
        {
            return Refuse(ended, $"'{ended.Node}' is no task of this run");
        }

        if (!WorkTaskStates.OwnEnds.Contains(ended.State))
        {
            return Refuse(ended, $"a task ends as {string.Join(", ", WorkTaskStates.OwnEnds)}; '{ended.State}' is not one of them (merged, blocked, not-started and interrupted have their own events)");
        }

        if (!WorkTaskStates.IsLive(task.State))
        {
            return Refuse(ended, $"{ended.Node} is {task.State}: only a task between its start and its end ends");
        }

        if (ended.Reason.Length == 0)
        {
            return Refuse(ended, "an end has a reason");
        }

        return Replace(task with { State = ended.State, Reason = ended.Reason });
    }

    private WorkTransition PutBack(WorkEvent.NoSlot noSlot)
    {
        if (Task(noSlot.Node) is not { } task)
        {
            return Refuse(noSlot, $"'{noSlot.Node}' is no task of this run");
        }

        if (task.State != WorkTaskStates.Running)
        {
            return Refuse(noSlot, $"{noSlot.Node} is {task.State}: only a running task can end for no slot");
        }

        return task.NoSlotRetries < MostNoSlotRetries
            ? Replace(task with { State = WorkTaskStates.Waiting, NoSlotRetries = task.NoSlotRetries + 1, LastChildState = "no-slot" })
            : Replace(task with { State = WorkTaskStates.Failed, Reason = $"the coder job ended no-slot {MostNoSlotRetries + 1} times; the task was put back {MostNoSlotRetries} times", LastChildState = "no-slot" });
    }

    private WorkTransition EndRun(string end, string stop, string state, Func<WorkTaskState, string> reasonOf)
    {
        var tasks = _tasks.Select(task => task.IsEnd ? task : task with { State = state, Reason = reasonOf(task), Root = string.Empty }).ToList();

        return new WorkTransition.Moved(new WorkRunState(_graph, tasks, _outsideMerged, Head, end, stop));
    }

    /// <summary>The recovery of the tasks of a run that died, with no graph (plan gate F3, step 3): every task that is not at an end is <c>interrupted</c>, with the id and the last state of its child job. The pure function that <see cref="WorkEvent.Recovered"/> applies.</summary>
    public static IReadOnlyList<WorkTaskState> Interrupt(IReadOnlyList<WorkTaskState> tasks, IReadOnlyDictionary<string, string> childStates) =>
        [.. tasks.Select(task => task.IsEnd ? task : task with { State = WorkTaskStates.Interrupted, Reason = Recovered(task, childStates), Root = string.Empty })];

    /// <summary>The reason a task is interrupted: where it was and what became of its child job.</summary>
    public static string Recovered(WorkTaskState task, IReadOnlyDictionary<string, string> childStates)
    {
        var last = childStates.GetValueOrDefault(task.Node, task.LastChildState);

        return task.ChildJobId.Length > 0
            ? $"the run died while the task was {task.State}; its child job {task.ChildJobId} was {(last.Length > 0 ? last : "not known")}"
            : $"the run died while the task was {task.State}; no child job had been made for it";
    }

    private WorkTransition Replace(WorkTaskState changed, string? head = null)
    {
        var tasks = _tasks.Select(task => task.Node == changed.Node ? changed : task).ToList();

        // A task that ended and did not merge blocks its dependants (R2).
        var spread = WorkTaskStates.IsEnd(changed.State) && changed.State != WorkTaskStates.Merged ? Spread(_graph, tasks) : tasks;

        return new WorkTransition.Moved(new WorkRunState(_graph, spread, _outsideMerged, head ?? Head, End, Stop));
    }

    private static WorkTaskState Blocked(string node, string root, string why) =>
        new(node, WorkTaskStates.Blocked, $"waits for {root}, which {why}", string.Empty, string.Empty, 0, root);

    /// <summary>R2: every task that is not at an end and waits — directly or through other tasks — for a task that is at an end and did not merge becomes blocked, with the name of the first task that did not merge. No other task changes.</summary>
    private static List<WorkTaskState> Spread(WorkGraph graph, IEnumerable<WorkTaskState> tasks)
    {
        var current = tasks.ToList();
        var changed = true;
        while (changed)
        {
            changed = false;
            for (var at = 0; at < current.Count; at++)
            {
                var task = current[at];
                if (task.IsEnd)
                {
                    continue;
                }

                var cause = graph.Waits(task.Node)
                    .Select(wait => current.FirstOrDefault(other => other.Node == wait))
                    .FirstOrDefault(other => other is { IsEnd: true, State: not WorkTaskStates.Merged });
                if (cause is null)
                {
                    continue;
                }

                var root = cause.State == WorkTaskStates.Blocked && cause.Root.Length > 0 ? cause.Root : cause.Node;
                current[at] = Blocked(task.Node, root, "did not merge");
                changed = true;
            }
        }

        return current;
    }

    private static WorkTransition Refuse(WorkEvent evt, string sentence) => new WorkTransition.Refused(evt.Name, sentence);
}
