using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ground of the integrator suite (epoch 3 E5 s3 t4): a made-up repository whose base B0 holds a toolchain file (no step is ever run here; the id of the checks needs the file), an integration branch <c>work/f/e</c> at B0, tasks that are branches of B0 with a job's green record for their heads, and the doubles of
/// the three seams — the checker (which checks by reading what is in the candidate), the fence and the gate. The merge, the refs, the check ids and the records are real.
/// </summary>
internal sealed class IntegratorRig : IAsyncDisposable
{
    public const string Branch = "refs/heads/work/f/e";

    public const string RepositoryId = "0123456789abcdef";

    private readonly TempDir _work = TempDir.For("integ-");

    private readonly List<string> _events = [];

    private IntegratorRig(CandidateRepoBed bed, string b0)
    {
        Bed = bed;
        B0 = b0;
        Trees = new GreenTrees(_work.At("data"), TimeProvider.System);
        Ids = new CandidateChecks(bed.Git, new CandidateWorktree(bed.Launcher, _work.At("coder-root")), new CheckBoundary(bed.Launcher, BoundaryHost.Current()), bed.Launcher, Trees, _work.At("jobs"), _ => Task.FromResult<IAsyncDisposable?>(null), _ => null);
        Checker = new Checking(this);
        Fence = new Fencing(this);
        Gate = new Gating(this);
        Integrator = new Integrator(bed.Git, Checker, Trees, Fence, Gate);
    }

    public CandidateRepoBed Bed { get; }

    public string B0 { get; }

    public GreenTrees Trees { get; }

    /// <summary>The real check-id function, over the made-up repository.</summary>
    public CandidateChecks Ids { get; }

    public Checking Checker { get; }

    public Fencing Fence { get; }

    public Gating Gate { get; }

    public Integrator Integrator { get; private set; }

    /// <summary>What happened, in order: <c>checks</c>, <c>fence:&lt;what&gt;</c>, <c>gate</c>.</summary>
    public IReadOnlyList<string> Events
    {
        get
        {
            lock (_events)
            {
                return [.. _events];
            }
        }
    }

    public void Note(string text)
    {
        lock (_events)
        {
            _events.Add(text);
        }
    }

    public static async Task<IntegratorRig> CreateAsync(Func<ProcessRequest, ProcessResult?>? answer = null)
    {
        var bed = await CandidateRepoBed.CreateAsync(answer);
        var b0 = await bed.CommitAsync("b0", bed.Base, "b0: the base with its toolchain", (".coai/toolchain.yaml", ToolchainFixture.Shell("echo built", "echo tested")), ("src/lib.txt", "func Old\n"), ("src/a_use.txt", "call Old\n"));
        var rig = new IntegratorRig(bed, b0);
        (await bed.Git.AdvanceAsync(bed.Repo.Path, Branch, b0, CandidateGit.ZeroId)).Should().BeOfType<AdvanceOutcome.Moved>();

        return rig;
    }

    /// <summary>With a git that cannot be told to read no attributes, so that a head that names a merge attribute is refused.</summary>
    public void UseGitThatCannotIgnoreAttributes()
    {
        Bed.Git = new CandidateGit(Bed.Launcher) { AttributeSource = false };
        Integrator = new Integrator(Bed.Git, Checker, Trees, Fence, Gate);
    }

    /// <summary>A task: a branch of B0 with the given files, <c>coder/&lt;job&gt;</c> at its head, and the job's green record for the head (what the run writes when a coder job ends green).</summary>
    public async Task<TaskHead> TaskAsync(string name, params (string Name, string? Text)[] files)
    {
        var head = await Bed.CommitAsync("task-" + name, B0, "task " + name, files);
        var job = "r20261130101010-" + Convert.ToHexString(System.Text.Encoding.ASCII.GetBytes(name.PadRight(4, '0')))[..8].ToLowerInvariant();
        await Bed.Repo.GitAsync("update-ref", $"refs/heads/coder/{job}", head);
        var inputs = await Ids.InputsOfAsync(Bed.Repo.Path, head, B0);
        inputs.Should().NotBeNull("the base holds a toolchain file, so the head has a check id");
        Trees.Record(RepositoryId, inputs!, head, GreenTrees.SourceJob).Should().BeOfType<GreenWrite.Written>();

        return new TaskHead(name, job, head, await Bed.GitAsync("rev-parse", $"{head}^{{tree}}"));
    }

