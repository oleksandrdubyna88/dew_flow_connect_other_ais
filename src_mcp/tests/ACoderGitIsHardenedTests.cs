using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s2 t4, DoD d5: coai's own git commands on a coder worktree pass <c>-c core.hooksPath=/dev/null -c core.fsmonitor=false</c>, run with the worktree ROOT as their working folder, never run <c>git submodule update</c> there, the base
/// toolchain is read from the MAIN repository path and not through the worktree's <c>.git</c> pointer, and a changed pointer is seen before each git command (<c>RESULTS_coder_write_boundary_judgement.md</c> must-change 3).
/// </summary>
/// <remarks>
/// <para><b>The hardening is shown by its EFFECT.</b> The main repository's config names a hooks folder and an fsmonitor command, each a script that writes a canary file. A plain git command in the tree runs them (the positive control, on the same
/// repository); the same command through the hardened door runs neither. Real git, temp folders only.</para>
/// </remarks>
public sealed class ACoderGitIsHardenedTests
{
    private static readonly string[] Quiet = ["--no-optional-locks"];

    private static async Task<(string Hooks, string FsmonitorCanary, string HookCanary)> PlantTrapsAsync(BoundaryBed bed)
    {
        var folder = Path.Combine(bed.Parent(), "traps");
        Directory.CreateDirectory(folder);
        var hookCanary = Path.Combine(folder, "hook-ran");
        var fsmonitorCanary = Path.Combine(folder, "fsmonitor-ran");
        var hooks = Path.Combine(folder, "hooks");
        Directory.CreateDirectory(hooks);
        var hook = Path.Combine(hooks, "pre-commit");
        await File.WriteAllTextAsync(hook, $"#!/bin/sh\necho ran >> '{hookCanary}'\n");
        var monitor = Path.Combine(folder, "monitor.sh");
        await File.WriteAllTextAsync(monitor, $"#!/bin/sh\necho ran >> '{fsmonitorCanary}'\nprintf '\\0'\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(monitor, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        foreach (var (key, value) in new[] { ("user.email", "t@t"), ("user.name", "t"), ("commit.gpgsign", "false") })
        {
            await bed.Launcher.RunAsync(new ProcessRequest("git", ["config", key, value], bed.Main));
        }

        await bed.Launcher.RunAsync(new ProcessRequest("git", ["config", "core.hooksPath", hooks], bed.Main));
        await bed.Launcher.RunAsync(new ProcessRequest("git", ["config", "core.fsmonitor", monitor], bed.Main));

        return (hooks, fsmonitorCanary, hookCanary);
    }

    private static async Task<ProcessResult> PlainGitAsync(BoundaryBed bed, params string[] args) =>
        await bed.Launcher.RunAsync(new ProcessRequest("git", [.. args], bed.Worktree));

    [Fact]
    public async Task HooksAndFsmonitorOfTheRepositoryConfig_RunForAPlainGitCommand_AndNotThroughTheHardenedDoor()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the trap scripts are POSIX shell scripts; their paths do not survive the shell on Windows");

        await using var bed = await BoundaryBed.CreateAsync();
        var (_, fsmonitorCanary, hookCanary) = await PlantTrapsAsync(bed);
        var git = new GitHistory(bed.Launcher);

        var plainStatus = await PlainGitAsync(bed, "status", "--porcelain");
        var plainCommit = await PlainGitAsync(bed, "commit", "--allow-empty", "-m", "plain");
        File.Exists(fsmonitorCanary).Should().BeTrue($"POSITIVE CONTROL: a plain git status runs the fsmonitor command of the repository config ({plainStatus.StdErr})");
        File.Exists(hookCanary).Should().BeTrue($"POSITIVE CONTROL: a plain git commit runs the pre-commit hook of core.hooksPath ({plainCommit.StdErr})");
        File.Delete(fsmonitorCanary);
        File.Delete(hookCanary);

        var status = await git.InCoderTreeAsync(bed.Tree, ["status", "--porcelain"]);
        var commit = await git.InCoderTreeAsync(bed.Tree, ["commit", "--allow-empty", "-m", "hardened"]);

        status.Ran.Should().BeTrue(status.Refusal);
        status.Ok.Should().BeTrue();
        commit.Ran.Should().BeTrue();
        File.Exists(fsmonitorCanary).Should().BeFalse("core.fsmonitor=false: the repository's fsmonitor command was not run");
        File.Exists(hookCanary).Should().BeFalse("core.hooksPath=/dev/null: the pre-commit hook was not run");
    }

    [Fact]
    public async Task AChangedGitPointer_IsSeenBeforeTheCommand_AndNoProcessStarts()
    {
        await using var bed = await BoundaryBed.CreateAsync();
        var git = new GitHistory(bed.Launcher);
        (await git.InCoderTreeAsync(bed.Tree, ["rev-parse", "HEAD"])).Ok.Should().BeTrue("POSITIVE CONTROL: with the pointer as written the command runs");
        var before = bed.Launcher.Requests.Count;
        var original = File.ReadAllText(bed.Tree.GitEntry);

        foreach (var change in new[] { "gitdir: /somewhere/else/.git/worktrees/x\n", original + "\n\n", "not a pointer\n" })
        {
            await GitPointerFile.WriteAsync(bed.Tree.GitEntry, change);

            var answer = await git.InCoderTreeAsync(bed.Tree, ["rev-parse", "HEAD"]);

            answer.Ran.Should().BeFalse();
            answer.Refusal.Should().Contain(".git pointer").And.Contain("changed");
        }

        File.Delete(bed.Tree.GitEntry);
        (await git.InCoderTreeAsync(bed.Tree, ["rev-parse", "HEAD"])).Refusal.Should().Contain("not there", "a missing pointer is a changed one");
        bed.Launcher.Requests.Count.Should().Be(before, "not one git command started once the pointer was changed");
    }
}
