using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t2, DoD d1 to d3 (R4, R5, G6; <c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t2-run-store-and-request/task.yaml</c>): <see cref="WorkRunRequest"/> refuses, before a job folder is made, a scope file that is not a node file of a plan, a plan that is not valid when it is read from git at the start commit, a
/// task of the scope that the binding rule does not bind (the task is named), and an integration branch that a worktree has checked out. The integration branch is <c>work/&lt;feature id&gt;/&lt;epoch id&gt;</c>, made at HEAD through the one function that writes refs when it is not there; the start commit is its head and the plan is read from it.
/// The tasks that are merged come from the branch; a scope task that waits for an outside task that is not merged starts blocked, with its name.
/// </summary>
[Collection("fakecli-env")]
public sealed class AWorkRunRequestTests
{
    private const string Branch = "refs/heads/work/demo/epoch-1";

    private const string Feature = "plan";

    private static string Task2 => PlanBindingRig.Story + "/tasks/t2-b/task.yaml";

    private static WorkRunRequest Request(PlanBindingRig rig)
    {
        var launcher = new ProcessLauncher();

        return new WorkRunRequest(new CandidateGit(launcher), new GitHistory(launcher), new SessionStore(rig.Data), _ => null);
    }

    private static CandidateGit Git => new(new ProcessLauncher());

    private static WorkRunPlanned Planned(WorkRunCheck check)
    {
        check.Should().BeOfType<WorkRunCheck.Planned>($"the request is fit: {(check as WorkRunCheck.Refused)?.Sentence}");

        return ((WorkRunCheck.Planned)check).Plan;
    }

    private static string Refusal(WorkRunCheck check)
    {
        check.Should().BeOfType<WorkRunCheck.Refused>();

        return ((WorkRunCheck.Refused)check).Sentence;
    }

    /// <summary>R4: a refusal makes no job folder, no run folder and no branch.</summary>
    private static async Task NothingMadeAsync(PlanBindingRig rig)
    {
        Directory.Exists(Path.Combine(rig.Data, "roles")).Should().BeFalse("no job folder was made");
        (await rig.GitOutAsync("branch", "--list", "work/*")).Should().BeEmpty("no integration branch was made by a refusal");
    }

    private static async Task AddSecondTaskAsync(PlanBindingRig rig, string dependsOn = "t1-a")
    {
        BaScenario.Write(rig.Repo, Task2, WorkPlanYaml.Task(new BaTask("t2-b", "Second", "code", 3, [dependsOn], false, ["src/b.cs"], [new BaDod("d1", "b works")], null)));
        await rig.CommitAsync("a second task");
    }

    // ---------- d1: the refusals ----------

    [Theory]
    [InlineData("plan/PLAN.md")]
    [InlineData("plan/feature.yaml")]
    [InlineData("plan/epoch-1/e1-core/stories/s1-first/tasks/t1-a/readme.md")]
    [InlineData("plan/e1-core/epic.yaml")]
    [InlineData("plan/epoch-1/e1-core/stories/s1-first/task.yaml")]
    [InlineData("plan/epoch-1/e1-core/tasks/t1-a/task.yaml")]
    [InlineData("epoch-1/epoch.yaml")]
    [InlineData("../outside/epoch-1/epoch.yaml")]
    [InlineData("/absolute/plan/epoch-1/epoch.yaml")]
    [InlineData("")]
    public async Task D1_R4_AScopeFileThatIsNotTheNodeFileOfAPlanInsideTheRepository_IsRefused_BeforeAnythingIsMade(string scopeFile)
    {
        using var folder = TempDir.For("coai-req-");
        var launcher = new ProcessLauncher();
        var request = new WorkRunRequest(new CandidateGit(launcher), new GitHistory(launcher), new SessionStore(folder.Path), _ => null);

        var check = await request.CheckAsync(folder.Path, scopeFile, TestContext.Current.CancellationToken);

        Refusal(check).Should().Match("*scopeFile*");
    }

    [Fact]
    public async Task D1_R4_ARepoPathThatIsNotAFolder_IsRefused_ByName()
    {
        using var folder = TempDir.For("coai-req-");
        var launcher = new ProcessLauncher();
        var request = new WorkRunRequest(new CandidateGit(launcher), new GitHistory(launcher), new SessionStore(folder.Path), _ => null);

        Refusal(await request.CheckAsync(Path.Combine(folder.Path, "nothing"), PlanBindingRig.TaskFile, TestContext.Current.CancellationToken)).Should().Contain("is not a folder");
    }

    [Fact]
    public async Task D1_R4_APlanThatIsNotValid_IsRefused_WhenItIsReadFromGitAtTheStartCommit_NotFromTheWorkingTree()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        BaScenario.Write(rig.Repo, PlanBindingRig.TaskFile, "id: wrong\n");
        await rig.CommitAsync("a task that breaks the plan");
        // the working tree is made valid again, and not committed: the request reads git
        BaScenario.Write(rig.Repo, PlanBindingRig.TaskFile, WorkPlanYaml.Task(new BaTask("t1-a", "Write the thing", "code", 4, [], false, ["src/thing.cs"], [new BaDod("d1", "the thing works")], null)));

