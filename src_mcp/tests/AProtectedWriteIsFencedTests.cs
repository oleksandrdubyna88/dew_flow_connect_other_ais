using System.Diagnostics;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t2, DoD d6 (plan gate F2; C11): <see cref="WorkFence"/> makes the compare of the generation and a write ONE step, under the <c>job.lock</c> that every change of the generation takes. A seam holds a write in its step while a second process takes the job: the take waits for the end of the write;
/// a lease taken away between the compare of an old style check and the write is shown to move a ref without the fence (the red test) and to move nothing with it; after the lease is lost every protected write is refused and no ref and no file changes; a scan finds no call of
/// <c>CandidateGit.AdvanceAsync</c> and no write of the run's files outside the fence.
/// </summary>
public sealed class AProtectedWriteIsFencedTests
{
    private const string Branch = "refs/heads/work/f/e";

    // ---------- a take waits for the end of the write ----------

    [Fact]
    public async Task C11_ASeamHoldsAWriteInItsStep_AndACancelThatBumpsTheGeneration_WaitsForTheEndOfTheWrite()
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob(role: "work");
        using var lease = world.Store.TryTake(job.JobId)!;
        var fence = WorkFence.For(lease);
        var entered = new TaskCompletionSource();
        var stepEnded = 0L;

        var step = fence.StepAsync(async _ =>
        {
            entered.SetResult();
            await Task.Delay(700, TestContext.Current.CancellationToken);
            Interlocked.Exchange(ref stepEnded, Stopwatch.GetTimestamp());

            return 1;
        }, TestContext.Current.CancellationToken);
        await entered.Task;
        var bump = Task.Run(() =>
        {
            var generation = world.Store.BumpGeneration(job.JobId);

            return (Generation: generation, At: Stopwatch.GetTimestamp());
        }, TestContext.Current.CancellationToken);

        var done = await step;
        var bumped = await bump;

