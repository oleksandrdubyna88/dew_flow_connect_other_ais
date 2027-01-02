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
        WorkRunPlan.OneEpic(("s1-a", "[]", true, 5), ("s2-b", "[]", true, 4), ("s3-c", "[s1-a]", false, 3), ("s4-d", "[]", false, 2));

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

    [Fact]
    public async Task D2_TheIdOfTheChildJob_IsInTheTasksFile_BeforeTheJobIsStarted()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        WorkTaskRecord? seen = null;
        rig.Coders.OnStart = (node, jobId) =>
        {
            seen = rig.Read().Tasks.Single(task => task.Node == node);

            return Task.CompletedTask;
        };

        await rig.RunAsync(TestContext.Current.CancellationToken);

        seen.Should().NotBeNull();
        seen!.ChildJobId.Should().Be(rig.Coders.JobOf(N("s1-a")), "written before the start");
        seen.State.Should().Be(S.Running);
    }

    [Fact]
    public async Task D2_AGreenJobGoesToTheGateThenTheLane_TheFirstMergeAfterAStartCostsNoCheckAndNoSecondRound_AndTheRecordIsTheJobs()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", false, 3));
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
    public async Task ARunClearsTheOldGreenRecordsOfItsOwnRepository_AndNoOthers_BeforeItsBaseCheck()
    {
        await using var rig = await WorkRunRig.CreateAsync(WorkRunPlan.OneEpic(("s1-a", "[]", false, 3)), withBaseCheck: true);
        rig.Integration.Checker.ForcedState = CandidateChecksResult.Red;
        var old = RecordOf(rig, IntegratorRig.RepositoryId, 'a', days: 31);
        var young = RecordOf(rig, IntegratorRig.RepositoryId, 'b', days: 29);
        var another = RecordOf(rig, "fedcba9876543210", 'a', days: 31);

        var atTheCheck = Array.Empty<string>();
        rig.Integration.Checker.OnRun = _ =>
        {
            atTheCheck = [.. new[] { old, young, another }.Where(File.Exists)];

            return Task.CompletedTask;
        };

        (await rig.RunAsync(TestContext.Current.CancellationToken)).Should().BeOfType<RoleWorkOutcome.Failed>().Which.Stop.Should().Be("base-red");

        atTheCheck.Should().Equal([young, another], "the record older than 30 days is gone when the base check starts, and the old one of another repository stays");
    }

    private static string RecordOf(WorkRunRig rig, string repository, char letter, int days)
    {
        var inputs = new CoaiMcp.Core.Toolchain.CheckIdInputs(new string(letter, 40), new string('c', 40), new string('d', 64), CoaiMcp.Core.Toolchain.CheckId.FormatVersion);
        var path = rig.Integration.Trees.Record(repository, inputs, new string('e', 40), GreenTrees.SourceBase).Should().BeOfType<GreenWrite.Written>().Subject.Path;
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-days));

        return path;
    }

    [Fact]
    public async Task D2_AJobThatEndedGreenWithAnExcusedTest_WritesNoRecord_SoTheLaneChecksTheCandidate()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.CleanGreen = false;

        await rig.RunAsync(TestContext.Current.CancellationToken);

        rig.Integration.Checker.Runs.Should().Be(1, "no green record of the job: the candidate is checked");
        (await rig.MergedAsync()).Should().Equal(N("s1-a"));
    }

    // ---------- d2: another end, no slot, no room ----------

    [Fact]
    public async Task D2_AJobThatEndsAnotherWay_EndsItsTask_WithTheJobsStopWord_AndNoCoderIsHeldBack()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", true, 3), ("s2-b", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.End = (node, _) => node == N("s1-a") ? new CoderJobView(false, RoleJobStates.Failed, "checks-red", "the checks stayed red", string.Empty, string.Empty, string.Empty, false) : null;

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "s1-a").Should().Be(S.Failed);
        TaskIn(result, "s1-a").GetProperty("stop").GetString().Should().Be("checks-red");
        TaskIn(result, "s1-a").GetProperty("reason").GetString().Should().Contain("checks-red");
        StateIn(result, "s2-b").Should().Be(S.Merged);
        result.GetProperty("outcome").GetString().Should().Be("partial");
    }

    private static async Task<TaskGateAnswer> FindingsAsync(WorkRunRig rig, TaskGateRequest request, int round = 1)
    {
        var commit = await rig.Integration.Bed.RefAsync($"refs/heads/coder/{request.JobId}");
        var tree = await rig.Integration.Bed.GitAsync("rev-parse", $"{commit}^{{tree}}");

        return new TaskGateAnswer(false, string.Empty, "s1", round, commit, tree, "revise", [new TaskGateFinding("f1", "major", "a finding", new string('a', 64))], ResolveAwaited: true, NoReviewerAnswered: false);
    }

    private static ResolutionRecord Record(string task, string by) =>
        new(task, 1, by, "2026-12-01T10:00:00.0000000+00:00", "coder/x", new string('a', 40), "s1", [], by == ResolvedBy.GoodEnough ? [new PendingFinding("f1", "major", "a finding", new string('a', 64))] : []);

    [Fact]
    public async Task D3_AFindingThatWasAccepted_AndTheGateDidNotAdvance_EndsTheTask_FindingsAccepted()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", false, 3), ("s2-b", "[s1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(new SelfStep.Closed(Record(task, ResolvedBy.Main) with { Decisions = [new ResolvedDecision("f1", "accept", string.Empty)] }, new TaskGateNext.FindingsAccepted([new TaskGateFinding("f1", "major", "a finding")])));

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "s1-a").Should().Be(S.FindingsAccepted);
        TaskIn(result, "s1-a").GetProperty("reason").GetString().Should().Contain("f1").And.Contain("accepted");
        StateIn(result, "s2-b").Should().Be(S.Blocked);
        (await rig.MergedAsync()).Should().BeEmpty();
    }

    // ---------- E5-S44 ----------

    public static TheoryData<string> CouldNotTell() => new() { "not-applied", "gone-without-a-record" };

    [Theory]
    [MemberData(nameof(CouldNotTell))]
    public async Task S44_AClosedStepWhoseNextIsNotApplied_OrAGonePendingFileWithNoRecord_IsNeverReadAsGoOnToTheLane_TheTaskEndsGateRefused_WithItsSentence(string how)
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", false, 3), ("s2-b", "[s1-a]", false, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Rounds.Script = async (request, _) => await FindingsAsync(rig, request);
        rig.Resolving.Script = (task, _, _) => Task.FromResult<SelfStep>(how == "not-applied"
            ? new SelfStep.Closed(Record(task, ResolvedBy.Main), new TaskGateNext.NotApplied("the session is at round 2, and the pending file is of round 1: the round of the pending file is over"))
            : new SelfStep.Gone());

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        StateIn(result, "s1-a").Should().Be(S.GateRefused, "the run could not tell: it does not advance the task");
        TaskIn(result, "s1-a").GetProperty("stop").GetString().Should().Be("gate-unknown");
        TaskIn(result, "s1-a").GetProperty("reason").GetString().Should().Contain("could not tell").And.Contain("new gate round");
        (await rig.MergedAsync()).Should().BeEmpty("nothing was merged");
        (await rig.BranchAsync()).Should().Be(rig.Integration.B0, "the branch did not move");
        StateIn(result, "s2-b").Should().Be(S.Blocked);
    }

    // ---------- d4: R6 and R9 ----------

    [Fact]
    public async Task D4_R6_ACancelOfTheRun_CancelsItsLiveCoderJobsAndItsLiveResolverJobsFirst_FreesItsClaim_AndEndsWithNothingBegun()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", true, 3), ("s2-b", "[]", true, 3), ("s3-c", "[]", true, 3));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Coders.Hangs = _ => true;
        using var stop = new CancellationTokenSource();
        rig.Coders.OnStart = (_, _) =>
        {
            if (rig.Coders.Starts.Count == 2)
            {
                // two coders are live, and a resolver job of a third task is live too
                rig.Pending.Write(new PendingResolution(N("s3-c"), "coder/r20261201100000-aabbccdd", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "x", new string('a', 64))], "2026-12-01T10:00:00.0000000+00:00", new ResolverState([new ResolverAttempt("r20261201100001-11223344", "2026-12-01T10:00:00.0000000+00:00", string.Empty, string.Empty)], string.Empty, string.Empty)));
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
    public async Task D5_TheRoundOnTheCandidate_ThatIsNotResolved_EndsTheTaskWithItsStopWord()
    {
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", true, 3), ("s2-b", "[]", true, 3));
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
        var plan = WorkRunPlan.OneEpic(("s1-a", "[]", true, 5), ("s2-b", "[]", true, 4));
        await using var rig = await WorkRunRig.CreateAsync(plan);
        rig.Integration.Checker.ForcedState = "candidate-red";

        var result = ResultOf(await rig.RunAsync(TestContext.Current.CancellationToken));

        // the first merge costs no check (its job record stands); the second candidate is checked and is red
        result.GetProperty("tasks").EnumerateArray().Select(task => task.GetProperty("state").GetString()).Should().BeEquivalentTo([S.Merged, S.CandidateRed]);
        result.GetProperty("outcome").GetString().Should().Be("partial");
        (await rig.MergedAsync()).Should().HaveCount(1);
    }
}
