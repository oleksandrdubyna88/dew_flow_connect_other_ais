using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Worktrees;

namespace CoaiMcp.Server.Work;

/// <summary>What the base check of a run came to (epoch 3 E5 s5 t5).</summary>
internal abstract record BaseCheckAnswer
{
    private BaseCheckAnswer()
    {
    }

    /// <summary>A green record stands for the check id of the start commit: no check ran, and the run goes on.</summary>
    public sealed record GreenAlready(string CheckId) : BaseCheckAnswer;

    /// <summary>The run checked the start commit one time, it was green, and the record (source <c>base</c>) is written: the run goes on.</summary>
    public sealed record CheckedGreen(string CheckId) : BaseCheckAnswer;

    /// <summary>
    /// The run ends <c>failed</c> with this stop word: <c>base-red</c> for a red round, <c>not-configured</c>, <c>toolchain-refused</c> or the checks' own word for the rest (<c>coder-boundary</c>, <c>no-slot</c>, <c>checks-changed-tree</c>, <c>worktree-refused</c>, <c>record-failed</c>). <see cref="Digest"/> is what the failed step said.
    /// </summary>
    public sealed record Ended(string Stop, string Sentence, IReadOnlyList<DigestItem> Digest) : BaseCheckAnswer;
}

/// <summary>
/// The base check (epoch 3 E5 s5 t5; the owner's answer of 2026-11-25 to question 5 of the E4 spec; R7): before the first coder job a run looks for a green record of the check id of its START commit — the base of the id is the commit itself — and, with none, checks the start commit one time through
/// <see cref="ICandidateChecker"/> (a heavy slot, the check boundary), the same road as the checks of a candidate.
/// </summary>
/// <remarks>
/// <para><b>A record stands only for this id</b> (plan gate F0): the lookup is by the check id and goes through <see cref="IntegrationRule"/>, so a record of the SAME tree under another check id — other checks — does not stand and the start commit is checked.</para>
/// <para><b>Green</b> writes the record with the source <c>base</c> (the request carries it), and the run goes on. <b>Anything else ends the run</b> <c>failed</c>: red is <c>base-red</c>; <c>not_configured</c> and <c>toolchain_refused</c> keep their own words, as does any other state of the round that is not green.</para>
/// <para>No other task of the epic depends on this one: the run's loop calls <see cref="RunAsync"/> once, before the first coder, and a build without this task starts the coders at once.</para>
/// </remarks>
internal sealed class BaseCheck(CandidateGit git, ICandidateChecker checker, GreenTrees trees)
{
    /// <summary>The number of the base check among the candidates of its run: the candidates of the lane count from 2.</summary>
    public const int Number = 1;

    /// <summary>The stop word of a red start commit.</summary>
    public const string BaseRed = "base-red";

    public async Task<BaseCheckAnswer> RunAsync(string repoPath, string repositoryId, string runId, string startCommit, string logFolder, CancellationToken ct)
    {
        var tree = await git.TreeOfAsync(repoPath, startCommit, ct);
        if (!tree.Ok)
        {
            return new BaseCheckAnswer.Ended("git-failed", $"the tree of the start commit could not be read: {tree.Sentence}", []);
        }

        var checkId = await checker.CheckIdOfAsync(repoPath, startCommit, startCommit, ct);
        var record = checkId is null ? null : trees.Find(repositoryId, checkId);
        if (!IntegrationRule.Decide(checkId, record is null ? null : new GreenClaim(record.CheckId, record.CommitTree), tree.Value, tree.Value).RunChecks)
        {
            return new BaseCheckAnswer.GreenAlready(checkId!);
        }

        var result = await checker.RunAsync(new CandidateCheckRequest(repoPath, repositoryId, runId, Number, startCommit, startCommit, logFolder, GreenTrees.SourceBase), ct);

        return result.State switch
        {
            CandidateChecksResult.Green => new BaseCheckAnswer.CheckedGreen(result.CheckId),
            CandidateChecksResult.Red => new BaseCheckAnswer.Ended(BaseRed, result.Note, result.Digest),
            _ => new BaseCheckAnswer.Ended(result.Stop.Length > 0 ? result.Stop : result.State, result.Note, result.Digest),
        };
    }
}