    public IntegrationRequest Request(TaskHead task, string? codeRoundTree = null, int number = 1) =>
        new(Bed.Repo.Path, RepositoryId, Branch, $"refs/heads/coder/{task.Job}", task.Name, task.Job, "w20261130101010-0a1b2c3d", task.Head, codeRoundTree ?? task.Tree, "r1", number, _work.At("logs-" + task.Name + number));

    public Task<string> BranchAsync() => Bed.RefAsync(Branch);

    public Task<string> CoderRefAsync(TaskHead task) => Bed.RefAsync($"refs/heads/coder/{task.Job}");

    public async ValueTask DisposeAsync()
    {
        await Bed.DisposeAsync();
        _work.Dispose();
    }

    internal sealed record TaskHead(string Name, string Job, string Head, string Tree);

    /// <summary>The checker double: the check id is the real one; the round "checks" what is in the candidate — every <c>call X</c> needs a <c>func X</c> — and writes the record of a green round as the real one does.</summary>
    internal sealed class Checking(IntegratorRig rig) : ICandidateChecker
    {
        private int _runs;

        private int _inside;

        public int Runs => _runs;

        public int MostInside { get; private set; }

        public TimeSpan Delay { get; set; } = TimeSpan.Zero;

        public Func<CandidateCheckRequest, Task>? OnRun { get; set; }

        public string? ForcedState { get; set; }

        public Task<string?> CheckIdOfAsync(string repoPath, string candidate, string baseCommit, CancellationToken ct = default) =>
            rig.Ids.CheckIdOfAsync(repoPath, candidate, baseCommit, ct);

        public async Task<CandidateChecksResult> RunAsync(CandidateCheckRequest request, CancellationToken ct = default)
        {
            Interlocked.Increment(ref _runs);
            rig.Note("checks");
            var inside = Interlocked.Increment(ref _inside);
            MostInside = Math.Max(MostInside, inside);
            try
            {
                if (Delay > TimeSpan.Zero)
                {
                    await Task.Delay(Delay, ct);
                }

                if (OnRun is not null)
                {
                    await OnRun(request);
                }

                if (ForcedState is not null)
                {
                    return new CandidateChecksResult(ForcedState, ForcedState, [], [], "forced by the test", string.Empty);
                }

                var problems = await ProblemsAsync(request.RepoPath, request.Candidate);
                if (problems.Count > 0)
                {
                    return new CandidateChecksResult(CandidateChecksResult.Red, "candidate-red", [], [new DigestItem("build", "src/b_use.txt", 1, "X0001", problems[0])], problems[0], string.Empty);
                }

                var inputs = await rig.Ids.InputsOfAsync(request.RepoPath, request.Candidate, request.BaseCommit, ct);
                rig.Trees.Record(request.RepositoryId, inputs!, request.Candidate, GreenTrees.SourceCandidate);

                return new CandidateChecksResult(CandidateChecksResult.Green, string.Empty, [], [], "passed", CheckId.Hash(inputs!));
            }
            finally
            {
                Interlocked.Decrement(ref _inside);
            }
        }

