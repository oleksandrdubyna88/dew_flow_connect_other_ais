using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E5-M8 of the re-check of E5 s2 t3 (the slot folder, SPEC section I rule 2): the units of a candidate's round hide the host's slot folder as the units of a coder job do — a test of the candidate must not be able to <c>flock</c> the slot lock and stop every start of every user — and no maker of a job can forget the shared folder,
/// because it is a constant of the isolation of every unit.
/// </summary>
public sealed class ACandidateSlotFolderIsHiddenTests
{
    private const string SharedSlotFolder = "/var/lib/coai/slots";

    [Fact]
    public async Task M8_EveryUnitOfACandidateRound_HasTheSlotFolderOfTheSettingsHidden_AndTheSharedFolderToo()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var slots = HeavyRoles.SlotFolderOf(_ => null);

        var result = await rig.Checks.RunAsync(rig.Request());

        slots.Should().NotBeEmpty();
        result.State.Should().Be(CandidateChecksResult.Green, result.Note);
        result.Records.Should().NotBeEmpty();
        foreach (var record in result.Records)
        {
            record.Boundary.Properties.Should().Contain($"InaccessiblePaths=-{slots}", "the slot folder these settings name, as in a coder job");
            record.Boundary.Properties.Should().Contain($"InaccessiblePaths=-{SharedSlotFolder}", "the shared folder, whatever the settings say");
        }
    }

    [Fact]
    public void M8_TheSharedSlotFolder_IsAConstantOfTheIsolationOfEveryUnit()
    {
        BoundaryUnit.Isolation.Should().Contain($"InaccessiblePaths=-{SharedSlotFolder}");
    }

    [Fact]
    public async Task M8_ARoundWhoseSettingsNameNoSlotFolder_IsBoundaryRefused_BeforeASlotAWorktreeOrAProcess()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var checks = new CandidateChecks(rig.Bed.Git, rig.Worktrees, new CheckBoundary(rig.Bed.Launcher, rig.Host), rig.Bed.Launcher, rig.Trees, rig.JobsRoot, _ => Task.FromResult<IAsyncDisposable?>(null), name => name == "COAI_SLOTS_DIR" ? "not/absolute" : null);
        var seen = rig.Bed.Launcher.Requests.Count;

        var result = await checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.BoundaryRefused, result.Note);
        rig.Bed.Launcher.Requests.Count.Should().Be(seen, "nothing was started");
        (await rig.ListedAsync()).Should().ContainSingle("no worktree was made");
    }
}
