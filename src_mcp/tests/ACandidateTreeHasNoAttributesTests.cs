using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E5-M6 of the security verify of E5 s3 (t3, SPEC section E step 1: "no filter of the repository takes part"): a candidate's worktree is checked out at the CANDIDATE, so its <c>.gitattributes</c> is what the coder's head wrote, and that file must not choose which filter program of the person's configuration runs on the host — at <c>worktree add</c> (smudge)
/// and at the <c>clean</c> and <c>status</c> before the round (clean). No attribute is read in a candidate's tree: the attribute source is the empty tree, the system file is off, the global file is <c>/dev/null</c>.
/// </summary>
/// <remarks>Real git, a scratch home and an isolated configuration (<see cref="CandidateScratchGit"/>); the only program is a marker script. The configuration is written after the set-up commits, so the set-up runs no filter.</remarks>
public sealed class ACandidateTreeHasNoAttributesTests
{
    private static readonly CandidateTrailers Trailers = new("e5-s3-fix", "r20261201101010-0a1b2c3d", "w20261201101010-0a1b2c3d");

    private static async Task<(string Candidate, CandidateScratchGit Scratch)> HeadWithAFilterAsync(CandidateChecksRig rig, CandidateScratchGit scratch)
    {
        var withAttributes = await rig.Bed.CommitAsync("b1a", rig.B1, "b1a: a .gitattributes that names a filter", (".gitattributes", "* filter=pwn\n"));
        var made = await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, withAttributes, rig.H, Trailers);
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());
        var smudge = scratch.Program("filter-smudge", "cat");
        var clean = scratch.Program("filter-clean", "cat");
        scratch.WriteConfig($"[filter \"pwn\"]\n\tsmudge = sh {smudge}\n\tclean = sh {clean}\n");

        return (((CandidateOutcome.Made)made).Commit, scratch);
    }

    [Fact]
    public async Task M6_AFilterNamedOnlyByTheHeadsGitattributes_RunsNoProgram_InTheRound_AndTheRoundIsGreen()
    {
        using var scratch = new CandidateScratchGit();
        await using var rig = await CandidateChecksRig.CreateAsync(wrap: scratch.Wrap);
        var (candidate, _) = await HeadWithAFilterAsync(rig, scratch);

        var result = await rig.Checks.RunAsync(rig.Request(candidate: candidate));

        scratch.Ran().Should().BeEmpty("neither the checkout, nor the clean and the two status of the round ran a filter program: " + result.Note);
        result.State.Should().Be(CandidateChecksResult.Green, "the tree is the bytes of the commit, and a tree with no filter is clean: " + result.Note);
    }
}