        private async Task<IReadOnlyList<string>> ProblemsAsync(string repo, string commit)
        {
            var listed = (await rig.Bed.GitAsync("ls-tree", "-r", "--name-only", commit)).Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(name => name.StartsWith("src/", StringComparison.Ordinal)).ToList();
            var text = string.Concat(await Task.WhenAll(listed.Select(async name => await rig.Bed.GitAsync("show", $"{commit}:{name}") + "\n")));
            var defined = Regex.Matches(text, @"^func (\w+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant).Select(match => match.Groups[1].Value).ToHashSet();

            return [.. Regex.Matches(text, @"^call (\w+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant).Select(match => match.Groups[1].Value).Where(name => !defined.Contains(name)).Select(name => $"the function {name} is called and not defined")];
        }
    }

    /// <summary>The fence double: it notes the write, may run a test's hook, and either runs the write as one step or answers stale and writes nothing.</summary>
    internal sealed class Fencing(IntegratorRig rig) : IRefFence
    {
        public List<string> Whats { get; } = [];

        public Func<string, bool> StaleOn { get; set; } = _ => false;

        public Func<string, Task>? Before { get; set; }

        public async Task<FenceAnswer> WriteAsync(string what, Func<CancellationToken, Task<AdvanceOutcome>> write, CancellationToken ct)
        {
            lock (Whats)
            {
                Whats.Add(what);
            }

            rig.Note("fence:" + what);
            if (Before is not null)
            {
                await Before(what);
            }

            return StaleOn(what) ? new FenceAnswer.Stale("the lease of the run was taken away") : new FenceAnswer.Done(await write(ct));
        }
    }

    /// <summary>The gate double: it notes the call with what the refs were at that moment.</summary>
    internal sealed class Gating(IntegratorRig rig) : IGateRound
    {
        public List<(string Candidate, string Head, string BranchThen, string CoderThen)> Calls { get; } = [];

        public GateRoundAnswer Answer { get; set; } = new GateRoundAnswer.Resolved();

        public Func<Task>? OnCall { get; set; }

        public string CoderRefToWatch { get; set; } = string.Empty;

        public async Task<GateRoundAnswer> RunAsync(string candidate, string integrationHead, CancellationToken ct)
        {
            rig.Note("gate");
            var branchThen = await rig.Bed.RefAsync(Branch);
            var coderThen = CoderRefToWatch.Length > 0 ? await rig.Bed.RefAsync(CoderRefToWatch) : string.Empty;
            lock (Calls)
            {
                Calls.Add((candidate, integrationHead, branchThen, coderThen));
            }

            if (OnCall is not null)
            {
                await OnCall();
            }

            return Answer;
        }
    }
}

/// <summary>
/// Epoch 3 E5 s3 t4, DoD d2 to d4 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t4-integrator/task.yaml</c>; scenarios C1 to C5, C11): the lane of one task from the candidate to the advance. Checks unless the check id is green; a code round again when the whole tree differs; the branch moves only from its old head,
/// and each ref write is one step of the fence seam, which compares and then writes — the integrator never does the two itself.
/// </summary>
public sealed class TheIntegratorAdvancesOnlyOnACheckedCandidateTests
{
    // ---------- d2: C2 and C3 ----------

    [Fact]
    public async Task D2_C2_WhenTheIntegrationHeadIsTheJobsBase_NoRoundRuns_NoGateRuns_AndTheBranchMoves()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var task = await rig.TaskAsync("a", ("src/a_new.txt", "func Mine\n"));

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(task));

        var merged = outcome.Should().BeOfType<IntegrationOutcome.Merged>(outcome.ToString()).Subject;
        merged.ChecksRan.Should().BeFalse();
        merged.GateRan.Should().BeFalse();
        merged.PreviousHead.Should().Be(rig.B0);
        rig.Checker.Runs.Should().Be(0, "the candidate has the tree and the check id of the job's head, and the job's green record stands");
        rig.Gate.Calls.Should().BeEmpty();
        (await rig.BranchAsync()).Should().Be(merged.Candidate, "the branch moved to the candidate");
        (await rig.Bed.GitAsync("rev-parse", $"{merged.Candidate}^{{tree}}")).Should().Be(task.Tree, "the tree of the candidate is the tree of the head");
        (await rig.Bed.GitAsync("rev-list", "--parents", "-n", "1", merged.Candidate)).Should().Be($"{merged.Candidate} {rig.B0} {task.Head}");
        (await rig.CoderRefAsync(task)).Should().Be(task.Head, "no round on the candidate, so the job's branch is not moved");
        rig.Fence.Whats.Should().Equal(["branch"], "one protected write: the advance");
        (await rig.Ids.CheckIdOfAsync(rig.Bed.Repo.Path, merged.Candidate, rig.B0)).Should().Be(CheckId.Hash((await rig.Ids.InputsOfAsync(rig.Bed.Repo.Path, task.Head, rig.B0))!), "the same check id as the head's");
    }

