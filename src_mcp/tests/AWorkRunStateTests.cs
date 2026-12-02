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

    // ---------- d1: the states, the events, purity, the refusals by name, the recovery ----------

    [Fact]
    public void D1_TheStateHoldsEveryTaskOfTheGraph_Waiting_InThePlansOrder_AndStartsAtTheStartCommit()
    {
        var state = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3)));

        state.Tasks.Select(task => (task.Node, task.State)).Should().Equal((N("t1-a"), S.Waiting), (N("t2-b"), S.Waiting));
        state.Head.Should().Be(Head0);
        state.Outcome.Should().Be("running");
        state.IsOver.Should().BeFalse();
    }

    [Fact]
    public void D1_ANamedSetOfStates_IsThereInOneTable_FiveLiveOnesAndNineEnds_InterruptedAmongThem()
    {
        S.EndStates.Should().BeEquivalentTo([S.Merged, S.Failed, S.Blocked, S.MergeConflict, S.CandidateRed, S.FindingsAccepted, S.GateRefused, S.NotStarted, S.Interrupted]);
        S.EndStates.Should().HaveCount(9);
        new[] { S.Waiting, S.Running, S.Gate, S.Pending, S.Lane }.Should().OnlyContain(state => !S.IsEnd(state));
        S.EndStates.Should().OnlyContain(state => S.IsEnd(state));
    }

    [Fact]
    public void D1_AnEventReturnsANewState_AndNeverChangesTheOldOne()
    {
        var before = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));
        var snapshot = before.Tasks.ToList();

        var after = Apply(before, Start("t1-a"));

        before.Tasks.Should().Equal(snapshot, "the first state is what it was");
        after.Should().NotBeSameAs(before);
        StateOf(before, "t1-a").Should().Be(S.Waiting);
        StateOf(after, "t1-a").Should().Be(S.Running);
        before.Apply(Start("t1-a")).Should().BeOfType<WorkTransition.Moved>("the same event on the same state gives the same answer");
    }

    [Fact]
    public void D1_ATaskGoesFromWaitingThroughRunningGatePendingAndLaneToMerged_AndTheHeadFollowsTheCandidate()
    {
        var state = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));
        var id = Start("t1-a").ChildJobId;

        state = Apply(state, Start("t1-a"));
        state.Task(N("t1-a"))!.ChildJobId.Should().Be(id, "the id of the child job is in the state from the start");
        state = Apply(state, new WorkEvent.JobGreen(N("t1-a")));
        StateOf(state, "t1-a").Should().Be(S.Gate);
        state = Apply(state, new WorkEvent.GatePending(N("t1-a")));
        StateOf(state, "t1-a").Should().Be(S.Pending);
        state = Apply(state, new WorkEvent.GatePassed(N("t1-a")));
        StateOf(state, "t1-a").Should().Be(S.Lane);
        state = Apply(state, new WorkEvent.Merged(N("t1-a"), Commit('a')));

        StateOf(state, "t1-a").Should().Be(S.Merged);
        state.Head.Should().Be(Commit('a'));
        state.Outcome.Should().Be("done");
    }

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
    public void D1_AnEventThatIsLegalForTheStateOfATask_IsTaken_ForEveryPairOfTheTable()
    {
        foreach (var state in new[] { S.Waiting, S.Running, S.Gate, S.Pending, S.Lane })
        {
            foreach (var evt in new[] { "started", "job-green", "gate-pending", "gate-passed", "merged", "ended", "no-slot" }.Where(evt => Legal(state, evt)))
            {
                InState(state).Apply(EventNamed(evt)).Should().BeOfType<WorkTransition.Moved>($"{evt} is legal for a task that is {state}");
            }
        }
    }

    [Fact]
    public void D1_AStartNeedsTheIdOfTheChildJob_AndAnEndNeedsAReasonAndAnEndStateOfItsOwn()
    {
        var run = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));
        Refused(run, new WorkEvent.Started(N("t1-a"), string.Empty)).Sentence.Should().Contain("id of the child job");

        var running = Apply(run, Start("t1-a"));
        Refused(running, new WorkEvent.Ended(N("t1-a"), S.Failed, string.Empty)).Sentence.Should().Contain("reason");
        foreach (var notOwn in new[] { S.Merged, S.Blocked, S.NotStarted, S.Interrupted, S.Running, "nonsense" })
        {
            Refused(running, new WorkEvent.Ended(N("t1-a"), notOwn, "x")).Event.Should().Be("ended");
        }
    }

    [Fact]
    public void D1_AnEventForATaskThatIsNotInTheRun_IsRefused_ByName()
    {
        var run = Run(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));

        Refused(run, new WorkEvent.JobGreen("epoch-1/e1-core/s1-first/t9-none")).Sentence.Should().Contain("t9-none");
        Refused(run, new WorkEvent.Started("epoch-1/e1-core/s1-first/t9-none", "r20261201100000-aaaaaaaa")).Event.Should().Be("started");
    }

    [Fact]
    public void D1_ATaskThatWaitsForAnotherIsNotStarted_AndTwoThatMayNotRunTogetherAreNeverBothLive()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3), ("t3-c", "[]", false, 3));
        var run = Run(plan);

        Refused(run, Start("t2-b")).Sentence.Should().Contain("waits for a task that is not merged");
        var running = Apply(run, Start("t1-a"));
        Refused(running, Start("t3-c")).Sentence.Should().Contain("together").And.Contain("t1-a");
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

    [Theory]
    [InlineData(S.MergeConflict)]
    [InlineData(S.CandidateRed)]
    [InlineData(S.FindingsAccepted)]
    [InlineData(S.GateRefused)]
    [InlineData(S.Failed)]
    public void D2_R2_EveryEndThatIsNotMerged_BlocksTheDependants_WhateverItsWord(string end)
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        var run = Apply(Run(plan), Start("t1-a"));

        var after = Apply(run, new WorkEvent.Ended(N("t1-a"), end, "because"));

        StateOf(after, "t1-a").Should().Be(end);
        StateOf(after, "t2-b").Should().Be(S.Blocked);
        after.Outcome.Should().Be("partial");
    }

    [Fact]
    public void D2_R2_AMergedTask_BlocksNothing_AndTheTasksThatWaitForItBecomeReady()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        var run = Apply(Run(plan), ToMerged("t1-a", Commit('d')));

        StateOf(run, "t2-b").Should().Be(S.Waiting);
        run.Next(2, 2).Select(task => task.Folder).Should().Equal("t2-b");
    }

    [Fact]
    public void D2_R2_ABlockedTask_BlocksItsOwnDependants_WithTheNameOfTheFirstTask_NotOfTheBlockedOne()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3), ("t3-c", "[t2-b]", false, 3), ("t4-d", "[t3-c]", false, 3));

        var after = Apply(Run(plan), Start("t1-a"), new WorkEvent.Ended(N("t1-a"), S.CandidateRed, "red"));

        new[] { "t2-b", "t3-c", "t4-d" }.Should().OnlyContain(id => after.Task(N(id))!.State == S.Blocked && after.Task(N(id))!.Root == N("t1-a"));
        after.IsOver.Should().BeTrue();
    }

    [Fact]
    public void D2_G6_AScopeTaskThatWaitsForAnOutsideTaskThatIsNotMerged_StartsBlocked_WithItsName_AndTheTasksBehindIt()
    {
        // the scope is the story s2; the story waits for the story s1 (G3), so every task of s2 waits for t1-outside, which is not merged
        var plan = new WorkRunPlan().WithEpic("e1-core", mvp: true)
            .WithStory("e1-core", "s1-first").WithTask("e1-core", "s1-first", "t1-outside", parallel: true)
            .WithStory("e1-core", "s2-second", "[s1-first]").WithTask("e1-core", "s2-second", "t1-in", parallel: true).WithTask("e1-core", "s2-second", "t2-after", "[t1-in]");
        var graph = plan.Graph("epoch-1/e1-core/s2-second");
        var outside = "epoch-1/e1-core/s1-first/t1-outside";

        var run = WorkRunState.Start(graph, Nodes(), Head0);

        run.Task("epoch-1/e1-core/s2-second/t1-in")!.State.Should().Be(S.Blocked);
        run.Task("epoch-1/e1-core/s2-second/t1-in")!.Root.Should().Be(outside);
        run.Task("epoch-1/e1-core/s2-second/t2-after")!.State.Should().Be(S.Blocked);
        run.Task("epoch-1/e1-core/s2-second/t2-after")!.Root.Should().Be(outside);
        run.Next(2, 2).Should().BeEmpty();

        var merged = WorkRunState.Start(graph, Nodes(outside), Head0);

        merged.Task("epoch-1/e1-core/s2-second/t1-in")!.State.Should().Be(S.Waiting, "an outside task that is merged blocks nothing");
        merged.Next(2, 2).Select(task => task.Folder).Should().Equal("t1-in");
    }

    [Fact]
    public void D2_R5_ATaskThatIsMergedAlready_StartsMerged_AndIsNeverStartedAgain()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));

        var run = Run(plan, N("t1-a"));

        StateOf(run, "t1-a").Should().Be(S.Merged);
        run.Task(N("t1-a"))!.Reason.Should().Contain("already merged");
        run.Next(2, 2).Select(task => task.Folder).Should().Equal("t2-b");
    }

    // ---------- d3: R1, Next ----------

    private static string[] Folders(WorkRunState run, int slots, int max) => [.. run.Next(slots, max).Select(task => task.Folder)];

    [Fact]
    public void D3_R1_FourTasks_AAndBParallel_CAfterA_DNotParallel_NeverMoreThanTwoRunning_DAlone_CAfterAsMerge()
    {
        // a and b parallel; c waits for a; d is not parallel
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 5), ("t2-b", "[]", true, 4), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[]", false, 2));
        var run = Run(plan);

        Folders(run, 2, 2).Should().Equal("t1-a", "t2-b");
        run = Apply(run, Start("t1-a"), Start("t2-b"));
        Folders(run, 2, 2).Should().BeEmpty("two are running: never more than two");
        run = Apply(run, new WorkEvent.JobGreen(N("t1-a")), new WorkEvent.GatePassed(N("t1-a")));
        Folders(run, 2, 2).Should().BeEmpty("c waits for a's merge, and d must run alone");
        run = Apply(run, new WorkEvent.Merged(N("t1-a"), Commit('1')));
        Folders(run, 2, 2).Should().BeEmpty("c is ready after a's merge, but it is not parallel and b is live, so it waits; d waits behind it");
        run = Apply(run, new WorkEvent.Ended(N("t2-b"), S.Failed, "x"));
        Folders(run, 2, 2).Should().Equal(["t3-c"], "c is next and starts alone");
        run = Apply(run, Start("t3-c"));
        Folders(run, 2, 2).Should().BeEmpty();
        run = Apply(run, new WorkEvent.JobGreen(N("t3-c")), new WorkEvent.GatePassed(N("t3-c")), new WorkEvent.Merged(N("t3-c"), Commit('2')));
        Folders(run, 2, 2).Should().Equal(["t4-d"], "d runs when nothing else of the run is live");
        run = Apply(run, Start("t4-d"));
        run.Tasks.Count(task => S.IsLive(task.State)).Should().Be(1);
    }

    public static TheoryData<int, int, string[]> FreeSlotsAndMaxParallel() => new()
    {
        { 0, 3, [] },
        { 1, 3, ["t1-a"] },
        { 2, 1, ["t1-a"] },
        { 2, 2, ["t1-a", "t2-b"] },
        { 3, 3, ["t1-a", "t2-b", "t3-c"] },
        { 3, 2, ["t1-a", "t2-b"] },
        { 5, 5, ["t1-a", "t2-b", "t3-c"] },
    };

    [Theory]
    [MemberData(nameof(FreeSlotsAndMaxParallel))]
    public void D3_R1_NextTakesAsManyAsTheSlotsAndMaxParallelAllow_InTheOrderOfTheGraph(int slots, int max, string[] expected)
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 5), ("t2-b", "[]", true, 4), ("t3-c", "[]", true, 3));

        Folders(Run(plan), slots, max).Should().Equal(expected);
    }

    [Fact]
    public void D3_R1_TheOrderIsTheLongestPathThatRemains_ThenTheHigherComplexity_ThenTheId()
    {
        // t1 has a long path behind it, t3 has more complexity, t2 and t4 tie on both and go by id
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 2), ("t2-b", "[]", true, 5), ("t3-c", "[t1-a]", false, 1), ("t4-d", "[t3-c]", false, 1), ("t5-e", "[]", true, 5));

        Folders(Run(plan), 3, 3).Should().Equal("t1-a", "t2-b", "t5-e");
    }

    [Fact]
    public void D3_R1_ATaskThatIsNotParallel_StartsAlone_AndTheOnesBehindItWaitForIt_WhenItIsNext()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 9), ("t2-b", "[]", true, 4), ("t3-c", "[]", true, 3));
        var run = Run(plan);

        Folders(run, 3, 3).Should().Equal("t1-a");
        run = Apply(run, Start("t1-a"));
        Folders(run, 2, 3).Should().BeEmpty("a runs alone: nothing else of the run is between its start and its end");
        run = Apply(run, new WorkEvent.JobGreen(N("t1-a")));
        Folders(run, 2, 3).Should().BeEmpty("a is still between its start and its end while its gate runs");
        run = Apply(run, new WorkEvent.GatePassed(N("t1-a")), new WorkEvent.Merged(N("t1-a"), Commit('3')));
        Folders(run, 3, 3).Should().Equal("t2-b", "t3-c");
    }

    [Fact]
    public void D3_R1_ANotParallelTaskThatIsNotNext_WaitsUntilTheLiveTasksAreOver_AndHoldsNothingBack_WhenItIsNotNext()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 9), ("t2-b", "[]", false, 4), ("t3-c", "[]", true, 3));
        var run = Run(plan);

        Folders(run, 3, 3).Should().Equal("t1-a");
        run = Apply(run, Start("t1-a"));
        Folders(run, 2, 3).Should().BeEmpty("b is next in order and starts alone, so c does not go before it");
        run = Apply(run, new WorkEvent.Ended(N("t1-a"), S.Failed, "x"));
        Folders(run, 3, 3).Should().Equal("t2-b");
    }

    [Fact]
    public void D3_G4_TwoParallelTasksThatShareAFile_NeverRunTogether_AndTheOneBehindThemMayStart()
    {
        var plan = new WorkRunPlan().WithEpic("e1-core", mvp: true).WithStory("e1-core", "s1-first").WithStory("e1-core", "s2-second")
            .WithTask("e1-core", "s1-first", "t1-a", parallel: true, complexity: 5, files: "\n  - src/shared.cs")
            .WithTask("e1-core", "s2-second", "t2-b", parallel: true, complexity: 4, files: "\n  - src/shared.cs")
            .WithTask("e1-core", "s1-first", "t3-c", parallel: true, complexity: 3, files: "\n  - src/other.cs");
        var run = WorkRunState.Start(plan.Graph(WorkRunPlan.Epoch), Nodes(), Head0);

        Folders(run, 3, 3).Should().Equal("t1-a", "t3-c");
    }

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

    [Fact]
    public void D3_R8_ARefusedStartForWantOfRoom_PutsTheTaskBackWithoutCountingATry_AndNeedsALiveTask()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3));
        var run = Apply(Run(plan), Start("t1-a"));

        var back = Apply(run, new WorkEvent.Requeued(N("t1-a"), "no free heavy slot: 2 of 2 are held"));

        StateOf(back, "t1-a").Should().Be(S.Waiting);
        back.Task(N("t1-a"))!.NoSlotRetries.Should().Be(0, "a start that was refused made no job: it is not one of the three tries of R8");
        Refused(Run(plan), new WorkEvent.Requeued(N("t1-a"), "no free heavy slot: 2 of 2 are held")).Event.Should().Be("requeued");
        Folders(back, 1, 1).Should().Equal("t1-a");
    }

    [Fact]
    public void D3_R8_ARequeuedTask_StoresTheRefusalSentenceAsItsReason_AndAStartClearsIt()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3));
        var run = Apply(Run(plan), Start("t1-a"));

        var back = Apply(run, new WorkEvent.Requeued(N("t1-a"), "no free heavy slot: 2 of 2 are held"));

        back.Task(N("t1-a"))!.Reason.Should().Be("no free heavy slot: 2 of 2 are held", "a person who polls work_status must see why no coder starts");
        Apply(back, Start("t1-a")).Task(N("t1-a"))!.Reason.Should().BeEmpty("a started task has no reason of waiting");
    }

    [Fact]
    public void D1_TheRecoveryOfTasksWithNoGraph_IsTheSamePureFunction_TheEventUses()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        var run = Apply(Run(plan), Start("t1-a"));
        var states = new Dictionary<string, string> { [N("t1-a")] = "running" };

        var byFunction = WorkRunState.Interrupt(run.Tasks, states);
        var byEvent = Apply(run, new WorkEvent.Recovered(states)).Tasks;

        byFunction.Should().Equal(byEvent);
    }

    // ---------- d4: the outcome, R9, the lines 1 and 2 of clean ----------

    [Fact]
    public void D4_TheOutcomeIsDone_WhenEveryTaskIsMerged_ElsePartial()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        var one = Apply(Run(plan), ToMerged("t1-a", Commit('1')));
        one.Outcome.Should().Be("running");

        Apply(one, ToMerged("t2-b", Commit('2'))).Outcome.Should().Be("done");
        Apply(one, Start("t2-b"), new WorkEvent.Ended(N("t2-b"), S.Failed, "x")).Outcome.Should().Be("partial");
        Run(plan, N("t1-a"), N("t2-b")).Outcome.Should().Be("done", "everything was merged already");
    }

    [Theory]
    [InlineData("cancelled")]
    [InlineData("timeout")]
    public void D4_R9_ACancelAndATimeout_MakeEveryTaskThatIsNotAtAnEnd_NotStarted(string how)
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[]", true, 3));
        var run = Apply(Run(plan), ToMerged("t1-a", Commit('1')));
        run = Apply(run, Start("t2-b"), Start("t4-d"));
        WorkEvent end = how == "cancelled" ? new WorkEvent.Cancelled() : new WorkEvent.TimedOut();

        var ended = Apply(run, end);

        StateOf(ended, "t1-a").Should().Be(S.Merged);
        new[] { "t2-b", "t3-c", "t4-d" }.Should().OnlyContain(id => StateOf(ended, id) == S.NotStarted);
        ended.Tasks.Where(task => task.State == S.NotStarted).Should().OnlyContain(task => task.Reason.Length > 0);
        ended.Outcome.Should().Be(how);
        Refused(ended, Start("t4-d")).Sentence.Should().Contain("over");
    }

    [Fact]
    public void D4_ARunThatStopsForItsOwnReason_LeavesNothingBegun_AndSaysFailedWithTheWord()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));

        var stopped = Apply(Run(plan), new WorkEvent.Stopped("base-red", "the start commit is red"));

        stopped.Outcome.Should().Be("failed");
        stopped.Stop.Should().Be("base-red");
        stopped.Tasks.Should().OnlyContain(task => task.State == S.NotStarted && task.Reason.Contains("base-red"));
        Refused(Run(plan), new WorkEvent.Stopped("base-red", string.Empty)).Event.Should().Be("stopped");
    }

    public static TheoryData<string> EveryWayARunEnds() => new() { "done", "partial", "cancelled", "timeout", "failed", "lost", "blocked-chain" };

    private static WorkRunState EndedBy(string way)
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[t2-b]", false, 3));
        var run = Run(plan);
        switch (way)
        {
            case "done":
                return Apply(run, [.. ToMerged("t1-a", Commit('1')), .. ToMerged("t2-b", Commit('2')), .. ToMerged("t3-c", Commit('3')), .. ToMerged("t4-d", Commit('4'))]);
            case "partial":
                return Apply(run, [.. ToMerged("t2-b", Commit('2')), .. ToMerged("t4-d", Commit('4')), Start("t1-a"), new WorkEvent.Ended(N("t1-a"), S.MergeConflict, "conflict in a.cs")]);
            case "blocked-chain":
                return Apply(run, Start("t1-a"), new WorkEvent.Ended(N("t1-a"), S.Failed, "failed"), Start("t2-b"), new WorkEvent.Ended(N("t2-b"), S.GateRefused, "refused"));
            case "cancelled":
                return Apply(Apply(run, ToMerged("t1-a", Commit('1'))), Start("t2-b"), new WorkEvent.Cancelled());
            case "timeout":
                return Apply(Apply(run, Start("t1-a")), new WorkEvent.TimedOut());
            case "failed":
                return Apply(run, new WorkEvent.Stopped("integration-moved", "the branch moved"));
            default:
                return Apply(Apply(run, ToMerged("t1-a", Commit('1'))), Start("t2-b"), new WorkEvent.Recovered(new Dictionary<string, string>()));
        }
    }

    [Theory]
    [MemberData(nameof(EveryWayARunEnds))]
    public void D4_CleanLine1_EveryEndStateOfARun_GivesEveryTaskOneEndStateAndAReason(string way)
    {
        var run = EndedBy(way);

        run.IsOver.Should().BeTrue();
        run.Tasks.Should().OnlyContain(task => S.IsEnd(task.State), "every task has one end state");
        run.Tasks.Should().OnlyContain(task => task.Reason.Length > 0, "and a reason");
        run.Tasks.Select(task => task.Node).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [MemberData(nameof(EveryWayARunEnds))]
    public void D4_CleanLine2_TheHeadIsTheCandidateOfTheLastMerge_AndATaskIsMergedOnlyByTheMergedEvent(string way)
    {
        var run = EndedBy(way);
        var merged = run.Tasks.Where(task => task.State == S.Merged).ToList();

        // every merged task says the candidate it was merged as, and the head is one of them (or the start commit when nothing merged)
        if (merged.Count == 0)
        {
            run.Head.Should().Be(Head0);
        }
        else
        {
            merged.Select(task => task.Reason).Should().Contain(reason => reason.EndsWith(run.Head, StringComparison.Ordinal));
        }

        run.Tasks.Where(task => task.State is S.Lane or S.Gate or S.Pending or S.Running).Should().BeEmpty("no half merge: nothing is left between its start and its end");
    }

    [Fact]
    public void D4_CleanLine2_TheHeadMovesOnlyWithAMerge_NotWithAnyOtherEvent()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        var run = Apply(Run(plan), ToLane("t1-a"));
        run.Head.Should().Be(Head0, "a task in the lane has not moved the branch");

        run = Apply(run, new WorkEvent.Ended(N("t1-a"), S.CandidateRed, "red"));
        run.Head.Should().Be(Head0, "a task that does not merge moves nothing");

        run = Apply(run, ToMerged("t2-b", Commit('9')));
        run.Head.Should().Be(Commit('9'));
    }

    [Fact]
    public void D4_ARestoredState_IsTheStateThatWasWrittenDown_SoANewProcessReadsTheSameState()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        var graph = plan.Graph(WorkRunPlan.Epoch);
        var run = Apply(WorkRunState.Start(graph, Nodes(), Head0), ToMerged("t1-a", Commit('5')));
        run = Apply(run, Start("t2-b"));

        var restored = WorkRunState.Restore(graph, run.OutsideMerged, run.Tasks, run.Head, run.End, run.Stop);

        restored.Tasks.Should().Equal(run.Tasks);
        restored.Head.Should().Be(run.Head);
        restored.Outcome.Should().Be(run.Outcome);
        restored.Apply(new WorkEvent.JobGreen(N("t2-b"))).Should().BeOfType<WorkTransition.Moved>();
    }
}
