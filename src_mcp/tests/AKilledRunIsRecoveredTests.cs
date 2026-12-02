using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s5 t3, DoD d6 (plan gate F3; R11, R12; <c>v2/epoch-3/e5-work-scheduler/stories/s5-work-run/tasks/t3-run-loop/task.yaml</c>): the recovery of a run whose process was killed with two live coder jobs and one live resolver job. After it no process and no unit of the old run is left, both heavy slots can be taken, the claim is gone,
/// the old run's result lists three interrupted tasks, and its pending resolutions are still listed; a process of the old run that was only stopped and goes on writes no ref and no file. The holders are REAL processes (the kernel's lock and the recorded identities are what is measured), and nothing is a model.
/// </summary>
[Collection("fakecli-env")]
public sealed class AKilledRunIsRecoveredTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly WorkClock _clock = new(T0);

    private readonly RoleJobWorld _world;

    private readonly TempDir _slots = TempDir.For("coai-recover-slots-");

    private readonly List<Process> _children = [];

    public AKilledRunIsRecoveredTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the slots and the leases are files held with flock");
        _world = new RoleJobWorld(_clock);
    }

    public void Dispose()
    {
        foreach (var child in _children.Where(child => !child.HasExited))
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit(10_000);
        }

        _children.ForEach(child => child.Dispose());
        _slots.Dispose();
        _world.Dispose();
    }

    private SlotDirectory Directory_() => SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? _slots.Path : null, _slots.At("home")).Should().BeOfType<SlotOpened.Ready>().Subject.Directory;

    private SlotBroker Broker() => new(Directory_(), 2, MemInfo.Fixed(100_000), _clock, HostKind.Linux);

    /// <summary>A process that holds a heavy slot as <paramref name="holder"/> until it is killed.</summary>
    private Process SlotHolder(string holder)
    {
        System.IO.Directory.CreateDirectory(_slots.Path);
        var info = new ProcessStartInfo(RoleJobWorld.FakeCli) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "slot-hold", _slots.Path, "2", "100000", holder, "3000", "600000" })
        {
            info.ArgumentList.Add(argument);
        }

        var process = Process.Start(info)!;
        _children.Add(process);
        process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult().Should().StartWith("taken heavy-");

        return process;
    }

    /// <summary>A job of <paramref name="role"/> whose runner is a real process holding its lease; the record names that process as its runner (and a slot holder as its child).</summary>
    private (RoleJobRecord Job, Process Runner, Process? Child) LiveJob(string role, bool withSlot)
    {
        var job = _world.NewJob(role: role);
        var runner = _world.HoldLease(job.JobId);
        _children.Add(runner);
        var child = withSlot ? SlotHolder(job.JobId) : null;
        _world.Store.Change(job.JobId, record => record with { State = RoleJobStates.Running, Runner = RoleJobWorld.Identity(runner), Child = child is null ? null : RoleJobWorld.Identity(child) }).Should().BeOfType<RoleJobWrite.Written>();

        return (job, runner, child);
    }

    private sealed record Killed(TempGitRepo Repo, BranchClaim Claim, RoleJobRecord Run, Process RunProcess, (RoleJobRecord Job, Process Runner, Process? Child) CoderOne, (RoleJobRecord Job, Process Runner, Process? Child) CoderTwo, (RoleJobRecord Job, Process Runner, Process? Child) Resolver, string Folder, string[] Nodes);

    private static string Branch => "refs/heads/work/demo/epoch-1";

    /// <summary>The run, killed: a run job, two live coder jobs that each hold a heavy slot, a resolver job for a third task whose round is pending; its files and its claim.</summary>
    private async Task<Killed> KilledRunAsync()
    {
        var repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-recover-repo-");
        await repo.WriteAsync("a.txt", "a\n");
        await repo.CommitAsync("base");
        var common = await new CandidateGit(new ProcessLauncher()).CommonGitDirAsync(repo.Path);
        var claim = new BranchClaim(common.Value, _clock);
        var run = _world.NewJob(role: "work");
        var runProcess = _world.HoldLease(run.JobId);
        _children.Add(runProcess);
        _world.Store.Change(run.JobId, record => record with { State = RoleJobStates.Running, Runner = RoleJobWorld.Identity(runProcess) }).Should().BeOfType<RoleJobWrite.Written>();
        var one = LiveJob("coder", withSlot: true);
        var two = LiveJob("coder", withSlot: true);
        var resolver = LiveJob("resolver", withSlot: false);
        var nodes = new[] { WorkRunPlan.Node("t1-a"), WorkRunPlan.Node("t2-b"), WorkRunPlan.Node("t3-c") };
        var folder = _world.Store.FolderOf(run.JobId)!.Location;
        var store = new WorkRunStore(folder);
        var head = new string('1', 40);
        store.WriteStart(
            new WorkRunRecord(run.JobId, repo.Path, "0123456789abcdef", "plan", "plan/epoch-1/epoch.yaml", "epoch-1", Branch, head, 2, 480, _world.DataDir, T0.ToString("O", CultureInfo.InvariantCulture), head, string.Empty, string.Empty, []),
            [
                new WorkTaskRecord(nodes[0], S.Running, string.Empty, one.Job.JobId, string.Empty, 0, string.Empty, string.Empty, string.Empty, []),
                new WorkTaskRecord(nodes[1], S.Running, string.Empty, two.Job.JobId, string.Empty, 0, string.Empty, string.Empty, string.Empty, []),
                new WorkTaskRecord(nodes[2], S.Pending, string.Empty, "r20261201100000-deadbeef", string.Empty, 0, string.Empty, string.Empty, string.Empty, []),
            ]);
        new PendingResolutions(folder, _clock).Write(new PendingResolution(nodes[2], "coder/r20261201100000-deadbeef", new string('a', 40), "s1", 1, "revise", [new PendingFinding("f1", "major", "a finding", new string('b', 64))], T0.ToString("O", CultureInfo.InvariantCulture), new ResolverState([new ResolverAttempt(resolver.Job.JobId, T0.ToString("O", CultureInfo.InvariantCulture), string.Empty, string.Empty)], string.Empty, string.Empty))).Should().BeEmpty();
        (await claim.TakeAsync(Branch, _world.DataDir, run.JobId, new Never(), TestContext.Current.CancellationToken)).Should().BeOfType<ClaimTake.Taken>();

        // the run's process is killed: its lease is free; its children go on
        RoleJobWorld.Kill9(runProcess);
        _clock.Advance(RoleJobLimits.LostGrace + TimeSpan.FromSeconds(5));

        return new Killed(repo, claim, run, runProcess, one, two, resolver, folder, nodes);
    }

    private sealed class Never : IClaimJudge
    {
        public ClaimView Judge(BranchClaimRecord claim) => new ClaimView.Live("a test");

        public Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct) => Task.FromResult(string.Empty);
    }

    private WorkRecovery Recovery(SlotBroker? broker = null, CandidateWorktree? worktrees = null) =>
        new(_clock, _world.Log, _ => true, worktrees, broker) { CancelGrace = TimeSpan.FromMilliseconds(300) };

    [Fact]
    public async Task D6_R11_ARunKilledWithTwoLiveCoderJobsAndOneLiveResolverJob_IsRecovered_NoProcessIsLeft_BothSlotsAreFree_TheClaimIsGone_ThreeTasksAreInterrupted_AndThePendingResolutionIsStillListed()
    {
        var killed = await KilledRunAsync();
        await using var _ = killed.Repo;
        var broker = Broker();
        broker.Take(3000, "r20261201100000-aaaaaaaa").Should().BeOfType<SlotAnswer.NoSlot>("both slots are held by the coder jobs' children");
        var judge = new ClaimJudge(_clock, _world.Log, Recovery(broker).RecoverAsync);

        // the next start of a run on this branch: the claim is judged dead, the recovery runs under the lock, and only then is the new claim written
        var taken = await killed.Claim.TakeAsync(Branch, _world.DataDir, "r20261201100002-cafebabe", judge, TestContext.Current.CancellationToken);

        taken.Should().BeOfType<ClaimTake.Taken>($"the start is accepted after the recovery: {(taken as ClaimTake.Refused)?.Sentence}");
        ((ClaimRead.Found)killed.Claim.Read(Branch)).Claim.JobId.Should().Be("r20261201100002-cafebabe", "the old claim is gone; the new one is written");
        new[] { killed.CoderOne.Runner, killed.CoderOne.Child!, killed.CoderTwo.Runner, killed.CoderTwo.Child!, killed.Resolver.Runner }.Should().OnlyContain(process => process.HasExited, "no process of the old run is left");
        var first = broker.Take(3000, "r20261201100003-aaaaaaaa");
        var second = broker.Take(3000, "r20261201100004-aaaaaaaa");
        first.Should().BeOfType<SlotAnswer.Taken>("a slot is free");
        second.Should().BeOfType<SlotAnswer.Taken>("both heavy slots can be taken");
        (first as SlotAnswer.Taken)?.Lease.Dispose();
        (second as SlotAnswer.Taken)?.Lease.Dispose();

        var run = _world.Store.Read(killed.Run.JobId)!;
        run.State.Should().Be(RoleJobStates.Lost);
        var result = JsonDocument.Parse(File.ReadAllText(Path.Combine(killed.Folder, "result.json"))).RootElement;
        var interrupted = result.GetProperty("tasks").EnumerateArray().Where(task => task.GetProperty("state").GetString() == S.Interrupted).ToList();
        interrupted.Should().HaveCount(3, "the old run's result lists three interrupted tasks");
        interrupted.Select(task => task.GetProperty("childJobId").GetString()).Should().Contain([killed.CoderOne.Job.JobId, killed.CoderTwo.Job.JobId]);
        interrupted.Should().OnlyContain(task => task.GetProperty("reason").GetString()!.Contains("child job", StringComparison.Ordinal));
        result.GetProperty("outcome").GetString().Should().Be("lost");
        result.GetProperty("pending").EnumerateArray().Should().ContainSingle().Which.GetProperty("task").GetString().Should().Be(killed.Nodes[2], "the pending resolutions are still listed");
        new PendingResolutions(killed.Folder, _clock).List().Pending.Should().ContainSingle();
        new WorkRunStore(killed.Folder).Read().Should().BeOfType<WorkRunRead.Found>().Which.Tasks.Should().OnlyContain(task => task.State == S.Interrupted);
        new[] { killed.CoderOne.Job.JobId, killed.CoderTwo.Job.JobId, killed.Resolver.Job.JobId }.Select(id => _world.Store.Read(id)!.State).Should().OnlyContain(state => state == RoleJobStates.Cancelled);
    }

    [Fact]
    public async Task D6_AProcessOfTheOldRunThatWasOnlyStopped_AndGoesOn_WritesNoRefAndNoFile()
    {
        var killed = await KilledRunAsync();
        await using var _ = killed.Repo;
        // the old run's lease is held by a new object in this process the way a stopped process holds it: here the lease is free (the process was killed), so the test takes it as the old process, and the recovery takes the job from it
        var oldLease = _world.Store.TryTake(killed.Run.JobId)!;
        var oldFence = WorkFence.For(oldLease);
        oldLease.Dispose();
        var store = new WorkRunStore(killed.Folder);
        var before = (File.ReadAllText(store.RunFile), File.ReadAllText(store.TaskFile(killed.Nodes[0])));

        (await Recovery().RecoverAsync(new BranchClaimRecord(Branch, _world.DataDir, killed.Run.JobId, T0.ToString("O", CultureInfo.InvariantCulture)), TestContext.Current.CancellationToken)).Should().BeEmpty();
        var late = store.SaveTask(oldFence, new WorkTaskRecord(killed.Nodes[0], S.Running, string.Empty, "r20261201100009-0000000a", string.Empty, 0, string.Empty, string.Empty, string.Empty, []));

        late.Should().MatchRegex("does not hold its job|is over");
        File.ReadAllText(store.TaskFile(killed.Nodes[0])).Should().NotBe(before.Item2, "the recovery wrote it, and the old process wrote nothing after");
        File.ReadAllText(store.TaskFile(killed.Nodes[0])).Should().Contain("interrupted");
        oldFence.Lost.Should().BeTrue();
    }

    [Fact]
    public async Task D6_R12_ARecoveryWhoseStepFails_StopsWithTheNameOfTheStep_AndTheClaimStays()
    {
        var killed = await KilledRunAsync();
        await using var _ = killed.Repo;
        // a run folder that cannot be read: step 0, nothing guessed, nothing stopped
        File.WriteAllText(new WorkRunStore(killed.Folder).RunFile, "{ not json");
        var judge = new ClaimJudge(_clock, _world.Log, Recovery().RecoverAsync);

        var refused = await killed.Claim.TakeAsync(Branch, _world.DataDir, "r20261201100002-cafebabe", judge, TestContext.Current.CancellationToken);

        refused.Should().BeOfType<ClaimTake.Refused>().Which.Sentence.Should().Contain("step 0").And.Contain("The claim stays");
        ((ClaimRead.Found)killed.Claim.Read(Branch)).Claim.JobId.Should().Be(killed.Run.JobId, "the claim of the dead run stays");
        killed.CoderOne.Runner.HasExited.Should().BeFalse("nothing was stopped by a recovery that failed before it began");
    }

    [Fact]
    public async Task D6_ACandidateWorktreeOfTheRun_IsRemoved_ByTheRecovery()
    {
        var killed = await KilledRunAsync();
        await using var _ = killed.Repo;
        using var root = TempDir.For("coai-recover-root-");
        var worktrees = new CandidateWorktree(new ProcessLauncher(), root.Path);
        var head = await killed.Repo.HeadAsync();
        (await worktrees.StartAsync(killed.Repo.Path, killed.Run.JobId, 2, head, TestContext.Current.CancellationToken)).Should().BeOfType<CandidateWorktreeOutcome.Started>();

        (await Recovery(worktrees: worktrees).RecoverAsync(new BranchClaimRecord(Branch, _world.DataDir, killed.Run.JobId, T0.ToString("O", CultureInfo.InvariantCulture)), TestContext.Current.CancellationToken)).Should().BeEmpty();

        (await worktrees.StrandedAsync(killed.Repo.Path, TestContext.Current.CancellationToken)).Should().BeEmpty();
        System.IO.Directory.Exists(Path.Combine(root.Path, CandidateWorktree.FolderOf(killed.Run.JobId, 2))).Should().BeFalse("the worktree of the dead run is gone");
    }

    [Fact]
    public async Task D6_AClaimWhoseJobIsOverButWhoseClaimStays_IsRecoveredToo_WithTheTasksWrittenInterrupted()
    {
        var killed = await KilledRunAsync();
        await using var _ = killed.Repo;
        // the keeper closed the run's job lost (E1) and nothing removed the claim
        await new RoleJobKeeper(_world.Store, _ => true, _world.Log).InspectAsync(killed.Run.JobId, TestContext.Current.CancellationToken);
        _world.Store.Read(killed.Run.JobId)!.State.Should().Be(RoleJobStates.Lost);
        var judge = new ClaimJudge(_clock, _world.Log, Recovery().RecoverAsync);

        var taken = await killed.Claim.TakeAsync(Branch, _world.DataDir, "r20261201100002-cafebabe", judge, TestContext.Current.CancellationToken);

        taken.Should().BeOfType<ClaimTake.Taken>();
        new WorkRunStore(killed.Folder).Read().Should().BeOfType<WorkRunRead.Found>().Which.Tasks.Should().OnlyContain(task => task.State == S.Interrupted);
        File.Exists(Path.Combine(killed.Folder, "result.json")).Should().BeTrue();
        killed.CoderOne.Runner.HasExited.Should().BeTrue("the children of an over run are stopped too");
    }
}
