using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t3 (<c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t3-run-loop/task.yaml</c>; R1 to R3, R6, R8, R9, P3, P5, X-lane): the role work and the loop of a run. The repository, the lane, the files, the fence and the claim are real; the coder jobs (they make a real commit), the gate and the resolution are doubles,
/// because a model is not asked here. The killed run and its recovery are <see cref="AKilledRunIsRecoveredTests"/>.
/// </summary>
public sealed class AWorkRunTests
{
    private static string N(string id) => WorkRunPlan.Node(id);

    private static WorkRunPlan Four() =>
        WorkRunPlan.OneStory(("t1-a", "[]", true, 5), ("t2-b", "[]", true, 4), ("t3-c", "[t1-a]", false, 3), ("t4-d", "[]", false, 2));

    private static JsonElement ResultOf(RoleWorkOutcome outcome)
    {
        var text = outcome switch
        {
            RoleWorkOutcome.Succeeded done => done.ResultJson,
            RoleWorkOutcome.Failed { ResultJson: { } failed } => failed,
            _ => throw new InvalidOperationException($"the outcome {outcome} has no result"),
        };

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string StateIn(JsonElement result, string id) =>
        result.GetProperty("tasks").EnumerateArray().First(task => task.GetProperty("node").GetString() == N(id)).GetProperty("state").GetString()!;

    private static JsonElement TaskIn(JsonElement result, string id) => result.GetProperty("tasks").EnumerateArray().First(task => task.GetProperty("node").GetString() == N(id));

    // ---------- d1: the role ----------

    [Fact]
    public void D1_TheRoleWork_HasADescriptorWithNoRoute_AndADefaultOf480Minutes_InTheOneTable_AndIsNotCountedByTheCap()
    {
        var descriptor = RoleDescriptors.Find(RoleDescriptors.Shipped, "work");

        descriptor.Should().NotBeNull();
        descriptor!.RouteAs.Should().BeEmpty("the work role asks no model");
        descriptor.CreateWork().Should().BeOfType<WorkRunWork>();
        RoleTimeouts.DefaultMinutes("work").Should().Be(480);
        RoleTimeouts.DefaultMinutes("coder").Should().Be(60, "E4 s6 t3: the coder has its own row");
        new[] { "ba", "scout", "judge", "resolver", "probe" }.Should().OnlyContain(role => RoleTimeouts.DefaultMinutes(role) == RoleTimeouts.Others);
        HeavyRoles.CountsForTheCap("work").Should().BeFalse("a work job is not counted by COAI_ROLE_JOBS_MAX");
        HeavyRoles.HoldsASlot("work").Should().BeFalse("the run holds no slot for its life");
    }

    [Fact]
    public async Task D1_StartRoleWithTheRoleWork_IsRefusedWithTheNameOfTheRightTool_AndTheRunStartHasTheDefaultOf480()
    {
        using var data = TempDir.For("coai-work-start-");
        using var repo = TempDir.For("coai-work-repo-");
        var service = new RoleJobService(data.Path, name => name == "COAI_ROLE_LAUNCHER" ? "setsid" : null, Serilog.Core.Logger.None, _ => true) { Launcher = new DetachedLauncher(new PlanBindingRig.NothingStarted()) };

        var refused = JsonDocument.Parse(await service.StartAsync("work", repo.Path, "plan/epoch-1/epoch.yaml", null, null, null, null, TestContext.Current.CancellationToken)).RootElement;

        refused.GetProperty("error").GetString().Should().Contain("start_work").And.Contain("not started by start_role");
        Directory.Exists(Path.Combine(data.Path, "roles")).Should().BeFalse("no folder was made");

        var jobId = RoleJobIds.New(TimeProvider.System);
        var prepared = false;
        var started = JsonDocument.Parse(await service.StartWorkAsync(repo.Path, "plan/epoch-1/epoch.yaml", null, jobId, _ => prepared = true, TestContext.Current.CancellationToken)).RootElement;

        started.GetProperty("jobId").GetString().Should().Be(jobId, "the id the claim was written for");
        prepared.Should().BeTrue("the start wrote the run's files before the runner was launched");
        new RoleJobStore(data.Path, TimeProvider.System, Serilog.Core.Logger.None).Read(jobId)!.TimeoutMinutes.Should().Be(480);
        new RoleJobStore(data.Path, TimeProvider.System, Serilog.Core.Logger.None).Read(jobId)!.Role.Should().Be("work");
    }

    // ---------- d2: R1 ----------

    [Fact]
    public async Task D2_R1_FourTasks_AAndBParallel_CAfterA_DNotParallel_NeverMoreThanTwoLive_DAlone_CAfterAsMerge_AndAllMerge()
    {
        await using var rig = await WorkRunRig.CreateAsync(Four());
        rig.Coders.Delay = TimeSpan.FromMilliseconds(120);

        var outcome = await rig.RunAsync(TestContext.Current.CancellationToken);

        var result = ResultOf(outcome);
        result.GetProperty("outcome").GetString().Should().Be("done");
        outcome.Should().BeOfType<RoleWorkOutcome.Succeeded>();
        rig.Coders.MostLive.Should().BeLessThanOrEqualTo(2, "never more than two live coder jobs");
        var starts = rig.Coders.Starts.OrderBy(start => start.At).ToList();
        starts.Select(start => start.Node).Should().BeEquivalentTo([N("t1-a"), N("t2-b"), N("t3-c"), N("t4-d")]);
        starts.Single(start => start.Node == N("t4-d")).LiveBefore.Should().Be(0, "d is not parallel: it starts alone");
        starts.Single(start => start.Node == N("t3-c")).LiveBefore.Should().Be(0, "c is not parallel either");
        var merged = await rig.MergedAsync();
        merged.Should().BeEquivalentTo([N("t1-a"), N("t2-b"), N("t3-c"), N("t4-d")]);
        merged.ToList().IndexOf(N("t3-c")).Should().BeGreaterThan(merged.ToList().IndexOf(N("t1-a")), "c is merged after a");
        starts.Where(start => start.Node is "x").Should().BeEmpty();
    }

    [Fact]
    public async Task D2_R1_EveryCoderJobIsStartedWithTheIntegrationHeadAtThatMoment_AsItsBase()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3), ("t2-b", "[t1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);

        await rig.RunAsync(TestContext.Current.CancellationToken);

        var starts = rig.Coders.Starts.OrderBy(start => start.At).ToList();
        starts[0].Base.Should().Be(rig.Integration.B0);
        var afterFirst = await rig.Integration.Bed.GitAsync("rev-parse", $"{IntegratorRig.Branch}~1");
        starts[1].Base.Should().Be(afterFirst, "the second job started at the head the first merge made");
        starts[1].Base.Should().NotBe(rig.Integration.B0);
    }

