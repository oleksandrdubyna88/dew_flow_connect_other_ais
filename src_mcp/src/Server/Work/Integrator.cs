using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Worktrees;

namespace CoaiMcp.Server.Work;

/// <summary>One task at the door of the lane (epoch 3 E5 s3 t4).</summary>
/// <param name="RepoPath">The main repository's work folder.</param>
/// <param name="RepositoryId">The repository id of the green records.</param>
/// <param name="Branch">The integration branch, <c>refs/heads/work/…</c>.</param>
/// <param name="CoderRef">The job's own branch, <c>refs/heads/coder/&lt;jobId&gt;</c>, at <paramref name="JobHead"/>.</param>
/// <param name="TaskId">The task, for the trailer <c>Coai-Task</c>.</param>
/// <param name="JobId">The coder job, for the trailer <c>Coai-Job</c>.</param>
/// <param name="WorkId">The run, for the trailer <c>Coai-Work</c>.</param>
/// <param name="JobHead">H: the green head of the job.</param>
/// <param name="CodeRoundTree">The tree id of the commit that the task's last resolved code round read.</param>
/// <param name="RunId">The run id the candidate worktree and units are named from.</param>
/// <param name="Number">The number of this candidate in its run.</param>
/// <param name="LogFolder">The run's folder for this candidate's logs.</param>
internal sealed record IntegrationRequest(string RepoPath, string RepositoryId, string Branch, string CoderRef, string TaskId, string JobId, string WorkId, string JobHead, string CodeRoundTree, string RunId, int Number, string LogFolder);

/// <summary>How the lane of a task ended: the branch moved to a candidate, or the task ended with a word and no branch of the lane moved past what <see cref="Ended.Stop"/> says.</summary>
internal abstract record IntegrationOutcome
{
    /// <summary>The branch moved from <paramref name="PreviousHead"/> to <paramref name="Candidate"/>; <paramref name="ChecksRan"/> and <paramref name="GateRan"/> say whether a round and a code round were needed.</summary>
    public sealed record Merged(string Candidate, string PreviousHead, bool ChecksRan, bool GateRan) : IntegrationOutcome;

    /// <summary>
    /// The task ends with <paramref name="Stop"/>: <c>merge-conflict</c>, <c>merge-refused</c>, <c>candidate-red</c>, <c>checks-changed-tree</c>, <c>not-configured</c>, <c>toolchain-refused</c>, <c>coder-boundary</c>, <c>integration-moved</c>, <c>integration-branch-missing</c>, <c>stale</c>, <c>coder-ref-moved</c>, <c>git-failed</c>, or the word of a gate that did not resolve.
    /// </summary>
    public sealed record Ended(string Stop, string Sentence) : IntegrationOutcome
    {
        /// <summary>The conflicted paths of <c>merge-conflict</c>.</summary>
        public IReadOnlyList<string> Paths { get; init; } = [];

        /// <summary>The digest of a <c>candidate-red</c>.</summary>
        public IReadOnlyList<DigestItem> Digest { get; init; } = [];
    }

    private IntegrationOutcome() { }
}

/// <summary>What the fence answers to one protected ref write.</summary>
internal abstract record FenceAnswer
{
    /// <summary>The fence was held, the compare held, and the write ran: here is its answer.</summary>
    public sealed record Done(AdvanceOutcome Outcome) : FenceAnswer;

    /// <summary>The run does not hold the right to write any more: nothing was written.</summary>
    public sealed record Stale(string Sentence) : FenceAnswer;

    private FenceAnswer() { }
}

/// <summary>
/// The one step that protects a ref write (plan gate F2; C11): the seam takes the fence, compares what must still be true, runs <paramref name="write"/> — which is <see cref="CandidateGit.AdvanceAsync"/> with its old value — and lets the fence go. The integrator hands the write over and compares nothing itself.
/// </summary>
internal interface IRefFence
{
    /// <summary>Runs <paramref name="write"/> inside the fence, or answers <see cref="FenceAnswer.Stale"/> and writes nothing. <paramref name="what"/> names the write: <c>coder-ref</c> or <c>branch</c>.</summary>
    Task<FenceAnswer> WriteAsync(string what, Func<CancellationToken, Task<AdvanceOutcome>> write, CancellationToken ct);
}

