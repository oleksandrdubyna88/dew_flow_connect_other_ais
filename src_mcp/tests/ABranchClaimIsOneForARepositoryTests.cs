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

    // ---------- the product's judge ----------

    private static BranchClaimRecord ClaimOf(string dataDir, string jobId, DateTimeOffset taken) => new(Branch, dataDir, jobId, taken.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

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
