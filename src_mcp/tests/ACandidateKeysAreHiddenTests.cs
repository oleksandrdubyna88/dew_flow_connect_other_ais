using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E5-M5 of the security verify of E5 s3 (t3, C8, SPEC section I rule 2): the units of a candidate's round hide the key pool's folder as the units of a coder job do — and no caller can forget it, because the values are made from the data folder and the settings by the one function that a coder job uses.
/// </summary>
/// <remarks>
/// The data folder of the rig is under the system temp folder, which a unit sees as its own folder, so a step cannot read it from inside either way: the proof is the property of the unit (<c>InaccessiblePaths=-&lt;data&gt;/keys</c>), the element a coder job's check unit has, and the preflight row that reads it.
/// </remarks>
public sealed class ACandidateKeysAreHiddenTests
{
    [Fact]
    public async Task M5_EveryUnitOfACandidateRound_HasTheKeyFolderHidden_AsACoderJobsCheckUnitHasIt()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.Green, result.Note);
        result.Records.Should().NotBeEmpty();
        foreach (var record in result.Records)
        {
            record.Boundary.Properties.Should().Contain(property => property.StartsWith("InaccessiblePaths=-", StringComparison.Ordinal) && property.EndsWith("/keys", StringComparison.Ordinal), "the key folder is hidden from the unit of every step, as in a coder job");
            record.Boundary.Preflight.Should().Contain(row => row.Item == "keys-folder-hidden" && row.Held, "the preflight reads the key folder from inside the unit and it is held");
        }
    }

    [Fact]
    public void M5_TheKeyValues_AreThoseOfTheOneFunctionACoderJobUses_FromTheDataFolderAndTheSettings()
    {
        using var work = TempDir.For("candkeys-");
        var named = work.At("elsewhere", "keys.env");

        CoaiMcp.Server.RoleJobs.CoderKeys.FolderOf(work.Path).Should().Be(Path.Combine(work.Path, "keys"));
        CoaiMcp.Server.RoleJobs.CoderKeys.FileOf(_ => null).Should().BeEmpty("no keys file named: none to hide");
        CoaiMcp.Server.RoleJobs.CoderKeys.FileOf(name => name == CoaiMcp.Server.Keys.KeySourceSync.FileSetting ? named : null).Should().Be(named, "the file the person named, as a full path");
        CoaiMcp.Server.RoleJobs.CoderKeys.FolderOf(string.Empty).Should().BeEmpty();
    }

    [Fact]
    public async Task M5_ARoundWithNoDataFolder_IsBoundaryRefused_BeforeASlotAWorktreeOrAProcess()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var checks = new CandidateChecks(rig.Bed.Git, rig.Worktrees, new CheckBoundary(rig.Bed.Launcher, rig.Host), rig.Bed.Launcher, new GreenTrees(string.Empty, TimeProvider.System), rig.JobsRoot, _ => Task.FromResult<IAsyncDisposable?>(null), _ => null);
        var seen = rig.Bed.Launcher.Requests.Count;

        var result = await checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.BoundaryRefused, result.Note);
        result.IsGreen.Should().BeFalse();
        rig.Bed.Launcher.Requests.Count.Should().Be(seen, "nothing was started");
        (await rig.ListedAsync()).Should().ContainSingle("no worktree was made");
    }
}
