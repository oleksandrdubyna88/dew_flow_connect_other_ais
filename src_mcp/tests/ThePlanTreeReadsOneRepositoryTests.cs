using System.Buffers.Binary;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--plan-tree</c> and <c>--plan-report</c> count only the events of the repository the plan is read in (coai code gate on E5, 2026-12-06, findings 3 and 4). A work item is a path relative to
/// its repository, so two repositories that both hold <c>plan/epoch-1/e1-core</c> name the same item; the checkout an event was recorded in (and, for a checkout that is gone, its commit) says
/// whose it is. Every case shares ONE data folder between two checkouts, as one person's machine does.
/// </summary>
public sealed class ThePlanTreeReadsOneRepositoryTests
{
    private const string CodeGate = "CodeReview";

    [Fact]
    public void TwoRepositoriesWithTheSameRelativeItem_NeverMarkEachOtherDone()
    {
        using var a = new PlanTreeRig();
        using var b = new PlanTreeRig(shareDataWith: a);
        b.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        b.Round(PlanTreeRig.TaskOne, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "in-b");
        a.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5));
        a.Round(PlanTreeRig.TaskTwo, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "in-a");

        var inA = a.Tree().Answer;
        var inB = b.Tree().Answer;

        Status(inB, PlanTreeRig.TaskOne).Should().Be("done", "B's own job and gate");
        Status(inA, PlanTreeRig.TaskOne).Should().Be("open", "nothing of A names it: B's events are B's");
        Status(inA, PlanTreeRig.TaskTwo).Should().Be("done");
        Status(inB, PlanTreeRig.TaskTwo).Should().Be("open");
        LeftOut(inA, "anotherRepository").Should().Be(2, "B's job and B's round were read and left out, and the answer says how many");
        LeftOut(inA, "notPlaced").Should().Be(0);

        var reportA = a.Report().Answer;
        Numbers(reportA, PlanTreeRig.TaskOne).GetProperty("roleJobs").GetProperty("count").GetInt32().Should().Be(0, "the report counts only A's events too");
        Numbers(reportA, PlanTreeRig.TaskTwo).GetProperty("roleJobs").GetProperty("count").GetInt32().Should().Be(1);
        LeftOut(reportA, "anotherRepository").Should().Be(2);
    }

    [Fact]
    public void AnEventOfALinkedWorktree_CountsForItsRepository()
    {
        using var a = new PlanTreeRig();
        using var worktree = TempDir.For("coai-plan-tree-worktree-");
        var admin = Path.Combine(a.Root, ".git", "worktrees", "wt1");
        Directory.CreateDirectory(admin);
        File.WriteAllText(Path.Combine(admin, "commondir"), "../..\n");
        File.WriteAllText(Path.Combine(worktree.Path, ".git"), $"gitdir: {admin}\n");
        Directory.CreateDirectory(Path.Combine(worktree.Path, "sub"));
        a.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: worktree.Path);
        a.Round(PlanTreeRig.TaskOne, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "in-wt", checkout: Path.Combine(worktree.Path, "sub", ".."));

        var answer = a.Tree().Answer;

        Status(answer, PlanTreeRig.TaskOne).Should().Be("done", "a worktree's .git file leads to the repository's own git folder");
        LeftOut(answer, "anotherRepository").Should().Be(0);
    }

    /// <summary>A checkout reached through a symbolic link is that checkout: folders are compared at their real paths (RealPath), never as spelled.</summary>
    [Fact]
    public void AnEventRecordedThroughALinkToTheCheckout_CountsForItsRepository()
    {
        using var a = new PlanTreeRig();
        using var elsewhere = TempDir.For("coai-plan-tree-link-");
        var link = Path.Combine(elsewhere.Path, "via-link");
        Directory.CreateSymbolicLink(link, a.Root);
        a.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: link);
        a.Round(PlanTreeRig.TaskOne, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "via-link", checkout: link);

        var answer = a.Tree().Answer;

        Status(answer, PlanTreeRig.TaskOne).Should().Be("done", "the link leads to this repository's own checkout");
        LeftOut(answer, "anotherRepository").Should().Be(0, "a link to the checkout is not another repository");
    }

    /// <summary>Events whose checkout names no folder are placed one by one: the commit of one never places another.</summary>
    [Fact]
    public void EventsWithNoFolder_ArePlacedEachByItsOwnCommit()
    {
        using var a = new PlanTreeRig();
        const string loose = "0123456789abcdef0123456789abcdef01234567";
        var objects = Path.Combine(a.Root, ".git", "objects");
        Directory.CreateDirectory(Path.Combine(objects, loose[..2]));
        File.WriteAllText(Path.Combine(objects, loose[..2], loose[2..]), "x");
        a.Cons(PlanTreeRig.TaskThree, PlanTreeRig.Stamp(1), PlanTreeRig.Stamp(2), checkout: string.Empty, commit: loose);
        a.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: string.Empty);

        var answer = a.Tree().Answer;

        Status(answer, PlanTreeRig.TaskThree).Should().Be("in-progress", "its own commit is an object of this repository");
        LeftOut(answer, "notPlaced").Should().Be(1, "the job names no folder and no commit; the consultation's commit is not its commit");
    }

    [Fact]
    public void ACheckoutThatIsGone_CountsOnlyWhenACommitRecordedThereIsAnObjectOfTheRepository()
    {
        using var a = new PlanTreeRig();
        const string loose = "0123456789abcdef0123456789abcdef01234567";
        const string packed = "89abcdef0123456789abcdef0123456789abcdef";
        const string foreign = "fedcba9876543210fedcba9876543210fedcba98";
        var objects = Path.Combine(a.Root, ".git", "objects");
        Directory.CreateDirectory(Path.Combine(objects, loose[..2]));
        File.WriteAllText(Path.Combine(objects, loose[..2], loose[2..]), "x");
        WritePackIndex(Path.Combine(objects, "pack", "pack-test.idx"), ["0000000000000000000000000000000000000001", packed, "ffffffffffffffffffffffffffffffffffffffff"]);
        var gone = (string name) => Path.Combine(a.Root + "-" + name);

        // The job names no commit; the round recorded in the same (removed) checkout does, and that commit is a loose object of A: the checkout was A's.
        a.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: gone("loose"));
        a.Round(PlanTreeRig.TaskOne, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "gone-loose", checkout: gone("loose"), commit: loose);
        a.Cons(PlanTreeRig.TaskThree, PlanTreeRig.Stamp(1), PlanTreeRig.Stamp(2), checkout: gone("packed"), commit: packed);
        a.Job(PlanTreeRig.TaskTwo, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: gone("foreign"));
        a.Round(PlanTreeRig.TaskTwo, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "gone-foreign", checkout: gone("foreign"), commit: foreign);

        var answer = a.Tree().Answer;

        Status(answer, PlanTreeRig.TaskOne).Should().Be("done", "the checkout is gone, but its commit is an object of this repository");
        Status(answer, PlanTreeRig.TaskThree).Should().Be("in-progress", "a commit found in a pack index places the checkout too");
        Status(answer, PlanTreeRig.TaskTwo).Should().Be("open", "nothing ties that gone checkout to this repository");
        LeftOut(answer, "notPlaced").Should().Be(2, "the job and the round of the checkout nothing places");
    }

    /// <summary>A commit recorded under ANOTHER feature still places the checkout: the feature filter chooses what is counted, never what is evidence (CodeRabbit on #1102).</summary>
    [Fact]
    public void AGoneCheckout_IsPlacedByACommitRecordedUnderAnotherFeature_AndThatEventIsNotCounted()
    {
        using var a = new PlanTreeRig();
        const string loose = "0123456789abcdef0123456789abcdef01234567";
        var objects = Path.Combine(a.Root, ".git", "objects");
        Directory.CreateDirectory(Path.Combine(objects, loose[..2]));
        File.WriteAllText(Path.Combine(objects, loose[..2], loose[2..]), "x");
        var gone = a.Root + "-gone";
        a.Cons("other/epoch-1/e1-x/stories/s1-x/tasks/t1-x", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(1), checkout: gone, commit: loose);
        a.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(2), PlanTreeRig.Stamp(5), checkout: gone);
        a.Round(PlanTreeRig.TaskOne, CodeGate, "proceed", PlanTreeRig.Stamp(6), PlanTreeRig.Stamp(8), session: "gone", checkout: gone);

        var answer = a.Tree().Answer;

        Status(answer, PlanTreeRig.TaskOne).Should().Be("done", "the consultation's commit, under another feature, places the checkout the job and the gate were made in");
        LeftOut(answer, "notPlaced").Should().Be(0);
        LeftOut(answer, "anotherRepository").Should().Be(0, "the consultation is outside this feature: it is neither kept nor counted as left out");
        PlanTreeRig.Item(answer, PlanTreeRig.Feature).GetProperty("rollup").GetProperty("cons").GetInt32().Should().Be(0, "it does not enter this feature's totals");
    }

    /// <summary>An item whose folder is gone is listed as unlisted, and its rollup holds the events below it, as a listed item's does (CodeRabbit on #1102).</summary>
    [Fact]
    public void AnUnlistedItem_RollsUpTheEventsBelowIt()
    {
        using var a = new PlanTreeRig();
        const string gone = PlanTreeRig.Epoch + "/e9-gone";
        a.Round(gone, CodeGate, "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(1), session: "epic");
        a.Round(gone + "/stories/s1-x/tasks/t1-x", CodeGate, "proceed", PlanTreeRig.Stamp(2), PlanTreeRig.Stamp(3), session: "task");

        var unlisted = a.Report().Answer.GetProperty("unlisted").EnumerateArray().Single(one => one.GetProperty("path").GetString() == gone);

        unlisted.GetProperty("rounds").GetInt32().Should().Be(1, "its own events");
        unlisted.GetProperty("rollup").GetProperty("rounds").GetInt32().Should().Be(2, "and the task below it");
    }

    /// <summary>A .git file or a commondir file with a NUL in its pointer is a pointer that cannot be followed: the checkout is not placed by it, and nothing throws (CodeRabbit on #1102).</summary>
    [Theory]
    [InlineData("git")]
    [InlineData("commondir")]
    public void ADamagedPointer_IsNotFollowed_AndTheTreeIsStillAnswered(string damaged)
    {
        using var a = new PlanTreeRig();
        using var worktree = TempDir.For("coai-plan-tree-damaged-");
        var admin = Path.Combine(a.Root, ".git", "worktrees", "wt1");
        Directory.CreateDirectory(admin);
        File.WriteAllText(Path.Combine(admin, "commondir"), damaged == "commondir" ? "../\0..\n" : "../..\n");
        File.WriteAllText(Path.Combine(worktree.Path, ".git"), damaged == "git" ? $"gitdir: {admin}\0x\n" : $"gitdir: {admin}\n");
        a.Job(PlanTreeRig.TaskOne, "succeeded", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(5), checkout: worktree.Path);

        var (code, answer, err) = a.Tree();

        code.Should().Be(0, err);
        LeftOut(answer, "notPlaced").Should().Be(1, "a pointer with a NUL leads nowhere, and the job names no commit");
    }

    private static string Status(JsonElement answer, string path) => PlanTreeRig.Item(answer, path).GetProperty("status").GetString()!;

    private static int LeftOut(JsonElement answer, string why) => answer.GetProperty("leftOut").GetProperty(why).GetInt32();

    private static JsonElement Numbers(JsonElement report, string path) => PlanTreeRig.Item(report, path);

    /// <summary>A pack index of version 2 (<c>gitformat-pack</c>): the magic, the version, the 256 fan-out counts, then the sorted object names. The parts after the names are not read.</summary>
    private static void WritePackIndex(string file, IReadOnlyList<string> names)
    {
        var sorted = names.Select(Convert.FromHexString).OrderBy(name => Convert.ToHexString(name), StringComparer.Ordinal).ToList();
        using var stream = new MemoryStream();
        stream.Write([0xff, 0x74, 0x4f, 0x63, 0, 0, 0, 2]);
        var word = new byte[4];
        for (var first = 0; first < 256; first++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(word, (uint)sorted.Count(name => name[0] <= first));
            stream.Write(word);
        }

        foreach (var name in sorted)
        {
            stream.Write(name);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, stream.ToArray());
    }
}