    [Fact]
    public async Task D2_C3_WhenTheHeadMoved_TheChecksRunOnTheCandidate_TheJobsBranchMovesForward_AndTheGateIsCalledBeforeTheBranchMoves()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));
        rig.Gate.CoderRefToWatch = $"refs/heads/coder/{second.Job}";

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        var merged = outcome.Should().BeOfType<IntegrationOutcome.Merged>(outcome.ToString()).Subject;
        merged.PreviousHead.Should().Be(one.Candidate);
        merged.ChecksRan.Should().BeTrue();
        merged.GateRan.Should().BeTrue();
        rig.Checker.Runs.Should().Be(1);
        rig.Events.Skip(1).Should().Equal("checks", "fence:coder-ref", "gate", "fence:branch");
        rig.Gate.Calls.Should().ContainSingle();
        var call = rig.Gate.Calls[0];
        call.Candidate.Should().Be(merged.Candidate);
        call.Head.Should().Be(one.Candidate, "the gate is called with the candidate and the integration head");
        call.BranchThen.Should().Be(one.Candidate, "the branch had not moved yet");
        call.CoderThen.Should().Be(merged.Candidate, "coder/<jobId> was moved forward to the candidate before the round");
        (await rig.CoderRefAsync(second)).Should().Be(merged.Candidate);
        (await rig.BranchAsync()).Should().Be(merged.Candidate);
        (await rig.Bed.GitAsync("rev-list", "--parents", "-n", "1", merged.Candidate)).Should().Be($"{merged.Candidate} {one.Candidate} {second.Head}");
        (await rig.Bed.GitAsync("ls-tree", "-r", "--name-only", merged.Candidate)).Split('\n').Should().Contain(["src/a_new.txt", "src/b_new.txt"]);
    }

    [Fact]
    public async Task D2_TheWriteThatMovesTheBranch_NamesTheIntegrationHeadAsItsOldValue_AndTheCoderRefsWriteNamesTheJobsHead()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));
        var seen = rig.Bed.Launcher.Requests.Count;

        var two = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        var writes = rig.Bed.Launcher.Requests.Skip(seen).Where(request => request.Arguments.Contains("update-ref")).Select(request => request.Arguments.TakeLast(3).ToArray()).ToList();
        string[][] expected = [[$"refs/heads/coder/{second.Job}", two.Candidate, second.Head], [IntegratorRig.Branch, two.Candidate, one.Candidate]];
        writes.Should().HaveCount(2);
        for (var n = 0; n < 2; n++)
        {
            writes[n].Should().Equal(expected[n]);
        }
    }

    [Fact]
    public async Task D2_AGateThatDoesNotResolve_EndsTheTask_AndTheBranchStays()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));
        rig.Gate.Answer = new GateRoundAnswer.NotResolved("findings-accepted", "a finding was accepted");

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        outcome.Should().BeOfType<IntegrationOutcome.Ended>().Which.Stop.Should().Be("findings-accepted");
        (await rig.BranchAsync()).Should().Be(one.Candidate, "not advanced");
    }

    // ---------- d3: C1, C4, merge-refused ----------

    [Fact]
    public async Task D3_C1_TwoTasksWithNoSharedFile_WhoseSumFails_TheSecondIsCandidateRed_AndTheBranchStaysAtTheFirstCandidate()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var renames = await rig.TaskAsync("rename", ("src/lib.txt", "func New\n"), ("src/a_use.txt", "call New\n"));
        var adds = await rig.TaskAsync("adds", ("src/b_use.txt", "call Old\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(renames));

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(adds, number: 2));

        var ended = outcome.Should().BeOfType<IntegrationOutcome.Ended>(outcome.ToString()).Subject;
        ended.Stop.Should().Be("candidate-red");
        ended.Digest.Should().NotBeEmpty().And.Contain(item => item.Message.Contains("Old", StringComparison.Ordinal), "the digest comes with it");
        (await rig.BranchAsync()).Should().Be(one.Candidate, "the branch stays at the first candidate");
        (await rig.CoderRefAsync(adds)).Should().Be(adds.Head, "the job's branch was not moved either: nothing was checked green");
        rig.Gate.Calls.Should().BeEmpty();
        rig.Fence.Whats.Should().Equal("branch");
    }

    [Fact]
    public async Task D3_C4_AConflict_EndsTheTaskWithThePaths_AndNoRefMoves()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var one = await rig.TaskAsync("a", ("src/lib.txt", "func Left\n"));
        var two = await rig.TaskAsync("b", ("src/lib.txt", "func Right\n"));
        var first = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(one));

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(two, number: 2));

        var ended = outcome.Should().BeOfType<IntegrationOutcome.Ended>(outcome.ToString()).Subject;
        ended.Stop.Should().Be("merge-conflict");
        ended.Paths.Should().Equal("src/lib.txt");
        (await rig.BranchAsync()).Should().Be(first.Candidate);
        (await rig.CoderRefAsync(two)).Should().Be(two.Head);
        rig.Checker.Runs.Should().Be(0);
        rig.Fence.Whats.Should().Equal(["branch"], "only the first task's advance reached the fence");
    }

    [Fact]
    public async Task D3_AHeadThatNamesAMergeAttribute_WhenGitCannotBeToldToIgnoreIt_EndsMergeRefused_AndNoRefMoves()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        rig.UseGitThatCannotIgnoreAttributes();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var named = await rig.TaskAsync("b", ("src/lib.txt", "func Other\n"), (".gitattributes", "*.txt merge=mine\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(named, number: 2));

        outcome.Should().BeOfType<IntegrationOutcome.Ended>(outcome.ToString()).Which.Stop.Should().Be("merge-refused");
        (await rig.BranchAsync()).Should().Be(one.Candidate);
        (await rig.CoderRefAsync(named)).Should().Be(named.Head);
    }

    [Theory]
    [InlineData("not-configured")]
    [InlineData("toolchain-refused")]
    [InlineData("checks-changed-tree")]
    [InlineData("coder-boundary")]
    public async Task D3_ARoundThatIsNotGreen_EndsTheTaskWithItsStop_AndNothingMoves(string state)
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));
        rig.Checker.ForcedState = state;

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        outcome.Should().BeOfType<IntegrationOutcome.Ended>().Which.Stop.Should().Be(state);
        (await rig.BranchAsync()).Should().Be(one.Candidate);
        (await rig.CoderRefAsync(second)).Should().Be(second.Head);
    }

    [Fact]
    public async Task D3_ABranchThatIsNotThere_EndsTheTask_AndNothingIsMade()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var task = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var commits = await rig.Bed.CommitObjectsAsync();

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(task) with { Branch = "refs/heads/work/f/none" });

        outcome.Should().BeOfType<IntegrationOutcome.Ended>().Which.Stop.Should().Be("integration-branch-missing");
        (await rig.Bed.CommitObjectsAsync()).Should().Be(commits);
    }

    // ---------- d4: the fence (C5, C11), the lane ----------

    [Fact]
    public async Task D4_C5_ABranchMovedByHandBetweenTheStepsAndTheAdvance_IsNotWrittenOver_IntegrationMoved()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));
        var byHand = await rig.Bed.CommitAsync("by-hand", rig.B0, "a person's own commit", ("src/by_hand.txt", "func Hand\n"));
        rig.Gate.OnCall = () => rig.Bed.Repo.GitAsync("update-ref", IntegratorRig.Branch, byHand);

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        outcome.Should().BeOfType<IntegrationOutcome.Ended>(outcome.ToString()).Which.Stop.Should().Be("integration-moved");
        (await rig.BranchAsync()).Should().Be(byHand, "nothing was written over the person's move");
        one.Candidate.Should().NotBe(byHand);
    }

    [Fact]
    public async Task D4_C11_ASeamThatAnswersStale_WritesNothing_ForTheBranchAndForTheCodersRef()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        var one = (IntegrationOutcome.Merged)await rig.Integrator.IntegrateAsync(rig.Request(first));

        rig.Fence.StaleOn = what => what == "coder-ref";
        var coderStale = await rig.Integrator.IntegrateAsync(rig.Request(second, number: 2));

        coderStale.Should().BeOfType<IntegrationOutcome.Ended>().Which.Stop.Should().Be("stale");
        (await rig.CoderRefAsync(second)).Should().Be(second.Head, "the stale seam wrote nothing: the job's branch did not move");
        rig.Gate.Calls.Should().BeEmpty("the gate is not called after a stale write");

        rig.Fence.StaleOn = what => what == "branch";
        var third = await rig.TaskAsync("c", ("src/c_new.txt", "func C\n"));
        var branchStale = await rig.Integrator.IntegrateAsync(rig.Request(third, number: 3));

        branchStale.Should().BeOfType<IntegrationOutcome.Ended>().Which.Stop.Should().Be("stale");
        (await rig.BranchAsync()).Should().Be(one.Candidate, "the branch did not move");
    }

    [Fact]
    public async Task D4_EachRefWrite_IsHandedToTheSeamAsOneStep_TheSeamHoldsTheWrite_AndTheIntegratorNeverComparesAGeneration()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var task = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        string? atWriteTime = null;
        rig.Fence.Before = _ => Task.Run(async () => atWriteTime = await rig.BranchAsync());

        var outcome = await rig.Integrator.IntegrateAsync(rig.Request(task));

        outcome.Should().BeOfType<IntegrationOutcome.Merged>();
        atWriteTime.Should().Be(rig.B0, "when the seam held the write, the integrator had not written: the write runs inside the seam");
        var source = await File.ReadAllTextAsync(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Server", "Work", "Integrator.cs"));
        source.Should().NotMatchRegex(@"(?i)generation|StillWriter|\blease\b", "the integrator holds no generation: it compares nothing and the fence does");
        Regex.Matches(source, @"AdvanceAsync\(").Count.Should().Be(2, "exactly the two writes, each inside a delegate handed to the seam");
    }

    [Fact]
    public async Task D4_OneTaskIsInTheLaneAtATime_TwoThatAskAtTheSameInstantAreOneAfterTheOther()
    {
        await using var rig = await IntegratorRig.CreateAsync();
        var first = await rig.TaskAsync("a", ("src/a_new.txt", "func A\n"));
        var second = await rig.TaskAsync("b", ("src/b_new.txt", "func B\n"));
        rig.Checker.Delay = TimeSpan.FromMilliseconds(300);
        using var go = new ManualResetEventSlim();

        var tasks = new[] { first, second }.Select((task, index) => Task.Run(() =>
        {
            go.Wait();

            return rig.Integrator.IntegrateAsync(rig.Request(task, number: index + 1));
        })).ToArray();
        go.Set();
        var outcomes = await Task.WhenAll(tasks);

        outcomes.Should().AllBeOfType<IntegrationOutcome.Merged>("the second took its turn and merged on the head the first left");
        rig.Checker.MostInside.Should().BeLessThanOrEqualTo(1, "never two rounds in the lane at once");
        var heads = outcomes.Cast<IntegrationOutcome.Merged>().Select(merged => merged.PreviousHead).ToList();
        heads.Should().Contain(rig.B0).And.OnlyHaveUniqueItems("each candidate was made on the head the other had left, not on the same one");
        (await rig.Bed.GitAsync("ls-tree", "-r", "--name-only", await rig.BranchAsync())).Split('\n').Should().Contain(["src/a_new.txt", "src/b_new.txt"]);
    }
}
