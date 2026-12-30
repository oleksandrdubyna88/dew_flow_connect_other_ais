using CoaiMcp.Core.Collecting;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1201, with real git: no script of the reviewed branch runs while coai makes, reads and removes the tree of a code round
/// or a person's review tree, and git-LFS content is still in it. A miss lets a branch run a program inside its own review, or
/// gives a reviewer pointers instead of files.
/// </summary>
/// <remarks>The gates' tree is <see cref="TheGatesReviewersSeeTheCodeTests"/>.</remarks>
[Collection("fakecli-env")]
public sealed class ABranchRunsNothingInItsReviewTreeTests : FakeCliRoundTests, IDisposable
{
    private const string Branch = "epic-1";
    private const string Scope =
        "The sidebar gets two new sections, one for the design gates and one for the architecture gates of every open session; both must be there after a restart. The old list of active gates goes away. No other section of the sidebar changes, and no setting is added.";

    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    private string Ran => Path.Combine(_data, "script-ran");

    public void Dispose() => Environment.SetEnvironmentVariable("PATH", _path);

    /// <summary>The real launcher, which reads the git-LFS file in each reviewer's folder at the moment the reviewer starts.</summary>
    private sealed class Reading(IProcessLauncher real) : IProcessLauncher
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Assets { get; } = new();

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (request.Executable == FakeCliExe && request.StdIn.Length > 0)
            {
                Assets.Enqueue(File.ReadAllText(Path.Combine(request.WorkingDirectory, "media.bin")));
            }

            return real.RunAsync(request, ct);
        }
    }

    /// <summary>
    /// A branch that holds a script under every name the person's configuration gives by a relative path, each of which notes that
    /// it ran, and one git-LFS file. The person's own git-lfs is a stand-in outside the repository.
    /// </summary>
    private async Task ABranchWithScripts()
    {
        var note = $"#!/bin/sh\necho ran >> '{Ran.Replace('\\', '/')}'\n";
        string[] scripts = [".husky/post-checkout", ".husky/post-index-change", ".husky/reference-transaction", "tools/monitor.sh", "tools/filter.sh", "git-lfs"];
        foreach (var script in scripts)
        {
            await Write(_repo, script, script == "tools/filter.sh" ? note + "cat\n" : note);
        }

        await Write(_repo, ".gitattributes", "zz.txt filter=x\nmedia.bin filter=lfs\n");
        await Write(_repo, "zz.txt", "as committed\n");
        await Write(_repo, "media.bin", "pointer\n");
        await Git("add", ".");
        await Git(["update-index", "--chmod=+x", .. scripts]);
        await Git("commit", "-m", "the change");
        // The person's own checkout is on another branch, so it holds none of the scripts: only a review tree can run one.
        await Git("checkout", "--force", "main");

        var installed = Path.Combine(_data, "bin");
        await Write(installed, "git-lfs", "#!/bin/sh\ncat > /dev/null\n[ \"$1\" = smudge ] && echo content || echo pointer\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(installed, "git-lfs"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, ".", installed, _path));
        await Git("config", "filter.x.smudge", "./tools/filter.sh");
        await Git("config", "filter.x.clean", "./tools/filter.sh");
        await Git("config", "filter.x.required", "true");
        await Git("config", "filter.lfs.smudge", "git-lfs smudge -- %f");
        await Git("config", "filter.lfs.clean", "git-lfs clean -- %f");
        await Git("config", "filter.lfs.required", "true");
        await Git("config", "core.fsmonitor", "./tools/monitor.sh");
        await Git("config", "core.hooksPath", ".husky");
    }

    private static async Task Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, text, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task While_the_tree_of_a_code_round_is_made_and_removed()
    {
        await ABranchWithScripts();
        var settings = Defaults() with { CodeWorkspace = "worktree" };
        var planned = ServiceFor(settings);
        await PlanRound(planned, Branch, Scope);
        await planned.ResolveAsync(_repo, Branch, "[]");
        var reading = new Reading(_launcher);
        var service = new PanelService(settings, VaultKeys.None("no vault in tests"), default, reading, Logger.None, Noticing.None);
        File.Delete(Ran);

        var round = await service.ReviewCodeAsync(_repo, Branch, "main", Scope);

        File.Exists(Ran).Should().BeFalse(round);
        reading.Assets.Should().NotBeEmpty(round).And.OnlyContain(asset => asset == "content\n");
        Directory.GetDirectories(Path.Combine(_data, "worktrees")).Should().BeEmpty("the round gave its tree back");
    }

    [Fact]
    public async Task While_a_persons_review_tree_is_made_checked_and_given_back()
    {
        await ABranchWithScripts();
        var sha = (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", Branch], _repo), TestContext.Current.CancellationToken)).StdOut.Trim();
        var root = Path.Combine(_data, "review-trees");
        File.Delete(Ran);

        var made = await new ReviewWorktrees(_launcher, new GitHistory(_launcher), root).PrepareAsync(7, new TreePlace(_repo, sha), TestContext.Current.CancellationToken);

        made.Reason.Should().BeEmpty();
        File.Exists(Ran).Should().BeFalse("no script of the branch ran while its tree was made");
        (await File.ReadAllTextAsync(Path.Combine(made.Path, "media.bin"), TestContext.Current.CancellationToken)).Should().Be("content\n");

        // Written again, a file is read by the check before the removal — the moment a clean filter would run.
        var keeper = new ReviewTreeKeeper(new ReviewTreeRoot(_launcher, root));
        await Write(made.Path, "zz.txt", "edited\n");
        (await keeper.RemoveAsync(Path.GetFileName(made.Path), ct: TestContext.Current.CancellationToken)).Reason.Should().Be(ReviewTreeRemovalReason.Dirty);
        await Write(made.Path, "zz.txt", "as committed\n");
        (await keeper.RemoveAsync(Path.GetFileName(made.Path), ct: TestContext.Current.CancellationToken)).Reason.Should().Be(ReviewTreeRemovalReason.Removed);

        File.Exists(Ran).Should().BeFalse("no script of the branch ran while its tree was checked and removed");
    }
}
