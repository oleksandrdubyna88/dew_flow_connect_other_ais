using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using S = CoaiMcp.Core.Work.WorkTaskStates;

namespace CoaiMcp.Server.Work;

/// <summary>
/// The recovery of a run that is dead (epoch 3 E5 s5 t3 d6; plan gate F3; R11, R12; SPEC section D): ONE function, called under <c>coai/work.lock</c> for a run that is dead by E1's rule (the lease free, the job not over, the grace passed) — or over, with its claim still there — and that still holds its claim. The steps, in order, each one named when it fails:
/// </summary>
/// <remarks>
/// <list type="number">
/// <item><b>take-over</b>: the dead run's job is taken through E1's one door (<see cref="RoleJobStore.TryTake"/>): the generation goes up, so a process of the old run that was only stopped and goes on writes no ref and no file (every write of a run is a fenced step).</item>
/// <item><b>stop-children</b>: each child job of the run's record that is not over — the coder jobs of its task files and the resolver jobs of its pending files — is stopped with the cancel of E1 (<see cref="RoleJobKeeper.CancelAsync"/>: the generation is fenced, then the runner and its child are stopped). Their slots are free when they stop.</item>
/// <item><b>interrupted</b>: every task that was not at an end is written <c>interrupted</c>, with the id and the last state of its child job, and the run's job is closed <c>lost</c> with that list as its result (a job that was over already keeps its state). The pending resolutions stay where they are, and listed.</item>
/// <item><b>worktree-and-slots</b>: a candidate worktree of the run is removed, and the slot broker is asked to drop the entries of dead holders now.</item>
/// </list>
/// <para>The fifth step, the claim, belongs to the caller that holds <c>coai/work.lock</c> (<see cref="BranchClaim"/>): it removes the claim only when this function answered empty. A step that fails stops the recovery with its name and the claim stays; nothing is guessed — a run folder that cannot be read is a failed step too. The data folder of the claim is used only to open its role-job store.</para>
/// </remarks>
internal sealed class WorkRecovery(TimeProvider clock, Serilog.ILogger log, Func<ServerNotice, bool> notice, CandidateWorktree? worktrees = null, SlotBroker? broker = null)
{
    /// <summary>How long the cancel of E1 waits for a runner that is listening before it stops the recorded tree; a test shortens it.</summary>
    public TimeSpan CancelGrace { get; init; } = RoleJobLimits.CancelGrace;

    /// <summary>The recovery of the run that holds <paramref name="claim"/>. Empty when every step held; else <c>step N (name): the sentence</c>.</summary>
    public async Task<string> RecoverAsync(BranchClaimRecord claim, CancellationToken ct)
    {
        var store = new RoleJobStore(claim.DataDir, clock, log);
        if (store.FolderOf(claim.JobId) is not { Exists: true } folder || store.Read(claim.JobId) is not { } job)
        {
            return string.Empty; // a claim whose job was never made: there is nothing of the run to stop
        }

        var run = new WorkRunStore(folder.Location).Read();
        if (run is WorkRunRead.Unreadable unreadable)
        {
            return $"step 0 (read the run's files): {unreadable.Name} cannot be read ({unreadable.Why}); nothing is guessed, so nothing was stopped";
        }

        RoleLease? lease = null;
        try
        {
            if (!job.Terminal)
            {
                lease = store.TryTake(claim.JobId);
                if (lease is null)
                {
                    return "step 1 (take-over): the dead run's job could not be taken (its lease is held again, or the lock could not be had); nothing was stopped";
                }
            }

            IWorkFence fence = lease is null ? new NoFence() : WorkFence.For(lease);
            var found = run as WorkRunRead.Found;
            var (stopped, childStates) = await StoppedChildrenAsync(store, folder, found?.Tasks ?? [], ct);
            if (stopped.Length > 0)
            {
                return $"step 2 (stop-children): {stopped}";
            }

            var closed = Interrupted(folder, fence, lease, found, childStates, claim.JobId);
            if (closed.Length > 0)
            {
                return $"step 3 (interrupted): {closed}";
            }

            var cleaned = await CleanedAsync(found, claim.JobId, ct);

            return cleaned.Length > 0 ? $"step 4 (worktree-and-slots): {cleaned}" : string.Empty;
        }
        finally
        {
            lease?.Dispose();
        }
    }

    // ---------- step 2 ----------

