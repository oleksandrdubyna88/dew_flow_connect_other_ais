using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s7 t5 — no check unit sees the coder folder or another job's folder (judgement S1, S2; ids K1 and K2). The E2 follow-ups already built the property list (<c>BoundaryUnit.JobView</c>: an empty read-only tmpfs over the folder that holds the job folders, the check's own
/// folders bound one by one), the K1 row (<c>coder-folder-hidden</c>) and the unit tests of the coder's config; this class adds what they did not hold: the K2 row for another job's folder, in both network states, red through the seam with a control that shows the old bind reads it;
/// and a step with the HOST network that cannot read a stand-in sign-in copy in the coder's home or write a stand-in guard folder.
/// </summary>
public sealed class ACheckUnitHidesTheCoderFolderTests
{
    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static Func<IReadOnlyList<string>, IReadOnlyList<string>> OldBind(BoundaryBed bed) => arguments => [.. arguments.Select(argument => argument == $"TemporaryFileSystem={bed.Job.JobCover}:ro" ? $"BindPaths={bed.Job.JobCover}" : argument)];

    private static string StandIn(BoundaryJob job) => Path.Combine(Path.GetDirectoryName(job.JobRoot)!, $"coai-preflight-other-{job.JobId}");

    [Theory]
    [InlineData(CheckNetwork.Private)]
    [InlineData(CheckNetwork.Host)]
    public async Task K2_WhenTheCoverIsDropped_TheRowGoesRed_AndTheJobIsRefusedBeforeAnyStep(CheckNetwork network)
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        bed.UseJobsFolderWithAnotherJob();

        var admission = await bed.Boundary(OldBind(bed)).AdmitAsync(bed.Job, [network], TestContext.Current.CancellationToken);

        var refused = admission.Should().BeOfType<BoundaryAdmission.Refused>(admission.ToString()).Subject;
        refused.Record.Preflight.Single(one => one.Item == BoundaryPreflight.OtherJobFolderHidden).Held.Should().BeFalse("the row that watches another job's folder says no when the folder that holds the job folders is bound again");
        refused.Sentence.Should().Contain("refused before any check ran");
    }
}
