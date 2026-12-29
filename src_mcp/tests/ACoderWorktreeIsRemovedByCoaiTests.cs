using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s2 t2: the coder worktree is removed by coai — <c>git worktree remove --force</c>, then the branch — whatever the coder left in it, and only a tree of ours.
/// </summary>
public sealed class ACoderWorktreeIsRemovedByCoaiTests
{

    [Fact]
    public async Task AFolderThatIsNotAWorktreeOfThisRepository_IsNotRemoved()
    {
        await using var bed = await CoderTestBed.CreateAsync();
        var id = CoderTestBed.JobId(1);
        var squatter = Directory.CreateDirectory(Path.Combine(bed.Root, CoderWorktree.FolderOf(id))).FullName;
        await File.WriteAllTextAsync(Path.Combine(squatter, "mine.txt"), "somebody's file");

        var outcome = await bed.Coder.RemoveAsync(bed.Repo.Path, id);

        outcome.Should().BeOfType<CoderWorktreeOutcome.Refused>().Which.Reason.Should().Be(CoderWorktreeRefusal.NotOurs);
        File.ReadAllText(Path.Combine(squatter, "mine.txt")).Should().Be("somebody's file");
    }
}
