using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t1 (<c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t1-run-state/task.yaml</c>): <see cref="WorkRunState"/> is pure. It holds the tasks of a graph with their states and takes the events that move them; an event that is not legal for a state is refused by name; a task
/// that does not merge blocks only its dependants (R2); <c>Next</c> is the table of R1; the outcome is done or partial, a cancel or a timeout leaves nothing begun (R9), and the lines 1 and 2 of "clean" hold for every way a run can end.
/// </summary>
public sealed class AWorkRunStateTests
{
    private const string Head0 = "0000000000000000000000000000000000000001";

    private static string N(string id) => WorkRunPlan.Node(id);

    private static IReadOnlySet<string> Nodes(params string[] nodes) => nodes.ToHashSet(StringComparer.Ordinal);

    private static WorkRunState Run(WorkRunPlan plan, params string[] merged) => WorkRunState.Start(plan.Graph(WorkRunPlan.Epoch), Nodes(merged), Head0);

    private static WorkRunState Apply(WorkRunState state, WorkEvent evt)
    {
        var moved = state.Apply(evt);
        moved.Should().BeOfType<WorkTransition.Moved>($"{evt.Name} must be legal here: {(moved as WorkTransition.Refused)?.Sentence}");

        return ((WorkTransition.Moved)moved).State;
    }

    private static WorkRunState Apply(WorkRunState state, params WorkEvent[] events) => events.Aggregate(state, Apply);

    private static WorkTransition.Refused Refused(WorkRunState state, WorkEvent evt)
    {
        var moved = state.Apply(evt);
        moved.Should().BeOfType<WorkTransition.Refused>($"{evt.Name} must not be legal here");

        return (WorkTransition.Refused)moved;
    }

    private static string StateOf(WorkRunState state, string id) => state.Task(N(id))!.State;

