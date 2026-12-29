using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s2 t2, DoD d1: a start makes the branch <c>coder/&lt;jobId&gt;</c> and the folder <c>coai-coder-&lt;jobId&gt;</c> at exactly the given base sha, outside the main
/// checkout; the job id is the only free part of both names, and a name that would leave the root is refused BEFORE git runs.
/// </summary>
/// <remarks>Real git over temp repositories. "Before git runs" is read off the launcher's own record of requests, not inferred from the answer.</remarks>
public sealed class ACoderWorktreeIsMadeAtTheBaseShaTests
{

    [Fact]
    public async Task ABranchThatIsAlreadyThere_IsRefused_AndKeptAtItsTip()
    {
        await using var bed = await CoderTestBed.CreateAsync();
        var id = CoderTestBed.JobId(1);
        await bed.Repo.GitAsync("branch", $"coder/{id}", bed.Shas[2]);

        var outcome = await bed.Coder.StartAsync(bed.Repo.Path, id, bed.Shas[0]);

        outcome.Should().BeOfType<CoderWorktreeOutcome.Refused>().Which.Reason.Should().Be(CoderWorktreeRefusal.AlreadyExists);
        (await bed.GitIn(bed.Repo.Path, "rev-parse", $"refs/heads/coder/{id}")).Should().Be(bed.Shas[2]);
        Directory.Exists(Path.Combine(bed.Root, CoderWorktree.FolderOf(id))).Should().BeFalse();
    }
}