/// <summary>How the code round on a candidate ended.</summary>
internal abstract record GateRoundAnswer
{
    /// <summary>The gate advanced: the lane goes on.</summary>
    public sealed record Resolved : GateRoundAnswer;

    /// <summary>The task does not merge: <paramref name="Stop"/> is its end word.</summary>
    public sealed record NotResolved(string Stop, string Sentence) : GateRoundAnswer;

    private GateRoundAnswer() { }
}

/// <summary>The code round on the candidate (SPEC section E step 3, section F): called with the candidate and the integration head, after <c>coder/&lt;jobId&gt;</c> was moved forward to the candidate and before the branch moves.</summary>
internal interface IGateRound
{
    /// <summary>Runs the round on <paramref name="candidate"/> with the base <paramref name="integrationHead"/> and answers whether the stage advanced.</summary>
    Task<GateRoundAnswer> RunAsync(string candidate, string integrationHead, CancellationToken ct);
}

/// <summary>
/// The lane of one task, from the candidate to the advance (epoch 3 E5 s3 t4; SPEC section E; security of the ref writes): the candidate is made on the integration head; the checks run unless a green record stands for its check id (<see cref="IntegrationRule"/>); when the whole tree differs from what the task's last code round read,
/// <c>coder/&lt;jobId&gt;</c> moves forward to the candidate and the gate runs again on it; the branch moves from its old head to the candidate, and only from it.
/// </summary>
/// <remarks>
/// <para><b>One task in the lane at a time.</b> The candidate is made on the head the branch has now, and the branch moves from that head: two tasks in the lane at once would both read the same head and one would end <c>integration-moved</c> for nothing. A task that asks while another is in the lane waits for its turn.</para>
/// <para><b>Each ref write is one step of a seam</b> (<see cref="IRefFence"/>): the integrator hands over the write — the call of <see cref="CandidateGit"/> with the old value — and the seam holds the fence, compares and then runs it. This class compares nothing and holds nothing: a seam that answers stale wrote nothing, and the task ends <c>stale</c>.
/// A branch that is not at the head the candidate was made on is not moved (the old value is named in the write): the task ends <c>integration-moved</c>, and whatever moved it is left as it is.</para>
/// <para><b>Nothing moves for a task that does not merge.</b> A conflict, a refused merge, a red or untrusted round, a gate that did not resolve: the branch stays where it was. The job's own branch moves only after the checks were green and only to a candidate that has the job's head as its parent.</para>
/// </remarks>
internal sealed class Integrator(CandidateGit git, ICandidateChecker checker, GreenTrees trees, IRefFence fence, IGateRound gate)
{
    /// <summary>The name of the fenced write of the job's own branch.</summary>
    public const string CoderRefWrite = "coder-ref";

    /// <summary>The name of the fenced write of the integration branch.</summary>
    public const string BranchWrite = "branch";

    private readonly SemaphoreSlim _lane = new(1, 1);

    /// <summary>Takes the task through the lane. A task that asks while another is in the lane waits.</summary>
    public async Task<IntegrationOutcome> IntegrateAsync(IntegrationRequest request, CancellationToken ct = default)
    {
        await _lane.WaitAsync(ct);
        try
        {
            return await LaneAsync(request, ct);
        }
        finally
        {
            _lane.Release();
        }
    }

