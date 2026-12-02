using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>A heavy slot of a round of checks that the run holds, as the lane's seam wants it: let go when the round is over (the kernel lets it go when the run's process dies).</summary>
internal sealed class SlotHold(SlotLease lease) : IAsyncDisposable
{
    public ValueTask DisposeAsync()
    {
        lease.Dispose();

        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// The role <c>work</c> (epoch 3 E5 s5 t3): the work of the job that <c>start_work</c> makes. It asks no model. It reads the files the start wrote (<see cref="WorkRunStore"/>), reads the plan again from git at the START commit — and from no other place — and runs <see cref="WorkRunLoop"/> with the parts of the product:
/// coder jobs and resolver jobs through the one <see cref="RoleJobService"/>, the code gate by the factory the server uses, the lane over the real <see cref="CandidateChecks"/> (a heavy slot from the broker of s2, held by this process for the round; <c>{jobs}</c> read from the broker), and every protected write behind the fence of the run's lease.
/// </summary>
/// <remarks>The role holds no heavy slot for its life and is not counted by the cap of <c>COAI_ROLE_JOBS_MAX</c> (<see cref="HeavyRoles"/>); its clock is the job's own, 480 minutes by default.</remarks>
internal sealed class WorkRunWork : IRoleWork
{
    /// <summary>How long the lane waits for a heavy slot for a round of checks: the coder jobs of the same run may hold every slot, and one of them ends.</summary>
    internal static readonly TimeSpan RoundSlotWait = TimeSpan.FromMinutes(30);

    public async Task<RoleWorkOutcome> RunAsync(IRoleRun run, CancellationToken ct)
    {
        run.Phase("work-prepare", 0);
        var store = new WorkRunStore(run.Folder);
        if (store.Read() is not WorkRunRead.Found found)
        {
            return new RoleWorkOutcome.Failed("work-run-record", "the run's own files (work/run.json and its task files) are not there or cannot be read, so the run cannot start");
        }

        var launcher = new ProcessLauncher();
        var git = new GitHistory(launcher);
        var (graph, refusal) = await WorkRunRequest.GraphAtAsync(git, found.Run.RepoPath, found.Run.StartCommit, found.Run.FeatureFolder, found.Run.ScopeNode, ct);
        if (graph is null)
        {
            return new RoleWorkOutcome.Failed("work-plan", refusal);
        }

        var (resolution, settingsRefusal) = ResolutionSettings.Read(run.Settings);
        if (resolution is null)
        {
            return new RoleWorkOutcome.Failed("work-settings", settingsRefusal);
        }

        var state = WorkRunStore.Restore(graph, found.Run, found.Tasks);
        var parts = await ComposedAsync(run, found, graph, state, resolution, store, launcher, git, ct);

        return await new WorkRunLoop(parts).RunAsync(ct);
    }

    private static async Task<WorkRunParts> ComposedAsync(IRoleRun run, WorkRunRead.Found found, WorkGraph graph, WorkRunState state, ResolutionSettings resolution, WorkRunStore store, ProcessLauncher launcher, GitHistory git, CancellationToken ct)
    {
        var record = found.Run;
        var candidates = new CandidateGit(launcher);
        var trees = new GreenTrees(run.DataDir, run.Clock);
        var worktrees = new CandidateWorktree(launcher, CoderWorktree.DefaultIn(run.Settings, said => run.Log.Warning("work run {JobId}: {Said}", run.Request.JobId, said)));
        var jobsRoot = Path.GetDirectoryName(CoderOsLayer.JobFolder(run.Settings, _ => { }, run.Request.JobId)) ?? string.Empty;
        var checks = new CandidateChecks(candidates, worktrees, new CheckBoundary(launcher, BoundaryHost.Current()), launcher, trees, jobsRoot, token => RoundSlotAsync(run, record, token), run.Settings)
        {
            JobsNow = () => HeavyRoles.JobsFor(run),
        };
        var gate = await TaskGateFactory.CreateAsync(run.Settings, run.Log, ct);
        var service = new RoleJobService(run.DataDir, run.Settings, run.Log, run.Notice) { Clock = run.Clock, Sessions = new SessionStore(run.DataDir) };
        var resolvers = new ResolverJobs(service);
        var fence = WorkFence.For(run);
        var pending = new PendingResolutions(run.Folder, run.Clock) { Fence = fence };
        WorkRunLoop? loop = null;
        var self = new SelfResolution(run.Request.JobId, record.RepoPath, pending, gate, resolvers, run.Notice, run.Clock, resolution, round => loop!.NextRoundOf(round));
        var common = await candidates.CommonGitDirAsync(record.RepoPath, ct);
        var deadline = (run.Job.StartedUtc ?? run.Clock.GetUtcNow().UtcDateTime).AddMinutes(Math.Max(1, run.Request.TimeoutMinutes));
        var parts = new WorkRunParts(
            record, graph, state, found.Tasks, store, fence, pending, new CoderJobs(service), resolvers, gate, self, candidates, checks, trees,
            (repo, head, baseSha, token) => checks.InputsOfAsync(repo, head, baseSha, token),
            new BaseCheck(candidates, checks, trees),
            (baseSha, taskFile) => TaskScope.ReadAtAsync(git, record.RepoPath, baseSha, taskFile),
            common.Ok ? new BranchClaim(common.Value, run.Clock) : null,
            run.Notice,
            run.Clock)
        {
            FreeSlots = () => FreeSlots(run),
            TimedOut = () => run.Clock.GetUtcNow().UtcDateTime >= deadline,
            Phase = run.Phase,
        };
        loop = new WorkRunLoop(parts);

        return parts with { Resolving = new LoopedSelf(self) };
    }

    /// <summary>The heavy slots that are free now, by the broker of the same settings the coder starts read; a number that cannot be had is "many", and the start of a coder looks at the real slots and says no when there is no room.</summary>
    private static int FreeSlots(IRoleRun run)
    {
        var (broker, _) = HeavyRoles.BrokerFor(run.Settings, RoleJobSettings.OnWsl, MemInfo.Current, run.Clock);
        var read = RoleJobSettings.Read(run.Settings, RoleJobSettings.OnWsl);

        return broker is not null && read.Settings is { } config ? Math.Max(0, config.HeavySlots - broker.Holders().Count) : int.MaxValue;
    }

    /// <summary>The heavy slot of a round of checks (the base check and each candidate): from the broker of s2, held by this process — the work role holds none for its life — until the round is over.</summary>
    private static async Task<IAsyncDisposable?> RoundSlotAsync(IRoleRun run, WorkRunRecord record, CancellationToken ct)
    {
        var taken = await HeavyRoles.TakeAsync(run.Settings, RoleJobSettings.OnWsl, MemInfo.Current, run.Clock, record.RepoPath, record.StartCommit, run.Request.JobId, RoundSlotWait, ct);

        return taken is HeavyTake.Held held ? new SlotHold(held.Lease) : null;
    }

    /// <summary>The resolution as the loop holds it: the same <see cref="SelfResolution"/>.</summary>
    private sealed class LoopedSelf(SelfResolution inner) : ISelfResolving
    {
        public Task<SelfStep> RunAsync(string task, CancellationToken ct) => inner.RunAsync(task, ct);
    }
}