    private static WorkEvent.Started Start(string id) => new(N(id), "r20261201100000-" + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(id[..4])).ToLowerInvariant());

    private static WorkEvent[] ToLane(string id) => [Start(id), new WorkEvent.JobGreen(N(id)), new WorkEvent.GatePassed(N(id))];

    private static WorkEvent[] ToMerged(string id, string candidate) => [.. ToLane(id), new WorkEvent.Merged(N(id), candidate)];

    private static string Commit(char c) => new(c, 40);

    public static TheoryData<string, string> IllegalEvents()
    {
        // (state a task is in, event that is not legal there), each event by name
        var data = new TheoryData<string, string>();
        foreach (var state in new[] { S.Waiting, S.Running, S.Gate, S.Pending, S.Lane, S.Merged, S.Failed })
        {
            foreach (var evt in new[] { "started", "job-green", "gate-pending", "gate-passed", "merged", "ended", "no-slot" })
            {
                if (!Legal(state, evt))
                {
                    data.Add(state, evt);
                }
            }
        }

        return data;
    }

    private static bool Legal(string state, string evt) => evt switch
    {
        "started" => state == S.Waiting,
        "job-green" => state == S.Running,
        "gate-pending" => state == S.Gate,
        "gate-passed" => state is S.Gate or S.Pending,
        "merged" => state == S.Lane,
        "ended" => S.IsLive(state),
        "no-slot" => state == S.Running,
        _ => false,
    };

    /// <summary>A run with one task a that is brought to <paramref name="state"/>; the one task is never blocked by anything.</summary>
    private static WorkRunState InState(string state)
    {
        var run = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));

        return state switch
        {
            S.Waiting => run,
            S.Running => Apply(run, Start("t1-a")),
            S.Gate => Apply(run, Start("t1-a"), new WorkEvent.JobGreen(N("t1-a"))),
            S.Pending => Apply(run, Start("t1-a"), new WorkEvent.JobGreen(N("t1-a")), new WorkEvent.GatePending(N("t1-a"))),
            S.Lane => Apply(run, ToLane("t1-a")),
            S.Merged => Apply(run, ToMerged("t1-a", Commit('b'))),
            S.Failed => Apply(run, Start("t1-a"), new WorkEvent.Ended(N("t1-a"), S.Failed, "the job failed")),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
    }

    private static WorkEvent EventNamed(string name) => name switch
    {
        "started" => Start("t1-a"),
        "job-green" => new WorkEvent.JobGreen(N("t1-a")),
        "gate-pending" => new WorkEvent.GatePending(N("t1-a")),
        "gate-passed" => new WorkEvent.GatePassed(N("t1-a")),
        "merged" => new WorkEvent.Merged(N("t1-a"), Commit('c')),
        "ended" => new WorkEvent.Ended(N("t1-a"), S.CandidateRed, "red"),
        "no-slot" => new WorkEvent.NoSlot(N("t1-a")),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(IllegalEvents))]
    public void D1_AnEventThatIsNotLegalForTheStateOfATask_IsRefused_ByItsName(string state, string evt)
    {
        var run = InState(state);

        var refused = Refused(run, EventNamed(evt));

        refused.Event.Should().Be(evt);
        refused.Sentence.Should().NotBeEmpty();
        run.Tasks.Single().State.Should().Be(state, "a refused event changes nothing");
    }

    [Fact]
    public void D1_TheRecovery_MakesInterruptedEveryTaskThatIsNotAtAnEnd_AndKeepsTheIdOfItsChildJob()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3), ("t3-c", "[]", true, 3), ("t4-d", "[t1-a]", false, 3), ("t5-e", "[]", true, 3));
        var run = Run(plan);
        run = Apply(run, ToMerged("t1-a", Commit('1')));
        run = Apply(run, Start("t2-b"), Start("t3-c"));
        run = Apply(run, new WorkEvent.JobGreen(N("t3-c")), new WorkEvent.GatePending(N("t3-c")));
        var childOfB = run.Task(N("t2-b"))!.ChildJobId;
        var childOfC = run.Task(N("t3-c"))!.ChildJobId;

        var recovered = Apply(run, new WorkEvent.Recovered(new Dictionary<string, string> { [N("t2-b")] = "running", [N("t3-c")] = "succeeded" }));

        StateOf(recovered, "t1-a").Should().Be(S.Merged, "a task at an end is left as it is");
        new[] { "t2-b", "t3-c", "t4-d", "t5-e" }.Should().OnlyContain(id => StateOf(recovered, id) == S.Interrupted);
        recovered.Task(N("t2-b"))!.ChildJobId.Should().Be(childOfB);
        recovered.Task(N("t2-b"))!.Reason.Should().Contain(childOfB).And.Contain("running");
        recovered.Task(N("t3-c"))!.Reason.Should().Contain(childOfC).And.Contain("succeeded").And.Contain("pending");
        recovered.Task(N("t5-e"))!.Reason.Should().Contain("no child job");
        recovered.Outcome.Should().Be("lost");
        recovered.Head.Should().Be(Commit('1'));
        Refused(recovered, Start("t5-e")).Sentence.Should().Contain("over");
    }

    // ---------- d2: R2 ----------

    [Fact]
    public void D2_R2_ATaskThatFails_MakesBlocked_EveryTaskThatWaitsForIt_DirectlyOrThroughOthers_WithItsName()
    {
        // a <- c <- e, b alone, d alone
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[]", true, 3), ("t5-e", "[t3-c]", false, 3));
        var run = Apply(Run(plan), Start("t1-a"), Start("t2-b"));

        var after = Apply(run, new WorkEvent.Ended(N("t1-a"), S.Failed, "the job failed"));

        StateOf(after, "t1-a").Should().Be(S.Failed);
        foreach (var id in new[] { "t3-c", "t5-e" })
        {
            after.Task(N(id))!.State.Should().Be(S.Blocked);
            after.Task(N(id))!.Root.Should().Be(N("t1-a"), "it names the first task that did not merge");
            after.Task(N(id))!.Reason.Should().Contain(N("t1-a"));
        }

        StateOf(after, "t2-b").Should().Be(S.Running, "no other task changes");
        StateOf(after, "t4-d").Should().Be(S.Waiting);
        after.Next(2, 2).Select(task => task.Folder).Should().Equal("t4-d");
    }

    // ---------- d3: R1, Next ----------

    private static string[] Folders(WorkRunState run, int slots, int max) => [.. run.Next(slots, max).Select(task => task.Folder)];

    [Fact]
    public void D3_R1_ARandomWalk_NeverHasMoreThanMaxParallelRunning_AndANotParallelTaskIsAlwaysAlone()
    {
        var plan = WorkRunPlan.OneStory(
            ("t1-a", "[]", true, 5), ("t2-b", "[]", true, 4), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[]", false, 2), ("t5-e", "[t2-b]", false, 3), ("t6-f", "[t3-c,t5-e]", false, 3));
        var graph = plan.Graph(WorkRunPlan.Epoch);
        for (var seed = 1; seed <= 25; seed++)
        {
            var random = new Random(seed);
            var run = WorkRunState.Start(graph, Nodes(), Head0);
            var max = 1 + (seed % 3);
            var steps = 0;
            while (!run.IsOver && steps++ < 400)
            {
                foreach (var task in run.Next(max, max))
                {
                    run = Apply(run, Start(task.Folder));
                }

                run.Tasks.Count(t => t.State == S.Running).Should().BeLessThanOrEqualTo(max);
                foreach (var alone in graph.Tasks.Where(t => !t.Parallel && S.IsLive(run.Task(t.Node)!.State)))
                {
                    run.Tasks.Count(t => S.IsLive(t.State)).Should().Be(1, $"{alone.Folder} runs alone (seed {seed})");
                }

                var live = run.Tasks.Where(t => S.IsLive(t.State)).ToList();
                if (live.Count == 0)
                {
                    run.Next(max, max).Should().NotBeEmpty($"a run that is not over and has nothing live can go on (seed {seed})");

                    continue;
                }

                var one = live[random.Next(live.Count)];
                run = Apply(run, Advance(one, random));
            }

            run.IsOver.Should().BeTrue($"seed {seed} ends");
        }
    }

    private static WorkEvent Advance(WorkTaskState task, Random random) => task.State switch
    {
        S.Running => random.Next(5) == 0 ? new WorkEvent.Ended(task.Node, S.Failed, "x") : new WorkEvent.JobGreen(task.Node),
        S.Gate => random.Next(2) == 0 ? new WorkEvent.GatePending(task.Node) : new WorkEvent.GatePassed(task.Node),
        S.Pending => new WorkEvent.GatePassed(task.Node),
        _ => random.Next(4) == 0 ? new WorkEvent.Ended(task.Node, S.CandidateRed, "red") : new WorkEvent.Merged(task.Node, new string((char)('a' + random.Next(6)), 40)),
    };

    [Fact]
    public void D3_R8_ACoderJobThatEndsNoSlot_IsPutBackThreeTimes_AndTheFourthTimeTheTaskFailsAndBlocksItsDependants()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        var run = Run(plan);
        for (var time = 1; time <= WorkRunState.MostNoSlotRetries; time++)
        {
            run = Apply(run, Start("t1-a"), new WorkEvent.NoSlot(N("t1-a")));
            StateOf(run, "t1-a").Should().Be(S.Waiting, $"put back the {time}. time");
            run.Task(N("t1-a"))!.NoSlotRetries.Should().Be(time);
        }

        run = Apply(run, Start("t1-a"), new WorkEvent.NoSlot(N("t1-a")));

        StateOf(run, "t1-a").Should().Be(S.Failed);
        run.Task(N("t1-a"))!.Reason.Should().Contain("no-slot");
        StateOf(run, "t2-b").Should().Be(S.Blocked);
    }
}
