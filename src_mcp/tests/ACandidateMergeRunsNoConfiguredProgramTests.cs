using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E5-M7 of the security verify of E5 s3 (t1, SPEC section E step 1 and C6): no merge driver and no filter takes part in the merge, also when no attribute names one — <c>merge.default</c> makes a driver the driver of every path with no <c>merge</c> attribute, and <c>merge.renormalize</c> runs the filters on both sides — and a driver of the person's
/// that is itself named <c>text</c>, <c>binary</c> or <c>union</c> would be found before the built-in one, so the merge is refused when the configuration defines one.
/// </summary>
/// <remarks>Real git, a scratch home and an isolated configuration (<see cref="CandidateScratchGit"/>); the only program is a marker script. Both sides change a different end of one file, so the merge needs a content merge (the point where a driver or a filter would run).</remarks>
public sealed class ACandidateMergeRunsNoConfiguredProgramTests
{
    private static readonly CandidateTrailers Trailers = new("e5-s3-fix", "r20261201101010-0a1b2c3d", "w20261201101010-0a1b2c3d");

    private const string FirstChanged = "L1\nl2\nl3\nl4\nl5\nl6\nl7\nl8\nl9\n";

    private const string LastChanged = "l1\nl2\nl3\nl4\nl5\nl6\nl7\nl8\nL9\n";

    private const string BothChanged = "L1\nl2\nl3\nl4\nl5\nl6\nl7\nl8\nL9\n";

    private static async Task<(CandidateRepoBed Bed, string B1, string H)> BedAsync(CandidateScratchGit scratch)
    {
        var bed = await CandidateRepoBed.CreateAsync(wrap: scratch.Wrap);
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("a.txt", FirstChanged));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("a.txt", LastChanged));

        return (bed, b1, h);
    }

    private static async Task<string> TextOfAsync(CandidateRepoBed bed, string commit) => await bed.GitAsync("show", $"{commit}:a.txt") + "\n";

    [Fact]
    public async Task M7_MergeDefault_NamingADriver_RunsNoDriver_AndTheTreeIsTheBuiltInMerge()
    {
        using var scratch = new CandidateScratchGit();
        var (bed, b1, h) = await BedAsync(scratch);
        await using var _ = bed;
        var driver = scratch.Program("default-driver", "exit 0");
        scratch.WriteConfig($"[merge]\n\tdefault = pwn\n[merge \"pwn\"]\n\tname = pwn\n\tdriver = sh {driver} %O %A %B\n");

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        scratch.Ran("default-driver").Should().BeFalse("merge.default must not bring a driver into the merge");
        var made = outcome.Should().BeOfType<CandidateOutcome.Made>(outcome.ToString()).Subject;
        (await TextOfAsync(bed, made.Commit)).Should().Be(BothChanged, "the tree is the one the built-in text merge makes");
    }
}