    [Fact]
    public async Task D2_TheIdOfTheChildJob_IsInTheTasksFile_BeforeTheJobIsStarted()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        WorkTaskRecord? seen = null;
        rig.Coders.OnStart = (node, jobId) =>
        {
            seen = rig.Read().Tasks.Single(task => task.Node == node);

            return Task.CompletedTask;
        };

        await rig.RunAsync(TestContext.Current.CancellationToken);

        seen.Should().NotBeNull();
        seen!.ChildJobId.Should().Be(rig.Coders.JobOf(N("t1-a")), "written before the start");
        seen.State.Should().Be(S.Running);
    }

    [Fact]
    public async Task D2_AGreenJobGoesToTheGateThenTheLane_TheFirstMergeAfterAStartCostsNoCheckAndNoSecondRound_AndTheRecordIsTheJobs()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);

        await rig.RunAsync(TestContext.Current.CancellationToken);

        rig.Rounds.Calls.Should().ContainSingle("C2: no second round").Which.Again.Should().BeFalse();
        rig.Integration.Checker.Runs.Should().Be(0, "C2: the job's green record stands for the candidate's check id");
        var start = rig.Coders.Starts.Single();
        var head = (await rig.Integration.Bed.GitAsync("rev-parse", $"coder/{start.JobId}"));
        var inputs = await rig.Integration.Ids.InputsOfAsync(rig.Repo, head, start.Base);
        rig.Integration.Trees.Find(IntegratorRig.RepositoryId, CoaiMcp.Core.Toolchain.CheckId.Hash(inputs!))!.Source.Should().Be(GreenTrees.SourceJob);
    }

    [Fact]
    public async Task D2_AJobThatEndedGreenWithAnExcusedTest_WritesNoRecord_SoTheLaneChecksTheCandidate()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.CleanGreen = false;

        await rig.RunAsync(TestContext.Current.CancellationToken);

        rig.Integration.Checker.Runs.Should().Be(1, "no green record of the job: the candidate is checked");
        (await rig.MergedAsync()).Should().Equal(N("t1-a"));
    }

    // ---------- d2: another end, no slot, no room ----------

    [Fact]
    public async Task D2_AJobThatEndsAnotherWay_EndsItsTask_WithTheJobsStopWord_AndNoCoderIsHeldBack()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.End = (node, _) => node == N("t1-a") ? new CoderJobView(false, RoleJobStates.Failed, "checks-red", "the checks stayed red", string.Empty, string.Empty, string.Empty, false) : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Failed);
        TaskIn(result, "t1-a").GetProperty("stop").GetString().Should().Be("checks-red");
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("checks-red");
        StateIn(result, "t2-b").Should().Be(S.Merged);
        result.GetProperty("outcome").GetString().Should().Be("partial");
    }

    [Fact]
    public async Task D2_R8_AJobThatEndsNoSlot_IsStartedAgain_ThreeTimesAtMost_ThenItsTaskFails()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3), ("t2-b", "[t1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.End = (node, _) => node == N("t1-a") ? new CoderJobView(false, RoleJobStates.Failed, "no-slot", "no heavy slot was free", string.Empty, string.Empty, string.Empty, false) : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        rig.Coders.Starts.Count(start => start.Node == N("t1-a")).Should().Be(4, "the first start and three more");
        StateIn(result, "t1-a").Should().Be(S.Failed);
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("no-slot");
        StateIn(result, "t2-b").Should().Be(S.Blocked);
        TaskIn(result, "t2-b").GetProperty("blockedBy").GetString().Should().Be(N("t1-a"));
    }

    [Fact]
    public async Task D2_R8_AJobThatEndsNoSlotTwice_ThenWorks_IsMerged()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.End = (_, tries) => tries <= 2 ? new CoderJobView(false, RoleJobStates.Failed, "no-slot", "no heavy slot was free", string.Empty, string.Empty, string.Empty, false) : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        rig.Coders.Starts.Should().HaveCount(3);
        StateIn(result, "t1-a").Should().Be(S.Merged);
    }

    [Fact]
    public async Task D2_AStartThatIsRefusedForWantOfRoom_IsAskedAgain_AndIsNotATry()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Refusal = (_, tries) => tries <= 4 ? new CoderStart.RefusedNow("no free heavy slot: 2 of 2 are held") : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Merged, "four refusals for want of room are not four failed tries (R8 counts jobs that ended no-slot)");
        rig.Coders.Starts.Should().ContainSingle();
    }

    [Fact]
    public async Task D2_AStartThatIsRefusedForWantOfRoom_ShowsItsSentenceAsTheReasonInTheTaskFile_WhichWorkStatusReads()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Refusal = (_, _) => new CoderStart.RefusedNow("no free heavy slot: 2 of 2 are held");
        using var stop = new CancellationTokenSource();
        var run = rig.RunAsync(stop.Token);
        var reason = string.Empty;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (reason.Length == 0 && DateTime.UtcNow < until)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            if (rig.Read().Tasks.First(task => task.Node == N("t1-a")) is { State: S.Waiting } waiting)
            {
                reason = waiting.Reason;
            }
        }

        await stop.CancelAsync();
        await run;

        reason.Should().Be("no free heavy slot: 2 of 2 are held", "while the task waits for room, its file says why: work_status prints exactly this reason");
    }

    [Fact]
    public async Task D2_AStartThatIsRefusedForAnotherReason_EndsTheTask_WithItsSentence()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Refusal = (_, _) => new CoderStart.Refused("the task is not bound to an approved plan");

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Failed);
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("not bound to an approved plan");
        TaskIn(result, "t1-a").GetProperty("stop").GetString().Should().Be("start-refused");
    }

    // ---------- d3: R2, R3 ----------

    [Fact]
    public async Task D3_R2_ATaskThatFails_BlocksOnlyItsDependants_TheOthersMerge_AndTheRunEndsPartialWithOneNotice()
    {
        await using var rig = await WorkRunRig.CreateAsync(Four());
        rig.Coders.End = (node, _) => node == N("t1-a") ? new CoderJobView(false, RoleJobStates.Failed, "checks-red", "red", string.Empty, string.Empty, string.Empty, false) : null;

        var outcome = await rig.RunAsync(TestContext.Current.CancellationToken);

        var result = ResultOf(outcome);
        outcome.Should().BeOfType<RoleWorkOutcome.Succeeded>("the role job ends succeeded for done and partial");
        StateIn(result, "t1-a").Should().Be(S.Failed);
        StateIn(result, "t3-c").Should().Be(S.Blocked);
        TaskIn(result, "t3-c").GetProperty("blockedBy").GetString().Should().Be(N("t1-a"));
        StateIn(result, "t2-b").Should().Be(S.Merged);
        StateIn(result, "t4-d").Should().Be(S.Merged);
        result.GetProperty("outcome").GetString().Should().Be("partial");
        var notices = rig.Notices.Where(notice => notice.Code == ServerNoticeCodes.WorkRunPartial).ToList();
        notices.Should().ContainSingle("one notice work-run-partial");
        notices[0].Detail.Should().Contain("merged 2").And.Contain("failed 1").And.Contain("blocked 1");
    }

    [Fact]
    public async Task D3_R3_EveryLineOfClean_HoldsAtTheEndOfAPartialRun()
    {
        await using var rig = await WorkRunRig.CreateAsync(Four());
        rig.Coders.End = (node, _) => node == N("t1-a") ? new CoderJobView(false, RoleJobStates.Failed, "checks-red", "red", string.Empty, string.Empty, string.Empty, false) : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        // 1. every task has one end state and a reason
        result.GetProperty("tasks").EnumerateArray().Should().OnlyContain(task => S.IsEnd(task.GetProperty("state").GetString()!) && task.GetProperty("reason").GetString()!.Length > 0);
        // 2. the integration branch is at the last candidate that passed, and no half merge is anywhere
        var branch = await rig.BranchAsync();
        branch.Should().Be(result.GetProperty("head").GetString());
        (await rig.MergedAsync()).Should().BeEquivalentTo([N("t2-b"), N("t4-d")]);
        (await rig.Integration.Bed.GitAsync("status", "--porcelain")).Should().BeEmpty();
        // 3. no live coder job, no candidate worktree and no claim of the run is left
        rig.Coders.Live.Should().Be(0);
        (await rig.Integration.Bed.GitAsync("worktree", "list", "--porcelain")).Split('\n').Count(line => line.StartsWith("worktree ", StringComparison.Ordinal)).Should().Be(1, "only the main checkout");
        rig.Claim.Read(IntegratorRig.Branch).Should().BeOfType<ClaimRead.Absent>("the claim of the run is removed at its end");
        // 4. the pending resolutions that are still open stay in the run's folder (none here), 5. result.json holds the list, 6. a new client reads the same
        File.Exists(Path.Combine(rig.Folder, "result.json")).Should().BeTrue();
        JsonDocument.Parse(File.ReadAllText(Path.Combine(rig.Folder, "result.json"))).RootElement.GetProperty("outcome").GetString().Should().Be("partial");
        var again = rig.Read();
        again.Tasks.Select(task => (task.Node, task.State)).Should().Equal(result.GetProperty("tasks").EnumerateArray().Select(task => (task.GetProperty("node").GetString()!, task.GetProperty("state").GetString()!)));
        again.Run.Head.Should().Be(branch);
    }

    [Fact]
    public async Task D3_TheOpenPendingResolutions_StayInTheRunsFolder_AndInItsResult_WhenTheTaskEndsWithoutThem()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, tries, _) => Task.FromResult<SelfStep>(new SelfStep.Failed("the pending file could not be written"));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Failed);
        TaskIn(result, "t1-a").GetProperty("stop").GetString().Should().Be("resolution-failed");
        rig.Resolving.Calls.Count.Should().Be(WorkRunLoop.ResolutionTries, "a step that failed is looked at again, three times");
        rig.Pending.List().Pending.Should().ContainSingle("the open pending resolution stays");
        result.GetProperty("pending").EnumerateArray().Should().ContainSingle().Which.GetProperty("task").GetString().Should().Be(N("t1-a"));
    }

    private static async Task<TaskGateAnswer> FindingsAsync(WorkRunRig rig, TaskGateRequest request, int round = 1)
    {
        var commit = await rig.Integration.Bed.RefAsync($"refs/heads/coder/{request.JobId}");
        var tree = await rig.Integration.Bed.GitAsync("rev-parse", $"{commit}^{{tree}}");

        return new TaskGateAnswer(false, string.Empty, "s1", round, commit, tree, "revise", [new TaskGateFinding("f1", "major", "a finding", new string('a', 64))], ResolveAwaited: true, NoReviewerAnswered: false);
    }

    // ---------- d3: P3, P5 and the resolution ----------

    [Fact]
    public async Task D3_P3_ThePendingFile_IsOnTheDisk_BeforeTheResolutionIsAskedFor_AndTheTaskIsPending()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        string? stateThen = null;
        rig.Resolving.Script = (task, _, _) =>
        {
            stateThen = rig.Read().Tasks.Single(record => record.Node == task).State;

            return Task.FromResult<SelfStep>(new SelfStep.Closed(Record(task, ResolvedBy.GoodEnough), null));
        };

        await rig.RunAsync(TestContext.Current.CancellationToken);

        rig.Resolving.Calls.First().PendingFileThere.Should().BeTrue("the pending file is on the disk before the first wait");
        stateThen.Should().Be(S.Pending);
    }

    private static ResolutionRecord Record(string task, string by) =>
        new(task, 1, by, "2026-12-01T10:00:00.0000000+00:00", "coder/x", new string('a', 40), "s1", [], by == ResolvedBy.GoodEnough ? [new PendingFinding("f1", "major", "a finding", new string('a', 64))] : []);

    [Fact]
    public async Task D3_AGoodEnoughClose_GoesToTheLane_AndTheTaskMerges_WithTheOpenFindingsInItsNotes()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(new SelfStep.Closed(Record(task, ResolvedBy.GoodEnough), null, "the notice work-task-good-enough was not written"));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Merged);
        TaskIn(result, "t1-a").GetProperty("notes").EnumerateArray().Select(note => note.GetString()).Should().Contain(note => note!.Contains("good enough", StringComparison.Ordinal) && note.Contains("f1", StringComparison.Ordinal)).And.Contain(note => note!.Contains("was not written", StringComparison.Ordinal));
        result.GetProperty("notes").EnumerateArray().Select(note => note.GetString()).Should().Contain(note => note!.Contains("was not written", StringComparison.Ordinal), "the problem of the notice is kept in the run's notes, never dropped");
    }

    [Fact]
    public async Task D3_AFindingThatWasAccepted_AndTheGateDidNotAdvance_EndsTheTask_FindingsAccepted()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3), ("t2-b", "[t1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(new SelfStep.Closed(Record(task, ResolvedBy.Main) with { Decisions = [new ResolvedDecision("f1", "accept", string.Empty)] }, new TaskGateNext.FindingsAccepted([new TaskGateFinding("f1", "major", "a finding")])));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.FindingsAccepted);
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("f1").And.Contain("accepted");
        StateIn(result, "t2-b").Should().Be(S.Blocked);
        (await rig.MergedAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task D3_TheGateAsksForTheNextRound_AndTheRunResolvesItTheSameWay_ThenTheTaskMerges()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        var round = 0;
        rig.Rounds.Script = async (request, _) => ++round == 1 ? await FindingsAsync(rig, request) : null;
        rig.Resolving.Script = async (task, _, _) =>
        {
            var next = await rig.Rounds.RunRoundAsync(new TaskGateRequest(rig.Repo, rig.Coders.JobOf(task)!, rig.Integration.B0, "scope"), CancellationToken.None);

            return new SelfStep.Closed(Record(task, ResolvedBy.Resolver), new TaskGateNext.NextRound(next));
        };

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Merged);
        rig.Resolving.Calls.Should().ContainSingle("the next round had no findings: nothing more to resolve");
    }

    [Fact]
    public async Task D3_P5_NotReviewed_TheTaskGoesOn_AndItsRecordSaysNoReviewerAnswered()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) =>
        {
            var answered = await FindingsAsync(rig, request);

            return answered with { ResolveAwaited = false, NoReviewerAnswered = true, Verdict = "not_reviewed", Findings = [] };
        };

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Merged);
        TaskIn(result, "t1-a").GetProperty("notes").EnumerateArray().Select(note => note.GetString()).Should().Contain(note => note!.Contains("no reviewer answered", StringComparison.Ordinal));
    }

    [Fact]
    public async Task D3_AGateThatRefusesTheRound_EndsTheTask_GateRefused_WithTheGatesSentence()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = (_, _) => Task.FromResult<TaskGateAnswer?>(new TaskGateAnswer(true, "no reviewer is configured", string.Empty, 0, string.Empty, string.Empty, string.Empty, [], false, false));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.GateRefused);
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("no reviewer is configured");
    }

    // ---------- E5-S44 ----------

    public static TheoryData<string> CouldNotTell() => new() { "not-applied", "gone-without-a-record" };

    [Theory]
    [MemberData(nameof(CouldNotTell))]
    public async Task S44_AClosedStepWhoseNextIsNotApplied_OrAGonePendingFileWithNoRecord_IsNeverReadAsGoOnToTheLane_TheTaskEndsGateRefused_WithItsSentence(string how)
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3), ("t2-b", "[t1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(how == "not-applied"
            ? new SelfStep.Closed(Record(task, ResolvedBy.Main), new TaskGateNext.NotApplied("the session is at round 2, and the pending file is of round 1: the round of the pending file is over"))
            : new SelfStep.Gone());

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.GateRefused, "the run could not tell: it does not advance the task");
        TaskIn(result, "t1-a").GetProperty("stop").GetString().Should().Be("gate-unknown");
        TaskIn(result, "t1-a").GetProperty("reason").GetString().Should().Contain("could not tell").And.Contain("new gate round");
        (await rig.MergedAsync()).Should().BeEmpty("nothing was merged");
        (await rig.BranchAsync()).Should().Be(rig.Integration.B0, "the branch did not move");
        StateIn(result, "t2-b").Should().Be(S.Blocked);
    }

    [Fact]
    public async Task S44_AResolvedRecordThatNobodyFollowedUp_IsReadFromTheGatesOwnAnswer_AndItsDecisionsAreTheRecords()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        IReadOnlySet<string>? accepted = null;
        rig.Rounds.After = (_, ids) =>
        {
            accepted = ids;

            return new TaskGateNext.Advanced("PlanReview");
        };
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(new SelfStep.Closed(Record(task, ResolvedBy.Main) with { Decisions = [new ResolvedDecision("f1", "reject", "not a bug")] }, null));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "t1-a").Should().Be(S.Merged);
        accepted.Should().BeEmpty("a rejected finding is not accepted");
    }

    [Fact]
    public void D3_TheNoticeWorkRunPartial_IsOneForARun_AndHoldsTheCounts()
    {
        var notice = WorkNotices.RunPartial("r20261201100000-0a0b0c0d", new Dictionary<string, int> { ["merged"] = 2, ["failed"] = 1, ["blocked"] = 1 }, new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc));

        notice.Code.Should().Be("work-run-partial");
        notice.Subject.Should().Be("r20261201100000-0a0b0c0d");
        notice.Title.Should().Contain("2 task(s) did not merge");
        notice.Detail.Should().Be("blocked 1, failed 1, merged 2");
        ServerNoticeCodes.All.Should().Contain(ServerNoticeCodes.WorkRunPartial);
    }

    // ---------- d4: R6 and R9 ----------

    [Fact]
    public async Task D4_R6_ACancelOfTheRun_CancelsItsLiveCoderJobsAndItsLiveResolverJobsFirst_FreesItsClaim_AndEndsWithNothingBegun()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3), ("t3-c", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Hangs = _ => true;
        using var stop = new CancellationTokenSource();
        rig.Coders.OnStart = (_, _) =>
        {
            if (rig.Coders.Starts.Count == 2)
            {
                // two coders are live, and a resolver job of a third task is live too
                rig.Pending.Write(new PendingResolution(N("t3-c"), "coder/r20261201100000-aabbccdd", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "x", new string('a', 64))], "2026-12-01T10:00:00.0000000+00:00", new ResolverState([new ResolverAttempt("r20261201100001-11223344", "2026-12-01T10:00:00.0000000+00:00", string.Empty, string.Empty)], string.Empty, string.Empty)));
                stop.CancelAfter(TimeSpan.FromMilliseconds(100));
            }

            return Task.CompletedTask;
        };

        var outcome = await rig.RunAsync(stop.Token);

        outcome.Should().BeOfType<RoleWorkOutcome.Stopped>("the runner closes the job cancelled");
        rig.Coders.Cancelled.Should().HaveCount(2, "both live coder jobs were cancelled first");
        rig.ResolverJobs.Cancelled.Should().BeEquivalentTo(["r20261201100001-11223344"]);
        rig.Claim.Read(IntegratorRig.Branch).Should().BeOfType<ClaimRead.Absent>("the claim is freed");
        var read = rig.Read();
        read.Tasks.Should().OnlyContain(task => task.State == S.NotStarted && task.Reason.Length > 0);
        read.Run.End.Should().Be("cancelled");
        (await rig.BranchAsync()).Should().Be(rig.Integration.B0, "the integration branch is where the last advance left it");
        JsonDocument.Parse(File.ReadAllText(Path.Combine(rig.Folder, "result.json"))).RootElement.GetProperty("outcome").GetString().Should().Be("cancelled");
        rig.Pending.List().Pending.Should().ContainSingle("the open pending resolution stays");
    }

    [Fact]
    public async Task D5_R9_TheRunsClock_EndsTheRunWithTimeout_AndTheTasksNotBegunAreNotStarted()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[t1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Hangs = _ => true;
        using var stop = new CancellationTokenSource();
        rig.Coders.OnStart = (_, _) =>
        {
            rig.TimedOut = true;
            stop.CancelAfter(TimeSpan.FromMilliseconds(50));

            return Task.CompletedTask;
        };

        var outcome = await rig.RunAsync(stop.Token);

        outcome.Should().BeOfType<RoleWorkOutcome.Stopped>();
        rig.Read().Tasks.Should().OnlyContain(task => task.State == S.NotStarted);
        rig.Read().Run.End.Should().Be("timeout");
        JsonDocument.Parse(File.ReadAllText(Path.Combine(rig.Folder, "result.json"))).RootElement.GetProperty("outcome").GetString().Should().Be("timeout");
        rig.Coders.Cancelled.Should().ContainSingle();
    }

    // ---------- d5: the gate callback of the lane ----------

    [Fact]
    public async Task D5_TheGateCallbackOfTheIntegrator_RunsTheCodeRoundAgainOnTheCandidate_WithAgainAndTheIntegrationHeadAsBase_AndTheSameResolutionRoad()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        result.GetProperty("outcome").GetString().Should().Be("done");
        var calls = rig.Rounds.Calls.ToList();
        calls.Should().HaveCount(3, "task a: one round on its head; task b: one round on its head and one on its candidate");
        calls.Count(call => call.Again).Should().Be(1);
        var again = calls.Single(call => call.Again);
        var second = (await rig.MergedAsync())[1];
        again.JobId.Should().Be(rig.Coders.JobOf(second), "the task that was merged second was started from the old head: its candidate has a tree the round did not read");
        again.BaseSha.Should().Be(await rig.Integration.Bed.GitAsync("rev-parse", $"{IntegratorRig.Branch}~1"), "the base of the round on the candidate is the integration head B1");
        rig.Integration.Checker.Runs.Should().Be(1, "the candidate of the second task is checked once: the job's record is for the other base");
    }

    [Fact]
    public async Task D5_TheRoundOnTheCandidate_ThatIsNotResolved_EndsTheTaskWithItsStopWord()
    {
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 3), ("t2-b", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = (request, _) => request.Again ? Task.FromResult<TaskGateAnswer?>(new TaskGateAnswer(true, "the gate refuses a round on a commit it has seen", string.Empty, 0, string.Empty, string.Empty, string.Empty, [], false, false)) : Task.FromResult<TaskGateAnswer?>(null);

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        result.GetProperty("tasks").EnumerateArray().Select(task => task.GetProperty("state").GetString()).Should().BeEquivalentTo([S.Merged, S.GateRefused]);
        result.GetProperty("tasks").EnumerateArray().First(task => task.GetProperty("state").GetString() == S.GateRefused).GetProperty("reason").GetString().Should().Contain("gate-refused");
        (await rig.MergedAsync()).Should().HaveCount(1, "the candidate whose round was refused did not move the branch");
    }

    // ---------- the lane's ends ----------

    [Fact]
    public async Task D3_ACandidateThatIsRed_EndsItsTask_CandidateRed_AndTheBranchStays()
    {
        // each job is green alone with its own record; the candidate of whichever merges second is checked, and the checks are red
        var plan = WorkRunPlan.OneStory(("t1-a", "[]", true, 5), ("t2-b", "[]", true, 4));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Integration.Checker.ForcedState = "candidate-red";

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        // the first merge costs no check (its job record stands); the second candidate is checked and is red
        result.GetProperty("tasks").EnumerateArray().Select(task => task.GetProperty("state").GetString()).Should().BeEquivalentTo([S.Merged, S.CandidateRed]);
        result.GetProperty("outcome").GetString().Should().Be("partial");
        (await rig.MergedAsync()).Should().HaveCount(1);
    }

    // ---------- the work of the role: what it needs before the loop ----------

    private sealed class FakeRun(string folder, string dataDir, RoleJobRequest request) : IRoleRun
    {
        public RoleJobRequest Request => request;

        public string Folder => folder;

        public CoaiMcp.Runners.Processes.IProcessTracker Children => throw new NotSupportedException();

        public void Phase(string phase, int attempt)
        {
        }

        public RoleJobRecord Job { get; } = new() { JobId = request.JobId, Role = "work" };

        public string DataDir => dataDir;

        public Func<string, string?> Settings => _ => null;

        public Serilog.ILogger Log => Serilog.Core.Logger.None;

        public TimeProvider Clock => TimeProvider.System;

        public bool Notice(ServerNotice notice) => true;

        public bool Trying(string model) => true;

        public bool Attempted(RoleAttempt attempt) => true;

        public bool Repaired(int turns) => true;

        public bool StillWriter() => true;

        public RoleJobWrite Guarded(Action step) => new RoleJobWrite.Busy();

        public Task<RoleJobWrite> GuardedAsync(Func<Task> step) => Task.FromResult<RoleJobWrite>(new RoleJobWrite.Busy());
    }

    [Fact]
    public async Task D1_TheWorkOfTheRole_FailsWithAWord_WhenTheFilesTheStartWroteAreNotThere_OrThePlanAtTheStartCommitCannotBeRead()
    {
        await using var rig = await WorkRunRig.CreateAsync(WorkRunPlan.OneStory(("t1-a", "[]", true, 3)));
        var request = new RoleJobRequest { JobId = rig.Job.JobId, Role = "work", RepoPath = rig.Repo, TaskFile = "plan/epoch-1/epoch.yaml" };
        using var empty = TempDir.For("coai-work-nofiles-");

        var noFiles = await new WorkRunWork().RunAsync(new FakeRun(empty.Path, empty.Path, request), TestContext.Current.CancellationToken);
        var noPlan = await new WorkRunWork().RunAsync(new FakeRun(rig.Folder, rig.DataDir, request), TestContext.Current.CancellationToken);

        noFiles.Should().BeOfType<RoleWorkOutcome.Failed>().Which.Stop.Should().Be("work-run-record");
        noPlan.Should().BeOfType<RoleWorkOutcome.Failed>().Which.Stop.Should().Be("work-plan", "the made-up repository holds no plan folder at the start commit");
    }

    [Fact]
    public void D1_TheRunnerKeepsTheSettingsOfTheResolverClock_ForTheProcessOfTheRun()
    {
        var environment = new System.Collections.Hashtable { ["COAI_WORK_RESOLVER_SECONDS"] = "5", ["COAI_WORK_RESOLVE_GRACE_SECONDS"] = "0", ["SOME_SECRET_TOKEN"] = "x" };

        var captured = RoleRunEnvironment.Capture(environment);

        captured.Variables.Keys.Should().Contain(["COAI_WORK_RESOLVER_SECONDS", "COAI_WORK_RESOLVE_GRACE_SECONDS"]);
        captured.Variables.Keys.Should().NotContain("SOME_SECRET_TOKEN");
    }

    // ---------- E5-S43 ----------

    [Fact]
    public void S43_NoProductCallerUsesTheDoorsOfTheGateThatHaveNoRoundCheck()
    {
        var root = Path.Combine(RepoPaths.Root(), "src_mcp", "src");
        var callers = Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).Where(file => Path.GetFileName(file) != "TaskGate.cs").Select(file => (File: Path.GetFileName(file), Text: File.ReadAllText(file))).ToList();

        callers.Where(source => Regex.IsMatch(source.Text, @"\bIsAwaitingResolve\(")).Select(source => source.File).Should().BeEmpty("IsAwaitingResolve asks about any round");
        callers.Where(source => Regex.IsMatch(source.Text, @"\bgate\.ResolveAsync\(|\bGate\.ResolveAsync\(")).Select(source => source.File).Should().BeEmpty("TaskGate.ResolveAsync(…, next) has no round check");
        foreach (var source in callers)
        {
            foreach (Match call in Regex.Matches(source.Text, @"\.ResolveOnlyAsync\(([^;]*?)\);"))
            {
                Regex.Matches(call.Groups[1].Value, ",").Count.Should().BeGreaterThanOrEqualTo(4, $"{source.File}: ResolveOnlyAsync is called with the round of the pending file (five arguments)");
            }
        }

        // the companion: the scan sees the round-checked door where it is used
        callers.Should().Contain(source => source.File == "SelfResolution.cs" && source.Text.Contains(".ResolveOnlyAsync(repoPath, jobId, decisions, pending, ct)", StringComparison.Ordinal));
        callers.Should().Contain(source => source.File == "WorkRunLoop.cs" && source.Text.Contains("RunRoundAsync", StringComparison.Ordinal));
    }
}
