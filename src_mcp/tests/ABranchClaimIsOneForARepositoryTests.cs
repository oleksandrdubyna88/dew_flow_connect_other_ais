using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t2, DoD d5 (plan gate F1; R10; <c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t2-run-store-and-request/task.yaml</c>): <see cref="BranchClaim"/> is one for the REPOSITORY — <c>coai/work.lock</c> and <c>coai/work-claims/&lt;branch id&gt;.json</c> in the common git folder, the same for every worktree — with the data folder and
/// the job id of the run. Take is one step under the lock. Two starts at the same instant from two data folders, 50 times: one is accepted each time and the other is refused with the first one's claim. A claim is read with a size limit and a strict reader; a claim whose data folder cannot be read refuses the start with its content.
/// </summary>
public sealed class ABranchClaimIsOneForARepositoryTests
{
    private const string Branch = "refs/heads/work/demo/epoch-1";

    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private sealed class FakeJudge(ClaimView view, string recovery = "") : IClaimJudge
    {
        public int Recovered { get; private set; }

        public bool LockWasHeldInRecovery { get; private set; }

        public string LockFile { get; init; } = string.Empty;

        public ClaimView Judge(BranchClaimRecord claim) => view;

        public Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct)
        {
            Recovered++;
            if (LockFile.Length > 0)
            {
                // the recovery runs UNDER coai/work.lock: nobody else can take it now
                using var held = HeldFile.TryHold(LockFile);
                LockWasHeldInRecovery = held is null;
            }

            return Task.FromResult(recovery);
        }
    }

    private static string JobId(int n) => $"r20261201100000-{n:x8}";

    private static async Task<(TempGitRepo Repo, BranchClaim Claim)> RepoAsync()
    {
        var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-claim-");
        await repo.WriteAsync("a.txt", "a\n");
        await repo.CommitAsync("base");
        var common = await new CandidateGit(new ProcessLauncher()).CommonGitDirAsync(repo.Path);
        common.Ok.Should().BeTrue(common.Sentence);

        return (repo, new BranchClaim(common.Value, TimeProvider.System));
    }

    [Fact]
    public async Task D5_R10_TwoStartsAtTheSameInstant_FromTwoDataFolders_OnOneRepository_50Times_OneIsAcceptedEachTime_AndTheOtherIsRefusedWithTheFirstOnesClaim()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        using var dataA = TempDir.For("coai-data-a-");
        using var dataB = TempDir.For("coai-data-b-");
        var judge = new FakeJudge(new ClaimView.Live("a test run"));

        for (var round = 0; round < 50; round++)
        {
            using var barrier = new Barrier(2);
            var a = Task.Run(() =>
            {
                barrier.SignalAndWait();

                return claim.TakeAsync(Branch, dataA.Path, JobId(round * 2), judge, TestContext.Current.CancellationToken);
            }, TestContext.Current.CancellationToken);
            var b = Task.Run(() =>
            {
                barrier.SignalAndWait();

                return claim.TakeAsync(Branch, dataB.Path, JobId((round * 2) + 1), judge, TestContext.Current.CancellationToken);
            }, TestContext.Current.CancellationToken);
            var answers = new[] { await a, await b };

            answers.OfType<ClaimTake.Taken>().Should().ContainSingle($"round {round}: one is accepted");
            var refused = answers.OfType<ClaimTake.Refused>().Should().ContainSingle().Subject;
            var winner = answers.OfType<ClaimTake.Taken>().Single().Claim;
            refused.Holder.Should().Be(winner, "the other is refused with the first one's claim");
            refused.Sentence.Should().Contain(winner.JobId).And.Contain(winner.DataDir).And.Contain("holds the integration branch");

            (await claim.ReleaseAsync(Branch, winner.JobId, null, TestContext.Current.CancellationToken)).Should().BeEmpty();
            claim.Read(Branch).Should().BeOfType<ClaimRead.Absent>("a run removes its claim at its end");
        }
    }

    [Fact]
    public async Task D5_TheClaimIsInTheCommonGitFolder_TheSameForEveryWorktreeOfTheRepository()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        using var worktrees = TempDir.For("coai-claim-wt-");
        var linked = worktrees.At("linked");
        // testsToDelete-exempt: raw-worktree — the folder is under this test's own TempDir, which removes it
        await repo.GitAsync("worktree", "add", "-q", "-b", "side", linked);
        var git = new CandidateGit(new ProcessLauncher());

        var fromLinked = await git.CommonGitDirAsync(linked);
        var fromMain = await git.CommonGitDirAsync(repo.Path);

        fromLinked.Value.Should().Be(fromMain.Value, "a linked worktree names the same common git folder");
        (await new BranchClaim(fromLinked.Value, TimeProvider.System).TakeAsync(Branch, "/data/a", JobId(1), new FakeJudge(new ClaimView.Live("x")), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();
        (await claim.TakeAsync(Branch, "/data/b", JobId(2), new FakeJudge(new ClaimView.Live("x")), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Refused>("the claim taken through the worktree holds the branch for the main checkout too");
        File.Exists(claim.LockFile).Should().BeTrue();
        File.Exists(claim.ClaimFile(Branch)).Should().BeTrue();
        Path.GetFileName(claim.ClaimFile(Branch)).Should().MatchRegex("^[0-9a-f]{16}\\.json$");
        claim.Folder.Should().Be(Path.Combine(fromMain.Value, "coai"));
    }

    [Fact]
    public async Task D5_ADifferentBranch_IsAnotherClaim()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        var judge = new FakeJudge(new ClaimView.Live("x"));

        (await claim.TakeAsync(Branch, "/data/a", JobId(1), judge, TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();
        (await claim.TakeAsync("refs/heads/work/demo/epoch-2", "/data/b", JobId(2), judge, TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();
    }

    [Fact]
    public async Task D5_ARunThatIsDead_IsRecoveredUnderTheLock_BeforeItsClaimIsReplaced_AndAFailedStepKeepsTheClaim()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        (await claim.TakeAsync(Branch, "/data/a", JobId(1), new FakeJudge(new ClaimView.Live("x")), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();

        var failing = new FakeJudge(new ClaimView.NeedsRecovery("dead"), recovery: "step 2: a child job could not be stopped") { LockFile = claim.LockFile };
        var refused = await claim.TakeAsync(Branch, "/data/b", JobId(2), failing, TestContext.Current.CancellationToken);

        refused.Should().BeOfType<ClaimTake.Refused>().Which.Sentence.Should().Contain("step 2").And.Contain("The claim stays").And.Contain(JobId(1));
        ((ClaimRead.Found)claim.Read(Branch)).Claim.JobId.Should().Be(JobId(1), "R12: a recovery that fails keeps the claim");
        failing.LockWasHeldInRecovery.Should().BeTrue("the recovery runs under coai/work.lock");

        var working = new FakeJudge(new ClaimView.NeedsRecovery("dead")) { LockFile = claim.LockFile };
        var taken = await claim.TakeAsync(Branch, "/data/b", JobId(2), working, TestContext.Current.CancellationToken);

        taken.Should().BeOfType<ClaimTake.Taken>("R11: the start is accepted only after the recovery");
        working.Recovered.Should().Be(1);
        ((ClaimRead.Found)claim.Read(Branch)).Claim.JobId.Should().Be(JobId(2));
    }

    [Fact]
    public async Task D5_AClaimIsReadWithASizeLimitAndAStrictReader_AndWhatIsNotAClaimRefusesTheStartWithItsContent()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        var judge = new FakeJudge(new ClaimView.Live("x"));
        (await claim.TakeAsync(Branch, "/data/a", JobId(1), judge, TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();
        var good = File.ReadAllText(claim.ClaimFile(Branch));
        var cases = new Dictionary<string, string>
        {
            ["too big"] = good + new string(' ', BranchClaim.MaxBytes + 10),
            ["an unknown member"] = good.Replace("\"branch\"", "\"x\": 1, \"branch\"", StringComparison.Ordinal),
            ["a member twice"] = good.Replace("\"branch\"", "\"branch\": \"y\", \"branch\"", StringComparison.Ordinal),
            ["another branch"] = good.Replace("work/demo/epoch-1", "work/demo/epoch-9", StringComparison.Ordinal),
            ["a job id that is no job id"] = good.Replace(JobId(1), "../../x", StringComparison.Ordinal),
            ["not JSON"] = "{ \"branch\": ",
        };

        foreach (var (name, text) in cases)
        {
            File.WriteAllText(claim.ClaimFile(Branch), text);

            var answer = await claim.TakeAsync(Branch, "/data/b", JobId(2), judge, TestContext.Current.CancellationToken);

            answer.Should().BeOfType<ClaimTake.Refused>($"a claim file that is {name} is not guessed at").Which.Sentence.Should().Contain("cannot be read");
        }

        File.Delete(claim.ClaimFile(Branch));
        File.WriteAllText(claim.ClaimFile(Branch), "{\"branch\": \"" + Branch + "\", \"dataDir\": \"/data/a\", \"jobId\": \"" + JobId(1) + "\", \"takenAt\": \"2026-12-01T10:00:00+00:00\", \"x\": 1}");
        (await claim.TakeAsync(Branch, "/data/b", JobId(2), judge, TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Refused>().Which.Sentence.Should().Contain("\"x\": 1", "the content of the file is in the refusal");
    }

    [Fact]
    public async Task D5_ALinkInPlaceOfTheClaimFolder_IsRefused_AndNothingIsMadeThroughIt()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        using var elsewhere = TempDir.For("coai-claim-elsewhere-");
        Directory.CreateDirectory(claim.Folder);
        Directory.CreateSymbolicLink(claim.ClaimsFolder, elsewhere.Path);

        var answer = await claim.TakeAsync(Branch, "/data/a", JobId(1), new FakeJudge(new ClaimView.Live("x")), TestContext.Current.CancellationToken);

        answer.Should().BeOfType<ClaimTake.Refused>();
        Directory.GetFiles(elsewhere.Path).Should().BeEmpty("nothing was written through the link");
    }

    [Fact]
    public async Task D5_OnlyTheRunThatHoldsTheClaimRemovesIt_AndAStartWhoseJobCouldNotBeMade_RemovesItsOwn()
    {
        var (repo, claim) = await RepoAsync();
        await using var _ = repo;
        (await claim.TakeAsync(Branch, "/data/a", JobId(1), new FakeJudge(new ClaimView.Live("x")), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();

        (await claim.ReleaseAsync(Branch, JobId(2), null, TestContext.Current.CancellationToken)).Should().BeEmpty();
        claim.Read(Branch).Should().BeOfType<ClaimRead.Found>("another run's end does not remove this claim");
        (await claim.ReleaseAsync(Branch, JobId(1), null, TestContext.Current.CancellationToken)).Should().BeEmpty();
        claim.Read(Branch).Should().BeOfType<ClaimRead.Absent>();
    }

    // ---------- the product's judge ----------

    private static BranchClaimRecord ClaimOf(string dataDir, string jobId, DateTimeOffset taken) => new(Branch, dataDir, jobId, taken.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void D5_AClaimWhoseDataFolderCannotBeRead_IsUnreadable_AndTheStartIsRefusedWithItsContent()
    {
        var judge = new ClaimJudge(TimeProvider.System, Serilog.Core.Logger.None, (_, _) => Task.FromResult(string.Empty));

        judge.Judge(ClaimOf("/definitely/not/a/data/folder", JobId(1), T0)).Should().BeOfType<ClaimView.Unreadable>().Which.Why.Should().Contain("/definitely/not/a/data/folder");
    }

    [Fact]
    public async Task D5_TheJudgeAsksE1sOwnQuestion_ALiveRunIsLive_ADeadOneNeedsRecovery_AnOverOneStillHoldingTheClaimNeedsRecovery_AndAClaimWithNoJobIsLiveUntilTheGrace()
    {
        var clock = new WorkClock(T0);
        using var world = new RoleJobWorld(clock);
        var judge = new ClaimJudge(clock, Serilog.Core.Logger.None, (_, _) => Task.FromResult(string.Empty));
        var live = world.NewJob(role: "work");
        var dead = world.NewJob(role: "work");
        var over = world.NewJob(role: "work");
        using var lease = world.Store.TryTake(live.JobId)!;
        clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(5));
        world.Store.Change(over.JobId, job => job with { State = RoleJobStates.Failed, Stop = "x" }).Should().BeOfType<RoleJobWrite.Written>();

        judge.Judge(ClaimOf(world.DataDir, live.JobId, T0)).Should().BeOfType<ClaimView.Live>("the lease is held");
        judge.Judge(ClaimOf(world.DataDir, dead.JobId, T0)).Should().BeOfType<ClaimView.NeedsRecovery>("the lease is free, the job is not over and the grace has passed");
        judge.Judge(ClaimOf(world.DataDir, over.JobId, T0)).Should().BeOfType<ClaimView.NeedsRecovery>("the job is over and the claim stays");
        judge.Judge(ClaimOf(world.DataDir, JobId(99), clock.GetUtcNow())).Should().BeOfType<ClaimView.Live>("the start that took the claim is making its job");
        clock.Advance(ClaimJudge.JobBeingMade + TimeSpan.FromSeconds(1));
        judge.Judge(ClaimOf(world.DataDir, JobId(99), T0)).Should().BeOfType<ClaimView.NeedsRecovery>("no job was ever made");
        await Task.CompletedTask;
    }
}
