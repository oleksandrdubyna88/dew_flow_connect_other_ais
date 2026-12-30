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
/// Issue #1201, with real git: no script of the reviewed branch runs while coai makes, reads and removes the tree of a code round,
/// a person's review tree or a coder job's worktree, and git-LFS content is still in it. A miss lets a branch run a program on the
/// machine, or gives a reviewer or a coder pointers instead of files.
/// </summary>
/// <remarks>The gates' tree is <see cref="TheGatesReviewersSeeTheCodeTests"/>.</remarks>
[Collection("fakecli-env")]
public sealed class ABranchRunsNothingInItsReviewTreeTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";
    private const string Scope =
        "The sidebar gets two new sections, one for the design gates and one for the architecture gates of every open session; both must be there after a restart. The old list of active gates goes away. No other section of the sidebar changes, and no setting is added.";

    private const string Oid = "434728a410a78f56fc1b5899c3593436e61ab0c731e9072d95e96db290205e53";

    /// <summary>The genuine pointer to "content\n".</summary>
    private const string Pointer = "version https://git-lfs.github.com/spec/v1\noid sha256:" + Oid + "\nsize 8\n";

    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    private string Ran => Path.Combine(_data, "script-ran");

    /// <summary>The PATH is put back after each test; the folders it named go with the base class's.</summary>
    public override ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        return base.DisposeAsync();
    }

    /// <summary>
    /// The real launcher with the machine's own git configuration left out — a git-lfs installed there would speak a protocol the
    /// stand-in does not. It reads the git-LFS file in each reviewer's folder at the moment the reviewer starts.
    /// </summary>
    private sealed class Reading(IProcessLauncher real, string noConfiguration) : IProcessLauncher
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Assets { get; } = new();

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (request.Executable == FakeCliExe && request.StdIn.Length > 0)
            {
                Assets.Enqueue(File.ReadAllText(Path.Combine(request.WorkingDirectory, "media.bin")));
            }

            return real.RunAsync(request with
            {
                Environment = new Dictionary<string, string?>(request.Environment) { ["GIT_CONFIG_GLOBAL"] = noConfiguration, ["GIT_CONFIG_NOSYSTEM"] = "1" },
            }, ct);
        }
    }

    /// <summary>
    /// A branch that holds a script under every name the person's configuration gives by a relative path, each of which notes that
    /// it ran, and one git-LFS file. The person's own git-lfs is a stand-in outside the repository.
    /// </summary>
    /// <remarks>
    /// On Windows the git-lfs of Git for Windows answers and the stand-in is not in PATH. Which of the two git finds first there depends on
    /// the shell the suite was started from: from PowerShell git puts its own folders before PATH, from Git Bash it does not. The pointer is
    /// therefore a genuine one and its object is in the repository: both programs give the same content.
    /// </remarks>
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
        await Write(_repo, "media.bin", Pointer);
        await GitAlone("add", ".");
        await GitAlone(["update-index", "--chmod=+x", .. scripts]);
        await GitAlone("commit", "-m", "the change");
        // The person's own checkout is on another branch, so it holds none of the scripts: only a review tree can run one.
        await GitAlone("checkout", "--force", "main");

        var installed = Path.Combine(_data, "bin");
        await Write(installed, "git-lfs", $"#!/bin/sh\ncat > /dev/null\nif [ \"$1\" = smudge ]; then echo content; else cat <<'END'\n{Pointer}END\nfi\n");
        await Write(_repo, $".git/lfs/objects/{Oid[..2]}/{Oid[2..4]}/{Oid}", "content\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(installed, "git-lfs"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        string?[] folders = OperatingSystem.IsWindows() ? [".", _path] : [".", installed, _path];
        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, folders));
        if (OperatingSystem.IsWindows())
        {
            // Only the real program writes hooks of its own, which is what must leave no file in a tree.
            (await GitAlone("lfs", "version")).Should().StartWith("git-lfs/", "this test needs the git-lfs that Git for Windows brings");
        }

        await GitAlone("config", "filter.x.smudge", "./tools/filter.sh");
        await GitAlone("config", "filter.x.clean", "./tools/filter.sh");
        await GitAlone("config", "filter.x.required", "true");
        await GitAlone("config", "filter.lfs.smudge", "git-lfs smudge -- %f");
        await GitAlone("config", "filter.lfs.clean", "git-lfs clean -- %f");
        await GitAlone("config", "filter.lfs.required", "true");
        await GitAlone("config", "core.fsmonitor", "./tools/monitor.sh");
        await GitAlone("config", "core.hooksPath", ".husky");
    }

    /// <summary>The launcher of a test, over an empty file in the place of the person's git configuration.</summary>
    private Reading Alone()
    {
        var empty = Path.Combine(_data, "no-gitconfig");
        File.WriteAllText(empty, string.Empty);
        return new Reading(_launcher, empty);
    }

    private async Task<string> GitAlone(params string[] args)
    {
        var result = await Alone().RunAsync(new ProcessRequest("git", ["-c", "user.email=t@t", "-c", "user.name=t", .. args], _repo), TestContext.Current.CancellationToken);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut;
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
        var reading = Alone();
        var service = new PanelService(settings, VaultKeys.None("no vault in tests"), default, reading, Logger.None, Noticing.None);
        File.Delete(Ran);

        var round = await service.ReviewCodeAsync(_repo, Branch, "main", Scope);

        File.Exists(Ran).Should().BeFalse(round);
        reading.Assets.Should().NotBeEmpty(round).And.OnlyContain(asset => asset == "content\n");
        Directory.GetDirectories(Path.Combine(_data, "worktrees")).Should().BeEmpty("the round gave its tree back");
    }

    [Fact]
    public async Task While_the_worktree_of_a_coder_job_is_made_and_removed()
    {
        await ABranchWithScripts();
        var sha = (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", Branch], _repo), TestContext.Current.CancellationToken)).StdOut.Trim();
        var coder = new CoderWorktree(Alone(), Path.Combine(_data, "coders"));
        File.Delete(Ran);

        var made = (await coder.StartAsync(_repo, "job-1", sha, TestContext.Current.CancellationToken)).Should().BeOfType<CoderWorktreeOutcome.Started>().Subject;

        (await File.ReadAllTextAsync(Path.Combine(made.Path, "media.bin"), TestContext.Current.CancellationToken)).Should().Be("content\n");
        (await coder.RemoveAsync(_repo, "job-1", TestContext.Current.CancellationToken)).Should().BeOfType<CoderWorktreeOutcome.Removed>();
        File.Exists(Ran).Should().BeFalse("no script of the branch ran");
    }

    [Fact]
    public async Task While_a_persons_review_tree_is_made_checked_and_given_back()
    {
        await ABranchWithScripts();
        var sha = (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", Branch], _repo), TestContext.Current.CancellationToken)).StdOut.Trim();
        var root = Path.Combine(_data, "review-trees");
        var alone = Alone();
        File.Delete(Ran);

        var made = await new ReviewWorktrees(alone, new GitHistory(alone), root).PrepareAsync(7, new TreePlace(_repo, sha), TestContext.Current.CancellationToken);

        made.Reason.Should().BeEmpty();
        File.Exists(Ran).Should().BeFalse("no script of the branch ran while its tree was made");
        (await File.ReadAllTextAsync(Path.Combine(made.Path, "media.bin"), TestContext.Current.CancellationToken)).Should().Be("content\n");

        // Written again, a file is read by the check before the removal — the moment a clean filter would run.
        var keeper = new ReviewTreeKeeper(new ReviewTreeRoot(alone, root));
        await Write(made.Path, "zz.txt", "edited\n");
        (await keeper.RemoveAsync(Path.GetFileName(made.Path), ct: TestContext.Current.CancellationToken)).Reason.Should().Be(ReviewTreeRemovalReason.Dirty);
        await Write(made.Path, "zz.txt", "as committed\n");
        (await keeper.RemoveAsync(Path.GetFileName(made.Path), ct: TestContext.Current.CancellationToken)).Reason.Should().Be(ReviewTreeRemovalReason.Removed);

        File.Exists(Ran).Should().BeFalse("no script of the branch ran while its tree was checked and removed");
    }
}