        done.Should().BeOfType<FenceStep<int>.Done>("the compare held when the step began: the take could not come between the compare and the write");
        bumped.Generation.Should().Be(lease.Generation + 1);
        bumped.At.Should().BeGreaterThanOrEqualTo(Interlocked.Read(ref stepEnded), "the change of the generation waited for the end of the write");
    }

    [Fact]
    public async Task C11_ATakerOfAJobWhoseHolderLetGo_WaitsForTheEndOfTheWriteThatIsInItsStep_AndThenTakesIt()
    {
        using var world = new RoleJobWorld();
        var job = world.NewJob(role: "work");
        var lease = world.Store.TryTake(job.JobId)!;
        var fence = WorkFence.For(lease);
        lease.Dispose(); // the holder's lease file is let go: a second process can take the job now
        var entered = new TaskCompletionSource();
        var stepEnded = 0L;

        var step = fence.StepAsync(async _ =>
        {
            entered.SetResult();
            await Task.Delay(700, TestContext.Current.CancellationToken);
            Interlocked.Exchange(ref stepEnded, Stopwatch.GetTimestamp());

            return 1;
        }, TestContext.Current.CancellationToken);
        await entered.Task;
        var taker = Task.Run(() =>
        {
            var taken = world.Store.TryTake(job.JobId);

            return (Lease: taken, At: Stopwatch.GetTimestamp());
        }, TestContext.Current.CancellationToken);

        (await step).Should().BeOfType<FenceStep<int>.Done>();
        var second = await taker;
        using var takenLease = second.Lease;

        takenLease.Should().NotBeNull("the take succeeded once the step let go");
        takenLease!.Generation.Should().Be(2);
        second.At.Should().BeGreaterThanOrEqualTo(Interlocked.Read(ref stepEnded), "the take waited for the end of the write");
        (await fence.StepAsync(_ => Task.FromResult(2), TestContext.Current.CancellationToken)).Should().BeOfType<FenceStep<int>.Refused>("after the take every protected write of the old holder is refused");
        fence.Lost.Should().BeTrue();
    }

    // ---------- the red test: an old style check, then the write ----------

    [Fact]
    public async Task C11_Red_ALeaseTakenAwayBetweenTheOldStyleCheckAndTheWrite_MovesARefWithoutTheFence_AndNothingWithIt()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var b0 = await bed.CommitAsync("b0", bed.Base, "b0", ("one.txt", "1\n"));
        var c1 = await bed.CommitAsync("scratch", b0, "c1", ("two.txt", "2\n"));
        (await bed.Git.AdvanceAsync(bed.Repo.Path, Branch, b0, CandidateGit.ZeroId)).Should().BeOfType<AdvanceOutcome.Moved>();
        using var world = new RoleJobWorld();
        var job = world.NewJob(role: "work");
        using var lease = world.Store.TryTake(job.JobId)!;

        // old style: compare, then (the lease is taken away in between) write — the ref moves for a run that does not hold the job
        lease.IsCurrent().Should().BeTrue();
        world.Store.BumpGeneration(job.JobId);
        var old = await bed.Git.AdvanceAsync(bed.Repo.Path, Branch, c1, b0);
        old.Should().BeOfType<AdvanceOutcome.Moved>("without the fence the compare says nothing about the moment of the write (the red test)");
        (await bed.RefAsync(Branch)).Should().Be(c1);

        // with the fence: the same write, after the lease was lost, moves nothing
        await bed.Repo.GitAsync("update-ref", Branch, b0);
        var fence = WorkFence.For(lease);

        var fenced = await fence.WriteAsync("branch", ct => bed.Git.AdvanceAsync(bed.Repo.Path, Branch, c1, b0, ct: ct), TestContext.Current.CancellationToken);

        fenced.Should().BeOfType<FenceAnswer.Stale>();
        (await bed.RefAsync(Branch)).Should().Be(b0, "the fence refused the write before git was asked");
    }

    // ---------- after the lease is lost, every protected write is refused ----------

    [Fact]
    public async Task C11_AfterTheLeaseIsLost_EveryProtectedWriteIsRefused_AndNoRefAndNoFileChanges()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var b0 = await bed.CommitAsync("b0", bed.Base, "b0", ("one.txt", "1\n"));
        var c1 = await bed.CommitAsync("scratch", b0, "c1", ("two.txt", "2\n"));
        (await bed.Git.AdvanceAsync(bed.Repo.Path, Branch, b0, CandidateGit.ZeroId)).Should().BeOfType<AdvanceOutcome.Moved>();
        using var world = new RoleJobWorld();
        var job = world.NewJob(role: "work");
        using var lease = world.Store.TryTake(job.JobId)!;
        var fence = WorkFence.For(lease);
        using var folder = TempDir.For("coai-fence-");
        var store = new WorkRunStore(folder.Path);
        var node = WorkRunPlan.Node("t1-a");
        store.WriteStart(
            new WorkRunRecord(job.JobId, "/repo", "0123456789abcdef", "plan", "plan/epoch-1/epoch.yaml", "epoch-1", Branch, b0, 2, 480, world.DataDir, "2026-12-01T10:00:00.0000000+00:00", b0, string.Empty, string.Empty, []),
            [WorkTaskRecord.Of(new WorkTaskState(node, WorkTaskStates.Waiting, string.Empty, string.Empty, string.Empty, 0, string.Empty))]);
        var pending = new PendingResolutions(folder.Path, TimeProvider.System) { Fence = fence };
        var claim = new BranchClaim(bed.Repo.Path + "/.git", TimeProvider.System);
        var taken = await claim.TakeAsync(Branch, world.DataDir, job.JobId, new NoRun(), TestContext.Current.CancellationToken);
        taken.Should().BeOfType<ClaimTake.Taken>();
        var snapshot = Snapshot(folder.Path, claim);

        world.Store.BumpGeneration(job.JobId).Should().BeGreaterThan(0);
        var results = new List<string>
        {
            store.Save(fence, new WorkRunRecord(job.JobId, "/repo", "0123456789abcdef", "plan", "plan/epoch-1/epoch.yaml", "epoch-1", Branch, b0, 2, 480, world.DataDir, "2026-12-01T10:00:00.0000000+00:00", c1, string.Empty, string.Empty, [])),
            store.SaveTask(fence, new WorkTaskRecord(node, WorkTaskStates.Running, string.Empty, "r20261201100001-aabbccdd", string.Empty, 0, string.Empty, string.Empty, string.Empty, [])),
            pending.Write(Pending(node, c1)),
            await claim.ReleaseAsync(Branch, job.JobId, fence, TestContext.Current.CancellationToken),
        };
        var moved = await fence.WriteAsync("branch", ct => bed.Git.AdvanceAsync(bed.Repo.Path, Branch, c1, b0, ct: ct), TestContext.Current.CancellationToken);

        results.Should().OnlyContain(sentence => sentence.Length > 0 && sentence.Contains("does not hold its job", StringComparison.Ordinal), "every protected write answered a refusal");
        moved.Should().BeOfType<FenceAnswer.Stale>();
        (await bed.RefAsync(Branch)).Should().Be(b0, "no ref moved");
        Snapshot(folder.Path, claim).Should().Equal(snapshot, "no file changed: not the run's, not the pending file and not the claim");
        Directory.Exists(Path.Combine(folder.Path, "work", "pending")).Should().BeFalse();
    }

    private static PendingResolution Pending(string node, string commit) =>
        new(node, "coder/r20261201100001-aabbccdd", commit, "s1", 1, "revise", [new PendingFinding("f1", "major", "a finding", new string('a', 64))], "2026-12-01T10:00:00.0000000+00:00", ResolverState.None, "scope", 0);

    private static IReadOnlyList<string> Snapshot(string folder, BranchClaim claim) =>
        [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Concat(Directory.GetFiles(claim.ClaimsFolder)).Order(StringComparer.Ordinal).Select(file => file + "=" + File.ReadAllText(file))];

    private sealed class NoRun : IClaimJudge
    {
        public ClaimView Judge(BranchClaimRecord claim) => new ClaimView.Live("a test");

        public Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct) => Task.FromResult(string.Empty);
    }

    // ---------- the scan ----------

    private static string WorkFolder => Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Server", "Work");

    private static IEnumerable<(string File, string Text)> Sources() => Directory.GetFiles(WorkFolder, "*.cs").Order(StringComparer.Ordinal).Select(file => (Path.GetFileName(file), File.ReadAllText(file)));

    [Fact]
    public void C11_Scan_NoCallOfAdvanceIsOutsideTheFence_TheIntegratorHandsEachOneToTheFence_AndTheBranchIsMadeOnlyByTheRequest()
    {
        var calls = Sources().Select(source => (source.File, Lines: source.Text.Split('\n').Where(line => Regex.IsMatch(line, @"\.AdvanceAsync\(") && !line.TrimStart().StartsWith("///", StringComparison.Ordinal)).ToList())).Where(source => source.Lines.Count > 0).ToList();

        calls.Select(call => call.File).Should().BeEquivalentTo(["Integrator.cs", "WorkRunRequest.cs"], "the only files that call the one function that writes a ref");
        calls.Single(call => call.File == "Integrator.cs").Lines.Should().HaveCount(2).And.OnlyContain(line => line.Contains("fence.WriteAsync(", StringComparison.Ordinal), "the Integrator hands each ref write to the fence");
        calls.Single(call => call.File == "WorkRunRequest.cs").Lines.Should().ContainSingle().Which.Should().Contain("ZeroId", "the request makes the branch that is not there, with the zero id as its old value");
    }

    [Fact]
    public void C11_Scan_NoFileOfTheRunIsWrittenOutsideTheFence()
    {
        var writers = new[] { @"AtomicFile\.Write\(", @"File\.WriteAllText\(", @"File\.WriteAllBytes\(", @"File\.Move\(", @"File\.Delete\(", @"File\.Copy\(", @"File\.AppendAllText\(", @"Directory\.CreateDirectory\(" };
        var found = Sources().Where(source => writers.Any(writer => Regex.IsMatch(StripComments(source.Text), writer))).Select(source => source.File).ToList();

        // GreenTrees writes the green records (not the run's files); BranchClaim, PendingResolutions and WorkRunStore are the files of the run, each with its writes behind the fence or the lock named in its own text.
        found.Should().BeSubsetOf(["GreenTrees.cs", "BranchClaim.cs", "PendingResolutions.cs", "WorkRunStore.cs"], "no other file of Server/Work writes a file");
        found.Should().Contain(["BranchClaim.cs", "PendingResolutions.cs", "WorkRunStore.cs"], "the companion: the scan matches what it is about");
        var store = Sources().Single(source => source.File == "WorkRunStore.cs").Text;
        Regex.Matches(StripComments(store), @"AtomicFile\.Write\(").Count.Should().Be(5, "two of the start (the tasks and run.json, before any lease), and one each in Save, SaveTask and SaveResult, inside their fence steps");
        Regex.Matches(StripComments(store), @"Stepped\(fence").Count.Should().Be(3, "Save, SaveTask and SaveResult take the fence");
        var pending = Sources().Single(source => source.File == "PendingResolutions.cs").Text;
        Regex.Matches(StripComments(pending), @"Fenced\(").Count.Should().BeGreaterThanOrEqualTo(5, "the pending file, the record and the removals go through the fence");
    }

    private static string StripComments(string text) => Regex.Replace(text, @"^\s*///.*$", string.Empty, RegexOptions.Multiline);
}
