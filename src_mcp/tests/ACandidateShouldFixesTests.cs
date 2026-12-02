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

    [Fact]
    public async Task S9_AWorkRef_MovesForward_AndStartsFromTheZeroId()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("c", bed.Base, "two", ("one.txt", "2\n"));

        var made = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, CandidateGit.ZeroId);
        var forward = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, two, one);

        made.Should().BeOfType<AdvanceOutcome.Moved>();
        forward.Should().BeOfType<AdvanceOutcome.Moved>();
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
    public async Task S10_AWorkRef_TheMainCheckoutIsOn_IsNotMoved()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("c", bed.Base, "two", ("one.txt", "2\n"));
        await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, CandidateGit.ZeroId);
        await bed.GitOkAsync(bed.Repo.Path, ["checkout", "-q", "work/f/e"]);

        var outcome = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, two, one);

        outcome.Should().BeOfType<AdvanceOutcome.Refused>().Which.Sentence.Should().Contain("checked out");
        (await bed.RefAsync(WorkRef)).Should().Be(one);
    }

    // ---------- S11: only exit code 1 means "not symbolic" ----------

    [Fact]
    public async Task S11_ABrokenRepository_ExitCode128OfSymbolicRef_IsNotTakenForNotSymbolic()
    {
        await using var bed = await CandidateRepoBed.CreateAsync(request => request.Arguments.Contains("symbolic-ref") ? new ProcessResult(128, string.Empty, "fatal: not a git repository", false) : null);
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));

        var outcome = await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, CandidateGit.ZeroId);

        outcome.Should().BeOfType<AdvanceOutcome.Refused>().Which.Reason.Should().Be(AdvanceRefusal.BadRef);
        (await bed.RefAsync(WorkRef)).Should().BeEmpty("nothing was written");
    }

    // ---------- S12: the system attributes file and the signature display ----------

    [Fact]
    public async Task S12_EveryCandidateGitCommand_HasNoSystemAttributes_AndNoSignatureDisplay()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("d", bed.Base, "two", ("two.txt", "2\n"));
        await bed.Git.AdvanceAsync(bed.Repo.Path, WorkRef, one, CandidateGit.ZeroId);
        var seen = bed.Launcher.Requests.Count;

        await bed.Git.CandidateAsync(bed.Repo.Path, one, two, Trailers);
        await bed.Git.MergedTasksAsync(bed.Repo.Path, WorkRef);

        var mine = bed.Launcher.Requests.Skip(seen).Where(request => request.Executable == "git").ToList();
        mine.Should().NotBeEmpty();
        mine.Should().OnlyContain(request => request.Environment.ContainsKey("GIT_ATTR_NOSYSTEM") && request.Environment["GIT_ATTR_NOSYSTEM"] == "1");
        mine.Where(request => request.Arguments.Contains("log")).Should().NotBeEmpty().And.OnlyContain(request => string.Join(' ', request.Arguments).Contains("log.showSignature=false"));
    }

    [Fact]
    public async Task S12_ALogOfAHistoryWithASignedCommit_StartsNoGpgProgram_EvenWhenTheConfigurationShowsSignatures()
    {
        using var scratch = new CandidateScratchGit();
        await using var bed = await CandidateRepoBed.CreateAsync(wrap: scratch.Wrap);
        var tree = (await bed.GitAsync("rev-parse", $"{bed.Base}^{{tree}}"));
        var commit = $"tree {tree}\nparent {bed.Base}\nauthor a <a@b> 1700000000 +0000\ncommitter a <a@b> 1700000000 +0000\ngpgsig -----BEGIN PGP SIGNATURE-----\n \n x\n -----END PGP SIGNATURE-----\n\nsigned\n";
        var made = await bed.Launcher.RunAsync(new ProcessRequest("git", ["hash-object", "-t", "commit", "-w", "--stdin"], bed.Repo.Path) { StdIn = commit });
        made.ExitCode.Should().Be(0, made.StdErr);
        await bed.GitOkAsync(bed.Repo.Path, ["update-ref", WorkRef, made.StdOut.Trim()]);
        var gpg = scratch.Program("gpg-program", "exit 1");
        scratch.WriteConfig($"[log]\n\tshowSignature = true\n[gpg]\n\tprogram = {gpg}\n");

        var found = await bed.Git.MergedTasksAsync(bed.Repo.Path, WorkRef);

        scratch.Ran().Should().BeEmpty("log.showSignature must not start gpg.program for a commit of the history");
        found.Should().BeOfType<MergedTasksOutcome.Found>();
    }

    // ---------- S13: the paths of a conflict are spelled and counted ----------

    [Fact]
    public async Task S13_TheConflictPaths_AreSpelled_NeverRaw_AndTheirCountIsCapped()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var odd = "evil\u202Epath.txt";
        var many = Enumerable.Range(0, 70).Select(n => ($"c/f{n:00}.txt", (string?)"one\n")).Append((odd, "one\n")).ToArray();
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", many);
        var h = await bed.CommitAsync("h", bed.Base, "h", [.. many.Select(item => (item.Item1, (string?)"two\n"))]);

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        var conflict = outcome.Should().BeOfType<CandidateOutcome.Conflict>(outcome.ToString()).Subject;
        conflict.Paths.Count.Should().BeLessThanOrEqualTo(CandidateGit.MostConflictPaths, "the list is capped");
        conflict.Total.Should().Be(71, "the count of all conflicting paths is kept");
        conflict.Paths.Should().NotContain(path => path.Contains('\u202E'), "a path with unusual characters is spelled by a fixed phrase, never raw");
    }

    // ---------- S15: a removal that fails leaves a line ----------

    [Fact]
    public async Task S15_ATreeThatCouldNotBeRemoved_IsSaidInTheNote_NotLost()
    {
        string? root = null;
        await using var rig = await CandidateChecksRig.CreateAsync(afterWorktree: tree =>
        {
            root = Path.GetDirectoryName(tree)!;
            SetWritable(root, false);

            return Task.CompletedTask;
        });
        try
        {
            var result = await rig.Checks.RunAsync(rig.Request());

            result.Note.Should().Contain("could not be removed", "a tree that stays is said, with where it is");
        }
        finally
        {
            if (root is not null)
            {
                SetWritable(root, true);
            }
        }
    }

    private static void SetWritable(string folder, bool writable)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(folder, writable ? UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute : UnixFileMode.UserRead | UnixFileMode.UserExecute);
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

    // ---------- S16: the green record folder is no link ----------

    [Fact]
    public void S16_AGreenRecordFolder_ThatIsALink_IsNeitherReadNorWritten()
    {
        using var work = TempDir.For("green-link-");
        var trees = new GreenTrees(work.At("data"), TimeProvider.System);
        var elsewhere = work.At("elsewhere");
        Directory.CreateDirectory(elsewhere);
        Directory.CreateDirectory(Path.GetDirectoryName(trees.FolderOf(CandidateChecksRig.RepositoryId))!);
        File.CreateSymbolicLink(trees.FolderOf(CandidateChecksRig.RepositoryId), elsewhere);
        var inputs = new CoaiMcp.Core.Toolchain.CheckIdInputs(new string('a', 40), new string('b', 40), new string('c', 64), 1);

        var written = trees.Record(CandidateChecksRig.RepositoryId, inputs, new string('d', 40), GreenTrees.SourceCandidate);

        written.Should().BeOfType<GreenWrite.Refused>("the repository's folder is a link, so nothing is written through it");
        Directory.GetFileSystemEntries(elsewhere).Should().BeEmpty();
        trees.Find(CandidateChecksRig.RepositoryId, CoaiMcp.Core.Toolchain.CheckId.Hash(inputs)).Should().BeNull();
    }
}