    private async Task<IntegrationOutcome> LaneAsync(IntegrationRequest request, CancellationToken ct)
    {
        var head = await git.ValueOfAsync(request.RepoPath, request.Branch, ct);
        if (!head.Ok)
        {
            return new IntegrationOutcome.Ended("integration-branch-missing", head.Sentence);
        }

        var b1 = head.Value;
        var made = await git.CandidateAsync(request.RepoPath, b1, request.JobHead, new CandidateTrailers(request.TaskId, request.JobId, request.WorkId), ct);
        if (made is not CandidateOutcome.Made candidate)
        {
            return made switch
            {
                CandidateOutcome.Conflict conflict => new IntegrationOutcome.Ended("merge-conflict", $"The task conflicts with the integration branch in {conflict.Paths.Count} path(s); nothing was merged.") { Paths = conflict.Paths },
                CandidateOutcome.Refused { Reason: CandidateRefusal.MergeRefused } refused => new IntegrationOutcome.Ended("merge-refused", refused.Sentence),
                CandidateOutcome.Refused refused => new IntegrationOutcome.Ended("git-failed", refused.Sentence),
                _ => new IntegrationOutcome.Ended("git-failed", "The candidate could not be made."),
            };
        }

        var checkId = await checker.CheckIdOfAsync(request.RepoPath, candidate.Commit, b1, ct);
        var record = checkId is null ? null : trees.Find(request.RepositoryId, checkId);
        var steps = IntegrationRule.Decide(checkId, record is null ? null : new GreenClaim(record.CheckId, record.CommitTree), candidate.Tree, request.CodeRoundTree);
        if (steps.RunChecks && await ChecksEndAsync(request, candidate, b1, ct) is { } ended)
        {
            return ended;
        }

        if (steps.CodeRoundAgain && await GateEndAsync(request, candidate, b1, ct) is { } notResolved)
        {
            return notResolved;
        }

        var advanced = await fence.WriteAsync(BranchWrite, token => git.AdvanceAsync(request.RepoPath, request.Branch, candidate.Commit, b1, ct: token), ct);

        return advanced switch
        {
            FenceAnswer.Done { Outcome: AdvanceOutcome.Moved } => new IntegrationOutcome.Merged(candidate.Commit, b1, steps.RunChecks, steps.CodeRoundAgain),
            FenceAnswer.Done { Outcome: AdvanceOutcome.Stale stale } => new IntegrationOutcome.Ended("integration-moved", $"The integration branch is at {stale.Actual}, not at {stale.Expected} that the candidate was made on; it was not moved."),
            FenceAnswer.Done { Outcome: AdvanceOutcome.Refused refused } => new IntegrationOutcome.Ended("git-failed", refused.Sentence),
            FenceAnswer.Stale stale => new IntegrationOutcome.Ended("stale", stale.Sentence),
            _ => new IntegrationOutcome.Ended("git-failed", "The integration branch was not moved."),
        };
    }

    /// <summary>The round of checks on the candidate: null when it was green, else the end of the task.</summary>
    private async Task<IntegrationOutcome.Ended?> ChecksEndAsync(IntegrationRequest request, CandidateOutcome.Made candidate, string b1, CancellationToken ct)
    {
        var result = await checker.RunAsync(new CandidateCheckRequest(request.RepoPath, request.RepositoryId, request.RunId, request.Number, candidate.Commit, b1, request.LogFolder), ct);

        return result.IsGreen ? null : new IntegrationOutcome.Ended(result.Stop.Length > 0 ? result.Stop : result.State, result.Note) { Digest = result.Digest };
    }

    /// <summary>The job's own branch forward to the candidate, then the code round on it: null when the stage advanced, else the end of the task.</summary>
    private async Task<IntegrationOutcome.Ended?> GateEndAsync(IntegrationRequest request, CandidateOutcome.Made candidate, string b1, CancellationToken ct)
    {
        var moved = await fence.WriteAsync(CoderRefWrite, token => git.AdvanceAsync(request.RepoPath, request.CoderRef, candidate.Commit, request.JobHead, ct: token), ct);
        switch (moved)
        {
            case FenceAnswer.Stale stale:
                return new IntegrationOutcome.Ended("stale", stale.Sentence);
            case FenceAnswer.Done { Outcome: AdvanceOutcome.Stale behind }:
                return new IntegrationOutcome.Ended("coder-ref-moved", $"The job's branch is at {behind.Actual}, not at {behind.Expected}; it was not moved.");
            case FenceAnswer.Done { Outcome: AdvanceOutcome.Refused refused }:
                return new IntegrationOutcome.Ended("git-failed", refused.Sentence);
            case FenceAnswer.Done { Outcome: AdvanceOutcome.Moved }:
                break;
            default:
                return new IntegrationOutcome.Ended("git-failed", "The job's branch was not moved.");
        }

        return await gate.RunAsync(candidate.Commit, b1, ct) is GateRoundAnswer.NotResolved notResolved ? new IntegrationOutcome.Ended(notResolved.Stop, notResolved.Sentence) : null;
    }
}
