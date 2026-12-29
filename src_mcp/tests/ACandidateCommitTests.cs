using System.Text;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A made-up repository for the candidate suites (epoch 3 E5 s3): a main checkout on <c>main</c> with a base commit, the real launcher with every request written down, and a way to make commits on other branches WITHOUT touching the main checkout
/// (a throw-away linked worktree for each commit), so a test can dirty the main checkout and then prove that it was not read or written. Nothing here reads the real HOME or a real data folder.
/// </summary>
internal sealed class CandidateRepoBed : IAsyncDisposable
{
    public const string BaseText = "l1\nl2\nl3\nl4\nl5\nl6\nl7\nl8\nl9\n";

    private readonly TempDir _work = TempDir.For("cand-");

    private int _builds;

    /// <summary>One commit is made at a time: two fake coders end together in a parallel run, and two linked worktrees made and removed at once in one repository race on its locks (a CI run hung on it; the coder job then never ended).</summary>
    private readonly SemaphoreSlim _commitOne = new(1, 1);

    private CandidateRepoBed(TempGitRepo repo, WatchedLauncher launcher, string baseSha)
    {
        Repo = repo;
        Launcher = launcher;
        Base = baseSha;
        Git = new CandidateGit(launcher);
    }

    public TempGitRepo Repo { get; }

    public WatchedLauncher Launcher { get; }

    public CandidateGit Git { get; set; }

    /// <summary>The base commit: a.txt of nine lines, src/x.txt and docs/d.txt.</summary>
    public string Base { get; }

    public string Parent => _work.Path;

    public static async Task<CandidateRepoBed> CreateAsync(Func<ProcessRequest, ProcessResult?>? answer = null, Func<IProcessLauncher, IProcessLauncher>? wrap = null)
    {
        var launcher = new WatchedLauncher(wrap is null ? new ProcessLauncher() : wrap(new ProcessLauncher()), answer);
        var repo = await TempGitRepo.InitAsync(launcher, "candrepo-");
        await repo.WriteAsync("a.txt", BaseText);
        Directory.CreateDirectory(Path.Combine(repo.Path, "src"));
        Directory.CreateDirectory(Path.Combine(repo.Path, "docs"));
        await repo.WriteAsync("src/x.txt", "x\n");
        await repo.WriteAsync("docs/d.txt", "d\n");
        await repo.CommitAsync("base");

        return new CandidateRepoBed(repo, launcher, await repo.HeadAsync());
    }

    /// <summary>
    /// A commit on <paramref name="branch"/> (made at <paramref name="start"/> when the branch is new) holding the given files, made in a throw-away linked worktree so that the main checkout's HEAD, index and files are never touched. Answers the commit.
    /// </summary>
    public Task<string> CommitAsync(string branch, string start, string message, params (string Name, string? Text)[] files) =>
        CommitCoreAsync(branch, start, message, files, gitlink: null);

    /// <summary>
    /// A commit like <see cref="CommitAsync"/> that also holds a GITLINK (mode 160000) at <paramref name="path"/> naming <paramref name="oid"/>, and — when <paramref name="gitmodules"/> is not null — a <c>.gitmodules</c> with that text. The main checkout is not touched.
    /// </summary>
    public Task<string> CommitGitlinkAsync(string branch, string start, string message, string path, string oid, string? gitmodules = null) =>
        CommitCoreAsync(branch, start, message, gitmodules is null ? [] : [(".gitmodules", gitmodules)], (path, oid));

    private async Task<string> CommitCoreAsync(string branch, string start, string message, (string Name, string? Text)[] files, (string Path, string Oid)? gitlink)
    {
        await _commitOne.WaitAsync();
        try
        {
            return await CommitOneAsync(branch, start, message, files, gitlink);
        }
        finally
        {
            _commitOne.Release();
        }
    }

