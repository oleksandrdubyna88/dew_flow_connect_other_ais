using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>What a fenced step came to: it ran and made a value, or it was refused and nothing was written.</summary>
internal abstract record FenceStep<T>
{
    private FenceStep()
    {
    }

    /// <summary>The generation was compared, the step ran, and the lock was let go: here is its value.</summary>
    public sealed record Done(T Value) : FenceStep<T>;

    /// <summary>The run does not hold the right to write: the step did not run, and <see cref="Sentence"/> says why.</summary>
    public sealed record Refused(string Sentence, bool Lost) : FenceStep<T>;
}

/// <summary>One protected write of a run: the compare of the generation and the write are ONE step under <c>job.lock</c> (plan gate F2; C11).</summary>
internal interface IWorkFence
{
    /// <summary>Runs <paramref name="write"/> inside the fence, or answers <see cref="FenceStep{T}.Refused"/> and does not run it.</summary>
    Task<FenceStep<T>> StepAsync<T>(Func<CancellationToken, Task<T>> write, CancellationToken ct);

    /// <summary>The same for a write that does not wait (a file).</summary>
    FenceStep<T> Step<T>(Func<T> write);

    /// <summary>True once any step was refused because the run lost its lease: nothing of this run writes any more.</summary>
    bool Lost { get; }
}

/// <summary>
/// The fence around every protected write of a run (epoch 3 E5 s5 t2, plan gate F2; C11): the ref writes of the Integrator, the run's state files, the pending and resolution files, the claim and the record of a child job before its start. Each is one step of the lease (<see cref="RoleLease.Guarded"/>):
/// take <c>job.lock</c>, compare the generation, write, free the lock. A taker cannot come between the compare and the write, and a run that lost its lease is refused BEFORE it writes. The lock is held for one write only.
/// </summary>
/// <remarks>The fence is also the <see cref="IRefFence"/> of the Integrator: the write it is handed is <see cref="CandidateGit.AdvanceAsync"/> with its old value.</remarks>
internal sealed class WorkFence(Func<Action, RoleJobWrite> guarded, Func<Func<Task>, Task<RoleJobWrite>> guardedAsync) : IWorkFence, IRefFence
{
    private int _lost;

    /// <summary>The fence of a run, over what the runner gives it.</summary>
    public static WorkFence For(IRoleRun run) => new(run.Guarded, run.GuardedAsync);

    /// <summary>The fence of a lease that is held directly (the recovery holds the dead run's lease).</summary>
    public static WorkFence For(RoleLease lease) => new(lease.Guarded, lease.GuardedAsync);

    public bool Lost => Volatile.Read(ref _lost) != 0;

    public async Task<FenceStep<T>> StepAsync<T>(Func<CancellationToken, Task<T>> write, CancellationToken ct)
    {
        var value = default(T);
        var ran = false;
        var answer = await guardedAsync(async () =>
        {
            value = await write(ct);
            ran = true;
        });

        return Stepped(answer, ran, value);
    }

    public FenceStep<T> Step<T>(Func<T> write)
    {
        var value = default(T);
        var ran = false;
        var answer = guarded(() =>
        {
            value = write();
            ran = true;
        });

        return Stepped(answer, ran, value);
    }

    /// <inheritdoc />
    public async Task<FenceAnswer> WriteAsync(string what, Func<CancellationToken, Task<AdvanceOutcome>> write, CancellationToken ct) =>
        await StepAsync(write, ct) switch
        {
            FenceStep<AdvanceOutcome>.Done { Value: { } outcome } => new FenceAnswer.Done(outcome),
            FenceStep<AdvanceOutcome>.Refused refused => new FenceAnswer.Stale($"the write of the {what} was refused: {refused.Sentence}"),
            _ => new FenceAnswer.Stale($"the write of the {what} did not run"),
        };

    private FenceStep<T> Stepped<T>(RoleJobWrite answer, bool ran, T? value)
    {
        switch (answer)
        {
            case RoleJobWrite.Written when ran:
                return new FenceStep<T>.Done(value!);
            case RoleJobWrite.Stale stale:
                Volatile.Write(ref _lost, 1);

                return new FenceStep<T>.Refused($"the run does not hold its job any more: the generation on disk is {stale.Current}, not the run's; nothing was written", Lost: true);
            case RoleJobWrite.Over:
                Volatile.Write(ref _lost, 1);

                return new FenceStep<T>.Refused("the run's job is over, so nothing is written for it any more", Lost: true);
            case RoleJobWrite.Gone:
                Volatile.Write(ref _lost, 1);

                return new FenceStep<T>.Refused("the run's job has no readable job.json, so nothing was written", Lost: true);
            case RoleJobWrite.Busy:
                return new FenceStep<T>.Refused($"job.lock was not free within {RoleJobFolder.LockWait.TotalSeconds:0.#} seconds, so nothing was written; try again", Lost: false);
            default:
                return new FenceStep<T>.Refused("the step did not run", Lost: false);
        }
    }
}

/// <summary>
/// The fence of the recovery of a run whose job is already OVER (epoch 3 E5 s5 t3, plan gate F3): no lease can be held for a terminal job, and none is needed — the run's old process is refused by every fence of its own (<see cref="RoleJobWrite.Over"/>), so nothing else writes these files. Used only by
/// <see cref="WorkRecovery"/> for a job that was closed before its claim was removed; the recovery of a job that is not over holds its lease and uses <see cref="WorkFence"/>.
/// </summary>
internal sealed class NoFence : IWorkFence
{
    public bool Lost => false;

    public async Task<FenceStep<T>> StepAsync<T>(Func<CancellationToken, Task<T>> write, CancellationToken ct) => new FenceStep<T>.Done(await write(ct));

    public FenceStep<T> Step<T>(Func<T> write) => new FenceStep<T>.Done(write());
}