    /// <summary>Each child job that is not over is stopped with the cancel of E1, all of them at the same time; what each task's child was doing is kept, by task node. Empty when every one is over.</summary>
    private async Task<(string Failed, Dictionary<string, string> ChildStates)> StoppedChildrenAsync(RoleJobStore store, RoleJobFolder folder, IReadOnlyList<WorkTaskRecord> tasks, CancellationToken ct)
    {
        var states = new Dictionary<string, string>(StringComparer.Ordinal);
        var children = new List<(string Node, string JobId, string What)>();
        foreach (var task in tasks.Where(task => !WorkTaskStates.IsEnd(task.State) && task.ChildJobId.Length > 0))
        {
            children.Add((task.Node, task.ChildJobId, "coder job"));
        }

        foreach (var pending in new PendingResolutions(folder.Location, clock).List(removeResolved: false).Pending)
        {
            foreach (var attempt in pending.Resolver.Attempts.Where(attempt => attempt.EndedAt.Length == 0 && attempt.JobId.Length > 0))
            {
                children.Add((pending.Task, attempt.JobId, "resolver job"));
            }
        }

        var keeper = new RoleJobKeeper(store, notice, log);
        var results = await Task.WhenAll(children.Select(async child =>
        {
            var before = store.Read(child.JobId);
            var seen = before is null ? "never started (no job folder)" : before.State;
            if (before is { Terminal: false })
            {
                await keeper.CancelAsync(child.JobId, CancelGrace, ct);
            }

            var after = store.Read(child.JobId);

            return (child.Node, child.JobId, child.What, Seen: seen, Over: after is null || after.Terminal);
        }));
        foreach (var result in results)
        {
            var said = $"{result.What} {result.JobId} was {result.Seen}";
            states[result.Node] = states.TryGetValue(result.Node, out var earlier) ? $"{earlier}; {said}" : said;
        }

        return results.FirstOrDefault(result => !result.Over) is { JobId: not null } still ? ($"the {still.What} {still.JobId} of the task {still.Node} is still not over after its cancel", states) : (string.Empty, states);
    }

    // ---------- step 3 ----------

    private string Interrupted(RoleJobFolder folder, IWorkFence fence, RoleLease? lease, WorkRunRead.Found? found, Dictionary<string, string> childStates, string jobId)
    {
        var runStore = new WorkRunStore(folder.Location);
        IReadOnlyList<WorkTaskRecord> written = [];
        if (found is not null)
        {
            var interrupted = WorkRunState.Interrupt([.. found.Tasks.Select(task => task.ToState())], childStates);
            written = [.. found.Tasks.Select((task, at) => interrupted[at] == task.ToState() ? task : task with { State = interrupted[at].State, Reason = interrupted[at].Reason, LastChildState = childStates.GetValueOrDefault(task.Node, task.LastChildState), Stop = "interrupted" })];
            foreach (var record in written.Where(record => !found.Tasks.Contains(record)))
            {
                if (runStore.SaveTask(fence, record) is { Length: > 0 } notWritten)
                {
                    return notWritten;
                }
            }

            if (runStore.Save(fence, found.Run with { End = "lost" }) is { Length: > 0 } notSaved)
            {
                return notSaved;
            }
        }

        var json = ResultOf(jobId, written, folder);
        if (lease is null)
        {
            return runStore.SaveResult(fence, json);
        }

        var count = written.Count(record => record.State == S.Interrupted);
        var closed = lease.Publish(json, job => job with
        {
            State = RoleJobStates.Lost,
            Stop = "lost",
            Reason = $"the run's process was killed: the recovery stopped its child jobs and wrote interrupted for {count} task(s)",
            EndedUtc = clock.GetUtcNow().UtcDateTime,
            Child = null,
        });
        return closed is RoleJobWrite.Written ? string.Empty : $"the run's job could not be closed lost ({closed.GetType().Name})";
    }

    private string ResultOf(string jobId, IReadOnlyList<WorkTaskRecord> tasks, RoleJobFolder folder)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("workId", jobId);
            json.WriteString("outcome", "lost");
            json.WriteString("stop", "lost");
            json.WriteStartObject("counts");
            foreach (var group in tasks.GroupBy(task => task.State).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                json.WriteNumber(group.Key, group.Count());
            }

            json.WriteEndObject();
            json.WriteStartArray("tasks");
            foreach (var task in tasks)
            {
                json.WriteStartObject();
                json.WriteString("node", task.Node);
                json.WriteString("state", task.State);
                json.WriteString("reason", task.Reason);
                json.WriteString("stop", task.Stop);
                json.WriteString("candidate", task.Candidate);
                json.WriteString("childJobId", task.ChildJobId);
                json.WriteString("lastChildState", task.LastChildState);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("pending");
            foreach (var round in new PendingResolutions(folder.Location, clock).List(removeResolved: false).Pending)
            {
                json.WriteStartObject();
                json.WriteString("task", round.Task);
                json.WriteNumber("round", round.Round);
                json.WriteString("commit", round.Commit);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    // ---------- step 4 ----------

    private async Task<string> CleanedAsync(WorkRunRead.Found? found, string jobId, CancellationToken ct)
    {
        if (worktrees is not null && found is not null)
        {
            var prefix = $"{CandidateWorktree.FolderPrefix}{jobId}-";
            foreach (var path in await worktrees.StrandedAsync(found.Run.RepoPath, ct))
            {
                var name = Path.GetFileName(path);
                if (name.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(name[prefix.Length..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
                    && await worktrees.RemoveAsync(found.Run.RepoPath, jobId, number, ct) is CandidateWorktreeOutcome.Refused refused)
                {
                    return $"the candidate worktree {path} could not be removed: {refused.Sentence}";
                }
            }
        }

        return broker?.DropDead() ?? string.Empty;
    }
}