    private async Task<string> CommitOneAsync(string branch, string start, string message, (string Name, string? Text)[] files, (string Path, string Oid)? gitlink)
    {
        var folder = _work.At("build-" + Interlocked.Increment(ref _builds).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var exists = (await RunAsync(Repo.Path, "show-ref", "--verify", "--quiet", "refs/heads/" + branch)).ExitCode == 0;
        // testsToDelete-exempt: raw-worktree — the folder is this bed's own, under its TempDir run folder, and is removed at the end of the call
        await GitOkAsync(Repo.Path, exists ? ["worktree", "add", "-q", folder, branch] : ["worktree", "add", "-q", "-b", branch, folder, start]);
        foreach (var (name, text) in files)
        {
            var full = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            if (text is null)
            {
                File.Delete(full);
            }
            else
            {
                await File.WriteAllTextAsync(full, text);
            }
        }

        await GitOkAsync(folder, ["add", "-A"]);
        if (gitlink is { } link)
        {
            // After the add: a gitlink has no folder to add, and add -A would stage its deletion.
            await GitOkAsync(folder, ["update-index", "--add", "--cacheinfo", $"160000,{link.Oid},{link.Path}"]);
        }

        await GitOkAsync(folder, ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-q", "-m", message]);
        var head = (await GitOkAsync(folder, ["rev-parse", "HEAD"])).Trim();
        await GitOkAsync(Repo.Path, ["worktree", "remove", "--force", folder]);

        return head;
    }

    /// <summary>Makes the main checkout DIRTY on purpose: a staged new file, an unstaged edit, an untracked file and an ignored one.</summary>
    public async Task DirtyTheCheckoutAsync()
    {
        await Repo.WriteAsync(".gitignore", "*.log\n");
        await Repo.GitAsync("add", ".gitignore");
        await Repo.WriteAsync("a.txt", "edited and not staged\n");
        await Repo.WriteAsync("staged.txt", "staged and new\n");
        await Repo.GitAsync("add", "staged.txt");
        await Repo.WriteAsync("untracked.txt", "nobody added me\n");
        await Repo.WriteAsync("ignored.log", "ignored\n");
    }

    public Task<ProcessResult> RunAsync(string folder, params string[] args) => Launcher.RunAsync(new ProcessRequest("git", args, folder));

    public async Task<string> GitOkAsync(string folder, IReadOnlyList<string> args)
    {
        var result = await Launcher.RunAsync(new ProcessRequest("git", args, folder));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut;
    }

    public async Task<string> GitAsync(params string[] args) => (await GitOkAsync(Repo.Path, args)).Trim();

    /// <summary>The value of a ref, or empty when it is not there.</summary>
    public async Task<string> RefAsync(string name)
    {
        var shown = await RunAsync(Repo.Path, "rev-parse", "--verify", "--quiet", name);

        return shown.ExitCode == 0 ? shown.StdOut.Trim() : string.Empty;
    }

    /// <summary>How many commit objects the object store holds (loose and packed, reachable or not).</summary>
    public async Task<int> CommitObjectsAsync()
    {
        var listed = await GitAsync("cat-file", "--batch-all-objects", "--batch-check");

        return listed.Split('\n', StringSplitOptions.RemoveEmptyEntries).Count(line => line.Contains(" commit ", StringComparison.Ordinal));
    }

    /// <summary>What the main checkout is, as bytes: its files, <c>.git/HEAD</c>, <c>.git/index</c>, and the porcelain status.</summary>
    public async Task<(IReadOnlyDictionary<string, string> Files, string Status)> SnapshotAsync() =>
        (await CoderTestBed.SnapshotOfAsync(Repo.Path), await GitAsync("--no-optional-locks", "status", "--porcelain=v1", "-z", "--ignored"));

    public async ValueTask DisposeAsync()
    {
        await Repo.DisposeAsync();
        _work.Dispose();
    }
}

/// <summary>
/// Epoch 3 E5 s3 t1, DoD d1 to d4 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t1-candidate-commit/task.yaml</c>): the merge commit of the integration head and a task's head, made in the object store of the main repository by the hardened git (d1); a conflict gives no commit, a merge
/// driver and a hook of the repository do not run (d2, C4, C6, C7); the reads of a commit's tree, of ancestry and of the merged tasks (d3); and the one function that writes a ref, with its old value (d4, C5, C10).
/// </summary>
/// <remarks>
/// Real git over made-up repositories in temp folders. "Does not run" is shown by a marker file that a positive control proves a plain git would write. "No process" is read off the launcher's own record of requests.
/// </remarks>
public sealed class ACandidateCommitTests
{
    private static readonly CandidateTrailers Trailers = new("e5-s3-t1", "r20261130101010-0a1b2c3d", "w20261130101010-0a1b2c3d");

    // ---------- d1: the merge commit ----------

    [Fact]
    public async Task D1_ACandidate_IsAMergeCommit_OfB1ThenH_InTheObjectStore_WithCoaisIdentityAndTheThreeTrailers()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1 adds one", ("one.txt", "one\n"));
        var h = await bed.CommitAsync("h", bed.Base, "h adds two", ("two.txt", "two\n"));

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        var made = outcome.Should().BeOfType<CandidateOutcome.Made>(outcome.ToString()).Subject;
        (await bed.GitAsync("rev-list", "--parents", "-n", "1", made.Commit)).Should().Be($"{made.Commit} {b1} {h}", "the parents are B1 then H, in that order");
        (await bed.GitAsync("rev-parse", $"{made.Commit}^{{tree}}")).Should().Be(made.Tree);
        (await bed.GitAsync("ls-tree", "-r", "--name-only", made.Tree)).Split('\n').Should().Contain(["one.txt", "two.txt", "a.txt"], "the tree holds both sides");
        var message = await bed.GitAsync("log", "-1", "--format=%an <%ae> | %cn <%ce>", made.Commit);
        message.Should().Be("coai <coai@invalid> | coai <coai@invalid>", "coai's identity, not the repository's or the person's");
        var trailers = await bed.GitAsync("log", "-1", "--format=%(trailers:only,unfold)", made.Commit);
        trailers.Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().Equal($"Coai-Task: {Trailers.Task}", $"Coai-Job: {Trailers.Job}", $"Coai-Work: {Trailers.Work}");
        (await bed.GitAsync("for-each-ref", "--contains", made.Commit)).Should().BeEmpty("a candidate that did not advance has no ref");
        made.Mode.Should().Be(CandidateMergeMode.AttributeSourceEmpty, "this git can be told to read no attributes, and the result says so");
    }

    [Fact]
    public async Task D1_TheMainCheckout_IsNeitherReadNorWritten_ItsStatusAndBytesAreTheSameBeforeAndAfter()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("one.txt", "one\n"));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("two.txt", "two\n"));
        await bed.DirtyTheCheckoutAsync();
        var before = await bed.SnapshotAsync();

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        outcome.Should().BeOfType<CandidateOutcome.Made>(outcome.ToString());
        var after = await bed.SnapshotAsync();
        after.Files.Should().Equal(before.Files, "no file, no HEAD and no index of the main checkout changed");
        after.Status.Should().Be(before.Status, "git status of the main checkout is the same");
        (await bed.GitAsync("worktree", "list", "--porcelain")).Split('\n').Count(line => line.StartsWith("worktree ", StringComparison.Ordinal)).Should().Be(1, "no worktree was made");
    }

    // ---------- d2: C4, C6, C7 ----------

    [Fact]
    public async Task D2_C4_AConflict_GivesNoCommit_AndAnAnswerWithThePaths()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("a.txt", BaseText("m1", 1)));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("a.txt", BaseText("h1", 1)), ("src/x.txt", "x changed by h\n"));
        var commits = await bed.CommitObjectsAsync();

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        outcome.Should().BeOfType<CandidateOutcome.Conflict>().Which.Paths.Should().Equal("a.txt");
        (await bed.CommitObjectsAsync()).Should().Be(commits, "no commit was made");
    }

    [Fact]
    public async Task D2_C6_AMergeDriverThatTheHeadNamesAndTheConfigurationDefines_DoesNotRun_AndTheResultSaysHowItWasBuilt()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var marker = Path.Combine(bed.Parent, "driver-ran");
        await bed.Repo.GitAsync("config", "merge.mark.driver", $"sh -c 'echo ran >> \"{marker}\"' sh %A");
        // The checkout's own .gitattributes is the one git reads when it merges in the object store; the head names the same driver in its own.
        await File.WriteAllTextAsync(Path.Combine(bed.Repo.Path, ".gitattributes"), "*.txt merge=mark\n");
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("a.txt", BaseText("m1", 1)));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("a.txt", BaseText("h9", 9)), (".gitattributes", "*.txt merge=mark\n"));

        var control = await bed.RunAsync(bed.Repo.Path, "merge-tree", "--write-tree", b1, h);
        control.ExitCode.Should().Be(0, control.StdErr);
        File.Exists(marker).Should().BeTrue("POSITIVE CONTROL: a plain git merge-tree runs the driver that the .gitattributes of the checkout names");
        File.Delete(marker);

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        var made = outcome.Should().BeOfType<CandidateOutcome.Made>(outcome.ToString()).Subject;
        File.Exists(marker).Should().BeFalse("the driver did not run");
        made.Mode.Should().Be(CandidateMergeMode.AttributeSourceEmpty);
        (await bed.GitAsync("show", $"{made.Commit}:a.txt")).Should().Be(BaseText("m1", 1).Replace("l9", "h9").TrimEnd('\n'), "the plain text merge of both sides");
    }

    [Fact]
    public async Task D2_C6_WhenGitCannotBeToldNotToReadAttributes_AMergeAttributeOfTheCheckoutsOwnFile_AlsoRefuses_NeverRun()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var marker = Path.Combine(bed.Parent, "driver-ran");
        await bed.Repo.GitAsync("config", "merge.mark.driver", $"sh -c 'echo ran >> \"{marker}\"' sh %A");
        await File.WriteAllTextAsync(Path.Combine(bed.Repo.Path, ".gitattributes"), "*.txt merge=mark\n");
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("a.txt", BaseText("m1", 1)));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("a.txt", BaseText("h9", 9)));
        bed.Git = new CandidateGit(bed.Launcher) { AttributeSource = false };

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        outcome.Should().BeOfType<CandidateOutcome.Refused>(outcome.ToString()).Which.Reason.Should().Be(CandidateRefusal.MergeRefused);
        File.Exists(marker).Should().BeFalse("nothing ran");
    }

    [Fact]
    public async Task D2_C6_ADriverNamedInTheRepositorysOwnInfoAttributes_DoesNotRunEither()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var marker = Path.Combine(bed.Parent, "driver-ran");
        await bed.Repo.GitAsync("config", "merge.mark.driver", $"sh -c 'echo ran >> \"{marker}\"' sh %A");
        Directory.CreateDirectory(Path.Combine(bed.Repo.Path, ".git", "info"));
        await File.WriteAllTextAsync(Path.Combine(bed.Repo.Path, ".git", "info", "attributes"), "*.txt merge=mark\n");
        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("a.txt", BaseText("m1", 1)));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("a.txt", BaseText("h9", 9)));
        (await bed.RunAsync(bed.Repo.Path, "merge-tree", "--write-tree", b1, h)).ExitCode.Should().Be(0);
        File.Exists(marker).Should().BeTrue("POSITIVE CONTROL: the plain merge runs the driver of info/attributes");
        File.Delete(marker);

        var outcome = await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);

        outcome.Should().BeOfType<CandidateOutcome.Refused>(outcome.ToString()).Which.Reason.Should().Be(CandidateRefusal.MergeRefused, "an attribute the person wrote in the repository's own file is also not run");
        File.Exists(marker).Should().BeFalse();
    }

    [Fact]
    public async Task D2_C7_AHookOfTheRepository_DoesNotRun_ForTheCandidateNorForTheAdvance()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var canary = Path.Combine(bed.Parent, "hook-ran");
        var hooks = Path.Combine(bed.Repo.Path, ".git", "hooks");
        Directory.CreateDirectory(hooks);
        foreach (var name in new[] { "reference-transaction", "pre-commit", "commit-msg", "post-commit", "prepare-commit-msg", "post-merge" })
        {
            var hook = Path.Combine(hooks, name);
            await File.WriteAllTextAsync(hook, $"#!/bin/sh\necho {name} >> '{canary}'\n");
            MakeExecutable(hook);
        }

        var b1 = await bed.CommitAsync("b1", bed.Base, "b1", ("one.txt", "one\n"));
        var h = await bed.CommitAsync("h", bed.Base, "h", ("two.txt", "two\n"));
        File.Delete(canary);
        await bed.Repo.GitAsync("update-ref", "refs/heads/plain-control", b1);
        File.Exists(canary).Should().BeTrue("POSITIVE CONTROL: a plain git update-ref runs the reference-transaction hook");
        File.Delete(canary);

        var made = (CandidateOutcome.Made)await bed.Git.CandidateAsync(bed.Repo.Path, b1, h, Trailers);
        var created = await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", b1, CandidateGit.ZeroId);
        var advanced = await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", made.Commit, b1);

        created.Should().BeOfType<AdvanceOutcome.Moved>(created.ToString());
        advanced.Should().BeOfType<AdvanceOutcome.Moved>(advanced.ToString());
        File.Exists(canary).Should().BeFalse("no hook of the repository ran");
    }

    [Fact]
    public async Task D3_MergedTasks_DoNotCount_ATrailerOnASideCommit_OrOnACommitThatIsNotAMerge()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var start = await bed.CommitAsync("work/f/e", bed.Base, "start\n\nCoai-Task: forged-on-a-plain-commit", ("start.txt", "s\n"));
        var side = await bed.CommitAsync("side", start, "the coder's own commit\n\nCoai-Task: forged-on-the-side", ("side.txt", "s\n"));
        var made = (CandidateOutcome.Made)await bed.Git.CandidateAsync(bed.Repo.Path, start, side, Trailers with { Task = "the-real-one" });
        await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", made.Commit, start);

        var found = await bed.Git.MergedTasksAsync(bed.Repo.Path, "refs/heads/work/f/e");

        found.Should().BeOfType<MergedTasksOutcome.Found>().Which.Tasks.Should().Equal(["the-real-one"], "a trailer counts only on a merge commit of the first-parent line");
    }

    [Fact]
    public async Task D4_C5_ARefThatIsNotAtTheOldValue_IsNotMoved_AndTheAnswerSaysSo()
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var one = await bed.CommitAsync("c", bed.Base, "one", ("one.txt", "1\n"));
        var two = await bed.CommitAsync("c", bed.Base, "two", ("one.txt", "2\n"));
        var three = await bed.CommitAsync("c", bed.Base, "three", ("one.txt", "3\n"));
        await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", one, CandidateGit.ZeroId);
        await bed.Repo.GitAsync("update-ref", "refs/heads/work/f/e", two);

        var stale = await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", three, one);
        var existing = await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/e", three, CandidateGit.ZeroId);
        var absent = await bed.Git.AdvanceAsync(bed.Repo.Path, "refs/heads/work/f/none", three, one);

        stale.Should().Be(new AdvanceOutcome.Stale("refs/heads/work/f/e", one, two));
        existing.Should().Be(new AdvanceOutcome.Stale("refs/heads/work/f/e", CandidateGit.ZeroId, two), "the zero id says the ref must not be there");
        absent.Should().Be(new AdvanceOutcome.Stale("refs/heads/work/f/none", one, CandidateGit.ZeroId), "the ref is not there, which is its value of zero");
        (await bed.RefAsync("refs/heads/work/f/e")).Should().Be(two, "nothing moved");
        (await bed.RefAsync("refs/heads/work/f/none")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("refs/heads/main")]
    [InlineData("refs/tags/work/x")]
    [InlineData("refs/remotes/origin/work/x")]
    [InlineData("HEAD")]
    [InlineData("work/x")]
    [InlineData("refs/heads/work")]
    [InlineData("refs/heads/work/")]
    [InlineData("refs/heads/workx/a")]
    [InlineData("refs/heads/coder")]
    [InlineData("refs/heads/work/../main")]
    [InlineData("refs/heads/work/a..b")]
    [InlineData("refs/heads/work/a.lock")]
    [InlineData("refs/heads/work/-x")]
    [InlineData("refs/heads/work/a b")]
    [InlineData("refs/heads/work/a\nb")]
    [InlineData("refs/heads/work/a~1")]
    [InlineData("refs/heads/work/a:b")]
    [InlineData("refs/heads/work//a")]
    [InlineData("")]
    public async Task D4_C10_AWriteToARefOutsideWorkAndCoder_IsRefused_BeforeAnyProcess(string name)
    {
        await using var bed = await CandidateRepoBed.CreateAsync();
        var seen = bed.Launcher.Requests.Count;

        var outcome = await bed.Git.AdvanceAsync(bed.Repo.Path, name, bed.Base, CandidateGit.ZeroId);

        outcome.Should().BeOfType<AdvanceOutcome.Refused>().Which.Reason.Should().Be(AdvanceRefusal.BadRef);
        bed.Launcher.Requests.Count.Should().Be(seen, "no process starts for another ref name");
        (await bed.RefAsync("refs/heads/main")).Should().Be(bed.Base);
    }

    private static void MakeExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static string BaseText(string replacement, int line) =>
        string.Concat(CandidateRepoBed.BaseText.Split('\n').Take(9).Select((text, index) => (index + 1 == line ? replacement : text) + "\n"));
}
