using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The "should" findings E5-S9 to E5-S16 of the security verify of E5 s3 (t1 and t3, and t2 where the lane trusts it): each is small, and each has a test that fails without it.
/// </summary>
public sealed class ACandidateShouldFixesTests
{
    private static readonly CandidateTrailers Trailers = new("e5-s3-fix", "r20261201101010-0a1b2c3d", "w20261201101010-0a1b2c3d");

    private const string WorkRef = "refs/heads/work/f/e";

    // ---------- S9: a work ref moves forward, too ----------

    [Fact]
    public async Task S9_AWorkRef_CannotBeMovedBack_ToACommitThatIsNotAnAncestorOfTheNewOne()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("c", bed.Base, "two", ("one.txt", "2\n"));
        (await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, two, CandidateGit.ZeroId)).Should().BeOfType<AdvanceOutcome.Moved>();

        var back = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, two);

        back.Should().BeOfType<AdvanceOutcome.Refused>().Which.Reason.Should().Be(AdvanceRefusal.NotForward);
        (await bed.RefAsync(WorkRef)).Should().Be(two, "nothing moved back");
    }

    // ---------- S10: a ref that a worktree has checked out is not moved ----------

    [Fact]
    public async Task S10_AWorkRef_ThatALinkedWorktreeHasCheckedOut_IsNotMoved()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("c", bed.Base, "two", ("one.txt", "2\n"));
        await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, CandidateGit.ZeroId);
        var folder = Path.Combine(bed.Parent, "person-tree");
        // testsToDelete-exempt: raw-worktree — the folder is inside this bed's own TempDir folder and is removed in the finally below
        await bed.GitOkAsync(bed.Repo.Path, ["worktree", "add", "-q", folder, "work/f/e"]);
        try
        {
            var outcome = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, two, one);

            var refused = outcome.Should().BeOfType<AdvanceOutcome.Refused>().Subject;
            refused.Reason.Should().Be(AdvanceRefusal.BadRef);
            refused.Sentence.Should().Contain("checked out");
            (await bed.RefAsync(WorkRef)).Should().Be(one, "the ref a person has checked out is not moved under their feet");
        }
        finally
        {
            await bed.GitOkAsync(bed.Repo.Path, ["worktree", "remove", "--force", folder]);
        }
    }

    [Fact]
    public async Task S15_TheSweep_LeavesTheTreeOfARunThatIsAlive_InThisOrAnotherProcess_AndTakesItWhenTheRunIsGone()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var other = new CandidateWorktree(rig.Bed.Launcher, rig.CoderRoot);
        var started = (CandidateWorktreeOutcome.Started)await rig.Worktrees.StartAsync(rig.Bed.Repo.Path, "live1", 1, rig.Candidate, holdLive: true);

        var whileAlive = await other.SweepAsync(rig.Bed.Repo.Path);
        var strandedWhileAlive = await other.StrandedAsync(rig.Bed.Repo.Path);

        whileAlive.Should().Be(0, "the run holds its live mark: its tree is not a stranded one");
        strandedWhileAlive.Should().BeEmpty();
        Directory.Exists(started.Path).Should().BeTrue();
        started.Live.Should().NotBeNull();

        started.Live!.Dispose();
        var afterwards = await other.SweepAsync(rig.Bed.Repo.Path);

        afterwards.Should().Be(1, "the run is gone (its mark is let go, as the kernel does for a dead process): the sweep takes the tree");
        Directory.Exists(started.Path).Should().BeFalse();
    }
}
