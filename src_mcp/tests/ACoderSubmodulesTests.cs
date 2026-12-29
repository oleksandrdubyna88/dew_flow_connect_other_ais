using System.Security.Cryptography;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s6, the recorded change: the content of a submodule at the BASE commit is provided to a coder job's checks without the coder being able to change it and without a network (<see cref="CoderSubmodules"/>). The road is the pinned commit read from the
/// object store the main checkout already has and written into a folder of coai's own — never the main checkout's working copy, which can be on another commit, dirty or empty. These tests read that off real git on real repositories (<see cref="CoderSubmoduleWorld"/>).
/// </summary>
public sealed class ACoderSubmodulesTests
{
    private static async Task<CoderMounts> ProvideAsync(CoderSubmoduleWorld world, CoderTree tree, IProcessLauncher? launcher = null) =>
        await new CoderSubmodules(launcher ?? world.Launcher).ProvideAsync(world.Main.Path, world.BaseSha, tree.Root, world.Folder, TestContext.Current.CancellationToken);

    [Fact]
    public async Task TheCommitTheBasePins_IsProvided_NotWhatTheMainCheckoutHasCheckedOut()
    {
        await using var world = await CoderSubmoduleWorld.CreateAsync();
        var tree = await world.WorktreeAsync(CoderTestBed.JobId(1));
        (await File.ReadAllTextAsync(Path.Combine(world.MainMount, "rules", "a.md"), TestContext.Current.CancellationToken)).ReplaceLineEndings("\n").Should().Be(CoderSubmoduleWorld.AdvancedText, "POSITIVE CONTROL: the main checkout's own copy is on the later commit");

        var mounts = await ProvideAsync(world, tree);

        var mount = mounts.Declared.Should().ContainSingle().Subject;
        mount.Path.Should().Be(CoderSubmoduleWorld.MountPath);
        mount.Pin.Should().Be(world.Pin, "the gitlink of the base commit, not the submodule's HEAD in the main checkout");
        mount.Provided.Should().BeTrue(mount.Note);
        (await File.ReadAllTextAsync(Path.Combine(mount.Source, "rules", "a.md"), TestContext.Current.CancellationToken)).ReplaceLineEndings("\n").Should().Be(CoderSubmoduleWorld.PinnedText);
        File.Exists(Path.Combine(mount.Source, "tools", "x.mjs")).Should().BeTrue();
        mount.Source.Should().StartWith(world.Folder + Path.DirectorySeparatorChar, "in a folder of coai's own, never inside the worktree or the main checkout");
    }

    [Fact]
    public async Task TheMainCheckout_ItsGitFolderAndTheSubmodulesOwnFolderIncluded_IsNotWritten()
    {
        await using var world = await CoderSubmoduleWorld.CreateAsync();
        var tree = await world.WorktreeAsync(CoderTestBed.JobId(4));
        var before = await BytesAsync(world.Main.Path);

        var mounts = await ProvideAsync(world, tree);

        mounts.Declared.Single().Provided.Should().BeTrue();
        (await BytesAsync(world.Main.Path)).Should().Equal(before);
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("/etc")]
    [InlineData("a b")]
    [InlineData("a:b")]
    [InlineData(".git/hooks")]
    [InlineData("sub/../../x")]
    public async Task APathInGitmodulesThatCouldLeaveTheWorktreeOrBeSpelledIntoABind_IsNeverMounted(string path)
    {
        await using var world = await CoderSubmoduleWorld.CreateAsync();
        // A hostile .gitmodules committed at a new base: the good mount plus one bad path, and no network named anywhere.
        var text = await File.ReadAllTextAsync(Path.Combine(world.Main.Path, ".gitmodules"), TestContext.Current.CancellationToken);
        await world.Main.WriteAsync(".gitmodules", text + $"[submodule \"bad\"]\n\tpath = {path}\n\turl = https://invalid.example/x.git\n");
        await world.Main.CommitAsync("m3 a hostile .gitmodules");
        var hostile = await world.Main.HeadAsync();
        var started = await new CoderWorktree(world.Launcher, world.Root).StartAsync(world.Main.Path, CoderTestBed.JobId(9), hostile);
        var tree = CoderTree.Open(started.Should().BeOfType<CoderWorktreeOutcome.Started>(started.ToString()).Subject.Path, world.Main.Path).Should().BeOfType<CoderTreeOpening.Opened>().Subject.Tree;
        var outside = Directory.GetParent(world.Folder)!.FullName;
        var before = Directory.EnumerateFileSystemEntries(outside).Order(StringComparer.Ordinal).ToList();

        var mounts = await new CoderSubmodules(world.Launcher).ProvideAsync(world.Main.Path, hostile, tree.Root, world.Folder, TestContext.Current.CancellationToken);

        mounts.Declared.Where(mount => mount.Provided).Should().ContainSingle().Which.Path.Should().Be(CoderSubmoduleWorld.MountPath);
        var bad = mounts.Declared.Single(mount => mount.Name == "bad");
        bad.Provided.Should().BeFalse();
        bad.Note.Should().Contain("not provided");
        mounts.Binds(tree.Root).Should().ContainSingle();
        Directory.EnumerateFileSystemEntries(outside).Except(before).Should().BeSubsetOf([world.Folder], "nothing was written outside the mounts folder");
    }

    private static async Task<IReadOnlyDictionary<string, string>> BytesAsync(string folder)
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            seen[Path.GetRelativePath(folder, file)] = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(file)));
        }

        return seen;
    }
}