        var sentence = Refusal(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken));

        sentence.Should().Contain("is not valid at the start commit").And.Contain("validate_work");
        await NothingMadeAsync(rig);
    }

    [Fact]
    public async Task D1_R4_ATaskThatTheBindingRuleDoesNotBind_IsRefused_AndTheTaskIsNamed()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await AddSecondTaskAsync(rig);

        var sentence = Refusal(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.Story + "/story.yaml", TestContext.Current.CancellationToken));

        sentence.Should().Contain(WorkRunPlan.Node("t1-a", "s1-first")).And.Contain("is not bound to an approved plan").And.Contain("the plan gate comes first");
        await NothingMadeAsync(rig);
    }

    [Fact]
    public async Task D1_R4_AnIntegrationBranchThatAWorktreeHasCheckedOut_IsRefused()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        using var elsewhere = TempDir.For("coai-req-wt-");
        // testsToDelete-exempt: raw-worktree — the folder is under this test's own TempDir, which removes it
        await rig.GitAsync("worktree", "add", "-q", "-b", "work/demo/epoch-1", elsewhere.At("wt"));

        var sentence = Refusal(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken));

        sentence.Should().Contain("is checked out in a worktree").And.Contain(Branch);
    }

    [Fact]
    public async Task D1_R4_AnIntegrationBranchThatTheMainCheckoutHasCheckedOut_IsRefused_AlsoWhenItHasNoCommitYet()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        using var elsewhere = TempDir.For("coai-req-wt-");
        // an unborn branch checked out in a worktree: it is not there as a ref, and a run would still move it under that worktree
        // testsToDelete-exempt: raw-worktree — the folder is under this test's own TempDir, which removes it
        await rig.GitAsync("worktree", "add", "-q", "--orphan", "-b", "work/demo/epoch-1", elsewhere.At("unborn"));

        Refusal(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken)).Should().Contain("is checked out in a worktree");
    }

    // ---------- d2: the integration branch and the start commit ----------

    [Fact]
    public async Task D2_TheIntegrationBranchIsWorkFeatureIdEpochId_MadeAtHeadWhenItIsNotThere_ThroughTheOneFunctionThatWritesRefs()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await rig.ApproveAsync();
        var head = await rig.HeadAsync();

        var planned = Planned(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken));

        planned.Branch.Should().Be(Branch);
        planned.FeatureId.Should().Be("demo");
        planned.EpochId.Should().Be("epoch-1");
        planned.BranchExists.Should().BeFalse();
        planned.StartCommit.Should().Be(head, "the branch is made at HEAD, so its head is HEAD");
        planned.ScopeNode.Should().Be(WorkRunPlan.Node("t1-a", "s1-first"));
        planned.FeatureFolder.Should().Be(Feature);
        planned.RepositoryId.Should().MatchRegex("^[0-9a-f]{16}$");
        planned.Graph.Tasks.Should().ContainSingle();
        (await rig.GitOutAsync("branch", "--list", "work/*")).Should().BeEmpty("the check itself makes nothing");

        (await Request(rig).MakeBranchAsync(planned, TestContext.Current.CancellationToken)).Should().BeEmpty();

        (await rig.GitOutAsync("rev-parse", Branch)).Should().Be(head);
        (await Request(rig).MakeBranchAsync(planned, TestContext.Current.CancellationToken)).Should().BeEmpty("making it again is not a fault: it is there");
        (await rig.GitOutAsync("reflog", "show", "--format=%gs", Branch)).Should().Contain("coai: the work scheduler's advance");
    }

    [Fact]
    public async Task D2_ThePlanIsReadFromTheStartCommit_AndFromNoOtherPlace()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await rig.ApproveAsync();
        // the working tree is broken and not committed: the plan is read from git
        BaScenario.Write(rig.Repo, PlanBindingRig.TaskFile, "id: dirty\n");
        var first = Planned(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken));
        BaScenario.Write(rig.Repo, PlanBindingRig.TaskFile, WorkPlanYaml.Task(new BaTask("t1-a", "Write the thing", "code", 4, [], false, ["src/thing.cs"], [new BaDod("d1", "the thing works")], null)));
        (await Request(rig).MakeBranchAsync(first, TestContext.Current.CancellationToken)).Should().BeEmpty();
        var start = await rig.HeadAsync();

        // HEAD moves on, and its plan is broken: the branch head is the start commit, so the plan is the old one
        BaScenario.Write(rig.Repo, PlanBindingRig.TaskFile, "id: broken\n");
        var moved = await rig.CommitAsync("HEAD moves on with a plan that does not validate");
        var second = Planned(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.TaskFile, TestContext.Current.CancellationToken));

        moved.Should().NotBe(start);
        second.BranchExists.Should().BeTrue();
        second.StartCommit.Should().Be(start, "the start commit is the head of the branch, not HEAD of the repository");
        second.HeadCommit.Should().Be(moved);
    }

    // ---------- d3: what is merged already, and the outside task ----------

    private static async Task<string> MergeAsync(PlanBindingRig rig, string node, string file)
    {
        var b1 = (await rig.GitOutAsync("rev-parse", Branch));
        await rig.GitAsync("checkout", "-q", "-b", "side-" + file.Replace('/', '-').Replace('.', '-'), b1);
        BaScenario.Write(rig.Repo, file, "work\n");
        var head = await rig.CommitAsync("task work " + file);
        await rig.GitAsync("checkout", "-q", "feature");
        var made = await Git.CandidateAsync(rig.Repo, b1, head, new CandidateTrailers(WorkRunRequest.TrailerOf(node), "r20261201100000-0a0b0c0d", "r20261201100000-0a0b0c0e"));
        made.Should().BeOfType<CandidateOutcome.Made>();
        (await Git.AdvanceAsync(rig.Repo, Branch, ((CandidateOutcome.Made)made).Commit, b1)).Should().BeOfType<AdvanceOutcome.Moved>();

        return ((CandidateOutcome.Made)made).Commit;
    }

    [Fact]
    public async Task D3_R5_TheTasksThatAreMergedAlready_ComeFromTheBranch_AndAreNeverStartedAgain()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        await AddSecondTaskAsync(rig);
        await rig.ApproveAsync();
        var first = Planned(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.Story + "/story.yaml", TestContext.Current.CancellationToken));
        await Request(rig).MakeBranchAsync(first, TestContext.Current.CancellationToken);
        var a = WorkRunPlan.Node("t1-a", "s1-first");
        var b = WorkRunPlan.Node("t2-b", "s1-first");
        first.Merged.Should().BeEmpty();

        var candidate = await MergeAsync(rig, a, "src/thing.cs");
        var second = Planned(await Request(rig).CheckAsync(rig.Repo, PlanBindingRig.Story + "/story.yaml", TestContext.Current.CancellationToken));

        second.Merged.Should().BeEquivalentTo([a], "the merge commit of coai holds the trailer Coai-Task");
        second.StartCommit.Should().Be(candidate);
        var state = WorkRunState.Start(second.Graph, second.Merged, second.StartCommit);
        state.Task(a)!.State.Should().Be(S.Merged);
        state.Task(b)!.State.Should().Be(S.Waiting);
        state.Next(2, 2).Select(task => task.Folder).Should().Equal("t2-b");
    }

    [Fact]
    public async Task D3_G6_AScopeTaskThatWaitsForAnOutsideTaskThatIsNotMerged_StartsBlocked_WithTheNameOfThatTask()
    {
        await using var rig = await PlanBindingRig.CreateAsync();
        BaScenario.Write(rig.Repo, "plan/epoch-1/e1-core/stories/s2-second/story.yaml", WorkPlanYaml.Story(new BaStory("s2-second", "Second story", ["s1-first"], [])));
        BaScenario.Write(rig.Repo, "plan/epoch-1/e1-core/stories/s2-second/tasks/t1-c/task.yaml", WorkPlanYaml.Task(new BaTask("t1-c", "Third", "code", 3, [], false, ["src/c.cs"], [new BaDod("d1", "c works")], null)));
        await rig.CommitAsync("a second story that waits for the first");
        await rig.ApproveAsync();

        var planned = Planned(await Request(rig).CheckAsync(rig.Repo, "plan/epoch-1/e1-core/stories/s2-second/story.yaml", TestContext.Current.CancellationToken));

        var outside = WorkRunPlan.Node("t1-a", "s1-first");
        var c = WorkRunPlan.Node("t1-c", "s2-second");
        planned.Graph.Outside(c).Should().Equal(outside);
        var state = WorkRunState.Start(planned.Graph, planned.Merged, planned.StartCommit);
        state.Task(c)!.State.Should().Be(S.Blocked);
        state.Task(c)!.Root.Should().Be(outside);
        state.Task(c)!.Reason.Should().Contain(outside);
    }

    [Fact]
    public void D3_ATrailerHoldsTheTaskNodeWithADotForEverySlash_AndReadsBackToTheNode()
    {
        var node = "epoch-3/e5-work-scheduler/s5-work-run/t2-run-store-and-request";

        WorkRunRequest.TrailerOf(node).Should().Be("epoch-3.e5-work-scheduler.s5-work-run.t2-run-store-and-request");
        CandidateGit.IsTrailerValue(WorkRunRequest.TrailerOf(node)).Should().BeTrue();
        WorkRunRequest.NodeOf(WorkRunRequest.TrailerOf(node)).Should().Be(node);
        PendingResolutions.IsTask(WorkRunRequest.NodeOf(WorkRunRequest.TrailerOf(node))).Should().BeTrue();
    }
}
