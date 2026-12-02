using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t4 (<c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t4-work-tools/task.yaml</c>): the tools <c>start_work</c>, <c>work_status</c> and <c>work_cancel</c> over <see cref="WorkService"/>. A fast start that checks the request, takes the claim and makes the job; a status that reads the files only and lists the pending resolutions; the cancel of E1;
/// <c>start_role</c> with the role work is refused with the name of <c>start_work</c>. The runner is never launched here (the job is made and its files written, as the start leaves them); the loop itself is <see cref="AWorkRunTests"/>.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheWorkToolsTests
{
    private const string Branch = "refs/heads/work/demo/epoch-1";

    private static readonly Func<string, string?> Settings = name => name switch
    {
        "COAI_ROLE_LAUNCHER" => "setsid",
        "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" => "1",
        _ => null,
    };

    private static string Epic => "plan/epoch-1/e1-core/epic.yaml";

    private static string Task2 => PlanBindingRig.Story + "/tasks/t2-b/task.yaml";

    private static (WorkService Work, RoleJobService Jobs) Make(PlanBindingRig rig, TimeProvider? clock = null)
    {
        var jobs = new RoleJobService(rig.Data, Settings, Serilog.Core.Logger.None, _ => true)
        {
            Launcher = new DetachedLauncher(new PlanBindingRig.NothingStarted()),
            Sessions = new SessionStore(rig.Data),
            Clock = clock ?? TimeProvider.System,
        };
        var work = new WorkService(rig.Data, Settings, Serilog.Core.Logger.None, _ => true, jobs, new SessionStore(rig.Data)) { Clock = clock ?? TimeProvider.System, CancelGrace = TimeSpan.FromMilliseconds(300) };

        return (work, jobs);
    }

    private static async Task<PlanBindingRig> ApprovedAsync()
    {
        var rig = await PlanBindingRig.CreateAsync();
        BaScenario.Write(rig.Repo, Task2, WorkPlanYaml.Task(new BaTask("t2-b", "Second", "code", 3, ["t1-a"], false, ["src/b.cs"], [new BaDod("d1", "b works")], null)));
        await rig.CommitAsync("a second task");
        await rig.ApproveAsync();

        return rig;
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Error(string json) => Parse(json).GetProperty("error").GetString()!;

    // ---------- d1: start_work ----------

    [Fact]
    public async Task D1_StartWork_ChecksTheRequest_TakesTheClaim_MakesTheJobOfTheRoleWork_AndAnswersTheWorkIdTheBranchAndTheTasksWithTheirFirstStates_InUnderTwoSeconds()
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);
        var clock = Stopwatch.StartNew();

        var answer = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken));

        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2), "with no recovery the start never waits for the runner: it answers fast");
        var workId = answer.GetProperty("workId").GetString()!;
        RoleJobIds.IsValid(workId).Should().BeTrue();
        answer.GetProperty("branch").GetString().Should().Be(Branch);
        answer.GetProperty("startCommit").GetString().Should().Be(await rig.HeadAsync());
        answer.GetProperty("timeoutMinutes").GetInt32().Should().Be(480);
        answer.GetProperty("tasks").EnumerateArray().Select(task => (task.GetProperty("node").GetString(), task.GetProperty("state").GetString()))
            .Should().Equal((WorkRunPlan.Node("t1-a", "s1-first"), S.Waiting), (WorkRunPlan.Node("t2-b", "s1-first"), S.Waiting));
        var job = rig.Jobs.Read(workId)!;
        job.Role.Should().Be("work");
        job.TimeoutMinutes.Should().Be(480);
        job.State.Should().BeOneOf(RoleJobStates.Queued, RoleJobStates.Starting);
        var files = new WorkRunStore(rig.Jobs.FolderOf(workId)!.Location).Read().Should().BeOfType<WorkRunRead.Found>().Subject;
        files.Run.Branch.Should().Be(Branch);
        files.Run.DataDir.Should().Be(rig.Data);
        files.Tasks.Should().HaveCount(2).And.OnlyContain(task => task.State == S.Waiting);
        (await rig.GitOutAsync("rev-parse", Branch)).Should().Be(await rig.HeadAsync(), "the integration branch was made at HEAD");
        var common = await new CoaiMcp.Runners.Worktrees.CandidateGit(new CoaiMcp.Runners.Processes.ProcessLauncher()).CommonGitDirAsync(rig.Repo);
        new BranchClaim(common.Value, TimeProvider.System).Read(Branch).Should().BeOfType<ClaimRead.Found>().Which.Claim.JobId.Should().Be(workId);
    }

    [Fact]
    public async Task D1_AnotherStart_OnTheSameBranch_IsRefused_WithTheClaimOfTheFirst()
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);
        var first = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;

        var refused = Error(await work.StartAsync(rig.Repo, PlanBindingRig.Story + "/story.yaml", null, null, TestContext.Current.CancellationToken));

        refused.Should().Contain("holds the integration branch").And.Contain(first).And.Contain(rig.Data);
        Directory.GetDirectories(Path.Combine(rig.Data, "roles", "jobs")).Should().ContainSingle("no second job was made");
    }

    [Fact]
    public async Task D1_ARequestThatIsRefused_MakesNoJobAndNoClaim_AndNoBranch()
    {
        await using var rig = await PlanBindingRig.CreateAsync(); // the plan is not approved: the binding refuses
        var (work, _) = Make(rig);

        var refused = Error(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken));

        refused.Should().Contain("is not bound to an approved plan");
        Directory.Exists(Path.Combine(rig.Data, "roles")).Should().BeFalse();
        (await rig.GitOutAsync("branch", "--list", "work/*")).Should().BeEmpty();
        Directory.Exists(Path.Combine(rig.Repo, ".git", "coai", "work-claims")).Should().BeFalse("no claim was taken");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    public async Task D1_MaxParallel_IsFrom1To3(int maxParallel)
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);

        Error(await work.StartAsync(rig.Repo, Epic, maxParallel, null, TestContext.Current.CancellationToken)).Should().Contain("maxParallel must be from 1 to 3");
        Error(await work.StartAsync(rig.Repo, Epic, null, 0, TestContext.Current.CancellationToken)).Should().Contain("timeoutMinutes must be from 1 to");
        Directory.Exists(Path.Combine(rig.Data, "roles")).Should().BeFalse();
    }

    [Fact]
    public async Task D1_R11_WhenTheClaimBelongsToARunThatIsDead_TheRecoveryRunsFirst_AndTheStartIsAcceptedAfterIt()
    {
        await using var rig = await ApprovedAsync();
        var clock = new WorkClock(DateTimeOffset.UtcNow);
        var (work, _) = Make(rig, clock);
        var first = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;
        // the first run's runner never took its lease and the grace of E1 has passed: it is dead
        clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(5));

        var second = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken));

        second.GetProperty("workId").GetString().Should().NotBe(first, "the start was accepted after the recovery");
        rig.Jobs.Read(first)!.State.Should().Be(RoleJobStates.Lost);
        new WorkRunStore(rig.Jobs.FolderOf(first)!.Location).Read().Should().BeOfType<WorkRunRead.Found>().Which.Tasks.Should().OnlyContain(task => task.State == S.Interrupted);
        var common = await new CoaiMcp.Runners.Worktrees.CandidateGit(new CoaiMcp.Runners.Processes.ProcessLauncher()).CommonGitDirAsync(rig.Repo);
        new BranchClaim(common.Value, clock).Read(Branch).Should().BeOfType<ClaimRead.Found>().Which.Claim.JobId.Should().Be(second.GetProperty("workId").GetString());
    }

    [Fact]
    public async Task D1_R12_ARecoveryWhoseStepFails_RefusesTheStart_WithTheNameOfTheStep_AndTheClaimStays()
    {
        await using var rig = await ApprovedAsync();
        var clock = new WorkClock(DateTimeOffset.UtcNow);
        var (work, _) = Make(rig, clock);
        var first = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;
        clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(5));
        File.WriteAllText(new WorkRunStore(rig.Jobs.FolderOf(first)!.Location).RunFile, "{ not json");

        var refused = Error(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken));

        refused.Should().Contain("step 0").And.Contain("The claim stays");
        var common = await new CoaiMcp.Runners.Worktrees.CandidateGit(new CoaiMcp.Runners.Processes.ProcessLauncher()).CommonGitDirAsync(rig.Repo);
        new BranchClaim(common.Value, clock).Read(Branch).Should().BeOfType<ClaimRead.Found>().Which.Claim.JobId.Should().Be(first);
        Directory.GetDirectories(Path.Combine(rig.Data, "roles", "jobs")).Should().ContainSingle("no new job was made");
    }

    // ---------- d2: work_status ----------

    [Fact]
    public async Task D2_WorkStatus_AnswersTheStateTheOutcomeTheHeadAndEachTask_FromTheFilesOnly_SoANewClientGetsTheSameAnswer()
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);
        var workId = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;
        var folder = rig.Jobs.FolderOf(workId)!.Location;
        var pending = new PendingResolutions(folder, TimeProvider.System);
        pending.Write(new PendingResolution(WorkRunPlan.Node("t1-a", "s1-first"), "coder/r20261201100000-aabbccdd", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "a finding", new string('b', 64))], "2026-12-01T10:00:00.0000000+00:00", ResolverState.None)).Should().BeEmpty();
        pending.Write(new PendingResolution(WorkRunPlan.Node("t2-b", "s1-first"), "coder/r20261201100001-aabbccdd", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "another", new string('b', 64))], "2026-12-01T10:00:00.0000000+00:00", ResolverState.None)).Should().BeEmpty();
        pending.Close(WorkRunPlan.Node("t2-b", "s1-first"), ResolvedBy.Main, [new ResolvedDecision("f1", "accept", string.Empty)], []).Should().BeOfType<CloseResult.Closed>();

        var first = await work.StatusAsync(workId, 0, TestContext.Current.CancellationToken);
        var again = await Make(rig).Work.StatusAsync(workId, 0, TestContext.Current.CancellationToken);

        again.Should().Be(first, "the answer comes from the files, so a new client reads the same");
        var status = Parse(first);
        status.GetProperty("outcome").GetString().Should().Be("running");
        status.GetProperty("head").GetString().Should().Be(await rig.HeadAsync());
        status.GetProperty("branch").GetString().Should().Be(Branch);
        status.GetProperty("tasks").EnumerateArray().Should().HaveCount(2).And.OnlyContain(task => task.GetProperty("state").GetString() == S.Waiting && task.GetProperty("reason").ValueKind == JsonValueKind.String);
        status.GetProperty("pending").EnumerateArray().Should().ContainSingle("the open pending resolutions of PendingResolutions.List").Which.GetProperty("findings").EnumerateArray().Should().ContainSingle().Which.GetProperty("id").GetString().Should().Be("f1");
        status.GetProperty("resolved").EnumerateArray().Should().ContainSingle().Which.GetProperty("by").GetString().Should().Be("main");
        status.GetProperty("slots").GetArrayLength().Should().Be(0);
        status.TryGetProperty("result", out _).Should().BeTrue();
    }

    [Fact]
    public async Task D2_WorkStatus_ReadsTheFilesOnly_ItRemovesNoPendingFile_ThatHasItsRecord()
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);
        var workId = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;
        var folder = rig.Jobs.FolderOf(workId)!.Location;
        var node = WorkRunPlan.Node("t1-a", "s1-first");
        var pending = new PendingResolutions(folder, TimeProvider.System);
        pending.Write(new PendingResolution(node, "coder/r20261201100000-aabbccdd", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "a finding", new string('b', 64))], "2026-12-01T10:00:00.0000000+00:00", ResolverState.None)).Should().BeEmpty();
        var seen = new PendingResolutions(folder, TimeProvider.System) { Step = step => { if (step == "record-written") throw new InvalidOperationException("the process ends here"); } };
        FluentActions.Invoking(() => seen.Close(node, ResolvedBy.Main, [], [])).Should().Throw<InvalidOperationException>();
        File.Exists(pending.PendingFile(node)).Should().BeTrue("both files are there: the process ended between the two steps");

        var status = Parse(await work.StatusAsync(workId, 0, TestContext.Current.CancellationToken));

        status.GetProperty("pending").GetArrayLength().Should().Be(0, "the round has its record: it is not pending");
        status.GetProperty("resolved").GetArrayLength().Should().Be(1);
        File.Exists(pending.PendingFile(node)).Should().BeTrue("a status reads the files and removes none");
    }

    [Fact]
    public async Task D2_WorkStatus_ForARunThatIsDeadAndStillHoldsItsClaim_RunsTheRecoveryFirst_AndShowsTheInterruptedTasks()
    {
        await using var rig = await ApprovedAsync();
        var clock = new WorkClock(DateTimeOffset.UtcNow);
        var (work, _) = Make(rig, clock);
        var workId = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;
        clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(5));

        var status = Parse(await work.StatusAsync(workId, 0, TestContext.Current.CancellationToken));

        status.GetProperty("state").GetString().Should().Be(RoleJobStates.Lost);
        status.GetProperty("outcome").GetString().Should().Be("lost");
        status.GetProperty("tasks").EnumerateArray().Should().OnlyContain(task => task.GetProperty("state").GetString() == S.Interrupted);
        var common = await new CoaiMcp.Runners.Worktrees.CandidateGit(new CoaiMcp.Runners.Processes.ProcessLauncher()).CommonGitDirAsync(rig.Repo);
        new BranchClaim(common.Value, clock).Read(Branch).Should().BeOfType<ClaimRead.Absent>("the recovery removed the claim");
        Parse(await work.StatusAsync(workId, 0, TestContext.Current.CancellationToken)).GetProperty("state").GetString().Should().Be(RoleJobStates.Lost, "a later look gives the same answer");
    }

    [Fact]
    public async Task D2_WorkStatus_RefusesBadInput_ByName()
    {
        await using var rig = await ApprovedAsync();
        var (work, jobs) = Make(rig);
        var scout = JsonDocument.Parse(await jobs.StartAsync("probe", rig.Repo, null, "succeed", null, null, null, null, TestContext.Current.CancellationToken)).RootElement.GetProperty("jobId").GetString()!;

        Error(await work.StatusAsync("r20261201100000-deadbeef", 0, TestContext.Current.CancellationToken)).Should().Contain("there is no work run");
        Error(await work.StatusAsync("../x", 0, TestContext.Current.CancellationToken)).Should().Contain("is not a work run id");
        Error(await work.StatusAsync(scout, 0, TestContext.Current.CancellationToken)).Should().Contain("job of the role 'probe'").And.Contain("role_status");
        Error(await work.StatusAsync(scout, 51, TestContext.Current.CancellationToken)).Should().Contain("maxSeconds must be from 0 to 50");
        Error(await work.StatusAsync(scout, -1, TestContext.Current.CancellationToken)).Should().Contain("maxSeconds must be from 0 to 50");
    }

    // ---------- d3: work_cancel, start_role ----------

    [Fact]
    public async Task D3_WorkCancel_IsTheCancelOfE1_ForTheRunsJob()
    {
        await using var rig = await ApprovedAsync();
        var (work, _) = Make(rig);
        var workId = Parse(await work.StartAsync(rig.Repo, Epic, null, null, TestContext.Current.CancellationToken)).GetProperty("workId").GetString()!;

        var cancelled = Parse(await work.CancelAsync(workId, TestContext.Current.CancellationToken));

        cancelled.GetProperty("jobId").GetString().Should().Be(workId);
        cancelled.GetProperty("state").GetString().Should().Be(RoleJobStates.Cancelled);
        cancelled.GetProperty("alreadyOver").GetBoolean().Should().BeFalse();
        File.Exists(rig.Jobs.FolderOf(workId)!.CancelFile).Should().BeTrue("the cancel of E1 writes the cancel file the run's runner looks for");
        Parse(await work.CancelAsync(workId, TestContext.Current.CancellationToken)).GetProperty("alreadyOver").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task D3_AnUnknownWorkId_AndTheIdOfAJobOfAnotherRole_AreRefused_ByName_AndStartRoleWithTheRoleWorkNamesStartWork()
    {
        await using var rig = await ApprovedAsync();
        var (work, jobs) = Make(rig);
        var probe = JsonDocument.Parse(await jobs.StartAsync("probe", rig.Repo, null, "succeed", null, null, null, null, TestContext.Current.CancellationToken)).RootElement.GetProperty("jobId").GetString()!;

        Error(await work.CancelAsync("r20261201100000-deadbeef", TestContext.Current.CancellationToken)).Should().Contain("there is no work run");
        Error(await work.CancelAsync(probe, TestContext.Current.CancellationToken)).Should().Contain("not a work run").And.Contain("'probe'");
        Error(await jobs.StartAsync("work", rig.Repo, Epic, null, null, null, null, null, TestContext.Current.CancellationToken)).Should().Contain("start_work");
        rig.Jobs.Read(probe)!.State.Should().NotBe(RoleJobStates.Cancelled, "a job of another role was not touched");
    }
}
