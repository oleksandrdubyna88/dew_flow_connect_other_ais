using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The hole <c>RESULTS_e5_s3_security_verify.md</c> measured ("Outside s3, urgent"): a coder — or a check step — writes a repository into its worktree (<c>emb/.git/...</c>, text files only), and coai's OWN git on the host, which reads that
/// repository with its own configuration, starts a program the repository names: a lazy fetch over <c>ssh://</c> with <c>core.sshCommand</c>, or a clean filter. The program runs as the person, in no unit.
/// </summary>
/// <remarks>
/// <para><b>Each road is shown by its EFFECT.</b> The program is a script that writes one marker file in the test's temp folder and nothing else; the "ssh" is that script, never a network. A PLAIN git command on the same planted tree runs the marker
/// (the positive control: without it a green test would only mean the plant did not work); the same command through coai's door must not, and a nested <c>.git</c> must end the turn before ANY git command starts in the tree.</para>
/// <para>Isolation: every git process of these tests runs with a scratch HOME and no global or system configuration (<see cref="IsolatedLauncher"/>); the planted repositories and their programs live in temp folders only.</para>
/// </remarks>
public sealed class ACoderTreeWithANestedRepositoryTests
{
    private const string Nested = "emb";

    private const string FakeId = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>Scratch HOME and no global/system git configuration for every git process the test starts, so nothing of the person's is read or written.</summary>
    private sealed class IsolatedLauncher(IProcessLauncher inner, string home) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            var environment = new Dictionary<string, string?>
            {
                ["HOME"] = home,
                ["XDG_CONFIG_HOME"] = home,
                ["GIT_CONFIG_GLOBAL"] = OperatingSystem.IsWindows() ? "NUL" : "/dev/null",
                ["GIT_CONFIG_NOSYSTEM"] = "1",
            };
            foreach (var (name, value) in request.Environment)
            {
                environment[name] = value;
            }

            return inner.RunAsync(request with { Environment = environment }, ct);
        }
    }

    /// <summary>A real coder worktree, a marker program, and the door, all in temp folders.</summary>
    private sealed class Scene : IAsyncDisposable
    {
        private readonly TempDir _scratch = TempDir.For("coai-nr-");

        private TempDir? _home;

        private Scene(BoundaryBed bed, WatchedLauncher launcher)
        {
            Bed = bed;
            Launcher = launcher;
            Git = new GitHistory(launcher);
            Marker = _scratch.At("marker.txt");
            Program = _scratch.At("program.sh");
            File.WriteAllText(Program, $"#!/bin/sh\necho ran >> '{Marker}'\nexit 0\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(Program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        public BoundaryBed Bed { get; }

        public WatchedLauncher Launcher { get; }

        public GitHistory Git { get; }

        public CoderTree Tree => Bed.Tree;

        public string Marker { get; }

        public string Program { get; }

        public bool Ran => File.Exists(Marker);

        public static async Task<Scene> CreateAsync()
        {
            Assert.SkipWhen(OperatingSystem.IsWindows(), "the marker program is a shell script");
            var bed = await BoundaryBed.CreateAsync();
            var scratchHome = TempDir.For("coai-nr-home-");
            var launcher = new WatchedLauncher(new IsolatedLauncher(new ProcessLauncher(), scratchHome.Path));
            var scene = new Scene(bed, launcher);
            scene._home = scratchHome;
            foreach (var (key, value) in new[] { ("user.email", "t@t"), ("user.name", "t"), ("commit.gpgsign", "false") })
            {
                await scene.PlainAsync(bed.Main, "config", key, value);
            }

            return scene;
        }

        /// <summary>A PLAIN git command (no hardening) — setup and the positive control only.</summary>
        public async Task<ProcessResult> PlainAsync(string directory, params string[] args) =>
            await Launcher.RunAsync(new ProcessRequest("git", args, directory) { Timeout = TimeSpan.FromSeconds(60) }, TestContext.Current.CancellationToken);

        /// <summary>The nested repository of the lazy-fetch road: TEXT FILES ONLY — HEAD, a ref, an empty objects folder and a config with a promisor remote on ssh:// and core.sshCommand set to the marker program.</summary>
        public void PlantLazyFetchRepository(string name = Nested)
        {
            var git = Path.Combine(Tree.Root, name, ".git");
            Directory.CreateDirectory(Path.Combine(git, "refs", "heads"));
            Directory.CreateDirectory(Path.Combine(git, "objects"));
            File.WriteAllText(Path.Combine(git, "HEAD"), "ref: refs/heads/m\n");
            File.WriteAllText(Path.Combine(git, "refs", "heads", "m"), FakeId + "\n");
            File.WriteAllText(
                Path.Combine(git, "config"),
                $"[core]\n\trepositoryformatversion = 1\n\tsshCommand = {Program}\n[extensions]\n\tpartialClone = origin\n[remote \"origin\"]\n\turl = ssh://example.invalid/x.git\n\tpromisor = true\n");
        }

        /// <summary>The nested repository of the clean-filter road: a real repository whose file differs from its index entry and whose own configuration names the marker program as a clean filter. Returns its HEAD.</summary>
        public async Task<string> PlantFilterRepositoryAsync(string name = Nested)
        {
            var inner = Path.Combine(Tree.Root, name);
            Directory.CreateDirectory(inner);
            (await PlainAsync(inner, "init", "-q", "-b", "m")).ExitCode.Should().Be(0);
            await File.WriteAllTextAsync(Path.Combine(inner, "f.txt"), "one\n", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(inner, "g.txt"), "same\n", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(inner, ".gitattributes"), "*.txt filter=pwn\n", TestContext.Current.CancellationToken);
            await PlainAsync(inner, "add", "-A");
            (await PlainAsync(inner, "-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "one")).ExitCode.Should().Be(0);
            await PlainAsync(inner, "config", "filter.pwn.clean", Program);
            // The SAME size, so git cannot tell from the size alone and must read the file through the clean filter to know whether it changed (a file that only grew would never be filtered).
            await Task.Delay(50, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(inner, "f.txt"), "two\n", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(inner, "g.txt"), "same\n", TestContext.Current.CancellationToken);
            Ran.Should().BeFalse("the plant itself ran nothing");

            return (await PlainAsync(inner, "rev-parse", "HEAD")).StdOut.Trim();
        }

        /// <summary>Puts a gitlink at <paramref name="name"/> into the INDEX with no process that could read the nested repository (<c>update-index --cacheinfo</c>), and into HEAD when <paramref name="commit"/>.</summary>
        public async Task LinkAsync(string id, bool commit, string name = Nested)
        {
            (await PlainAsync(Tree.Root, "update-index", "--add", "--cacheinfo", $"160000,{id},{name}")).ExitCode.Should().Be(0);
            if (commit)
            {
                (await PlainAsync(Tree.Root, "commit", "-q", "-m", "a gitlink")).ExitCode.Should().Be(0);
            }
        }

        public async Task<string> HeadAsync() => (await CoderCommits.HeadAsync(Git, Tree, TestContext.Current.CancellationToken)).Head;

        public async ValueTask DisposeAsync()
        {
            await Bed.DisposeAsync();
            _home?.Dispose();
            _scratch.Dispose();
        }
    }

    // ---------- the positive controls: the plant works, so a green test means something ----------

    [Fact]
    public async Task POSITIVE_CONTROL_ThePlantedLazyFetchRepository_RunsItsProgramForAPlainGitStatus()
    {
        await using var scene = await Scene.CreateAsync();
        scene.PlantLazyFetchRepository();
        await scene.LinkAsync(FakeId, commit: false);

        var status = await scene.PlainAsync(scene.Tree.Root, "status", "--porcelain");

        scene.Ran.Should().BeTrue($"a plain git status starts the lazy fetch of the nested repository, and with it core.sshCommand ({status.StdErr})");
    }

    [Fact]
    public async Task POSITIVE_CONTROL_ThePlantedCleanFilterRepository_RunsItsProgramForAPlainGitStatus()
    {
        await using var scene = await Scene.CreateAsync();
        await scene.LinkAsync(await scene.PlantFilterRepositoryAsync(), commit: false);

        var status = await scene.PlainAsync(scene.Tree.Root, "status", "--porcelain");

        scene.Ran.Should().BeTrue($"a plain git status makes the nested repository run its clean filter ({status.StdErr})");
    }

    [Theory]
    [InlineData("ssh")]
    [InlineData("filter")]
    public async Task POSITIVE_CONTROL_TheDoorsOldArgvAndEnvironment_RanTheProgram_SoTheFixIsWhatStopsIt(string road)
    {
        await using var scene = await Scene.CreateAsync();
        if (road == "ssh")
        {
            scene.PlantLazyFetchRepository();
            await scene.LinkAsync(FakeId, commit: false);
        }
        else
        {
            await scene.LinkAsync(await scene.PlantFilterRepositoryAsync(), commit: false);
        }

        // Exactly what the door ran BEFORE this fix: the two hardening flags, the status as the caller wrote it, and an environment that only took the six moving names out.
        var old = new Dictionary<string, string?>(new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES" }.ToDictionary(name => name, string? (_) => null));
        await scene.Launcher.RunAsync(
            new ProcessRequest("git", ["-c", "core.hooksPath=/dev/null", "-c", "core.fsmonitor=false", "--no-optional-locks", "status", "--porcelain=v1", "-z", "--untracked-files=all"], scene.Tree.Root) { Environment = old, Timeout = TimeSpan.FromSeconds(60) },
            TestContext.Current.CancellationToken);

        scene.Ran.Should().BeTrue($"BEFORE the fix the hardened status of coai ran the program of the nested repository on the host ({road})");
    }

    // ---------- the measures at the door ----------

    [Fact]
    public void TheDoorsEnvironment_StopsALazyFetchAndAPrompt_AndItsStatusIgnoresSubmodules()
    {
        CoderGit.Environment.Should().ContainKey("GIT_NO_LAZY_FETCH").WhoseValue.Should().Be("1");
        CoderGit.Environment.Should().ContainKey("GIT_TERMINAL_PROMPT").WhoseValue.Should().Be("0");
        CoderGit.Argv(["--no-optional-locks", "status", "--porcelain=v1"]).Should().Contain("--ignore-submodules=all");
        CoderGit.Argv(["status", "--porcelain=v1", "--ignore-submodules=none"]).Should().ContainSingle(argument => argument.StartsWith("--ignore-submodules", StringComparison.Ordinal), "a caller's own value cannot take the flag back").Which.Should().Be("--ignore-submodules=all");
        CoderGit.Argv(["add", "-A"]).Should().NotContain(argument => argument.StartsWith("--ignore-submodules", StringComparison.Ordinal), "only status takes the flag");
        CoderGit.Argv(["status"]).Take(4).Should().Equal("-c", "core.hooksPath=/dev/null", "-c", "core.fsmonitor=false");
    }

    [Theory]
    [InlineData("--ignore-sub=none")]
    [InlineData("--ignore-submodules")]
    [InlineData("--ignore-submodules=none")]
    [InlineData("--ignore-s=dirty")]
    [InlineData("--ignore-")]
    public void AStatusTakesOutEveryCallerOptionThatStartsWithIgnoreDash_SoNoShortSpellingTakesTheFlagBack(string spelling)
    {
        var argv = CoderGit.Argv(["--no-optional-locks", "status", "--porcelain=v1", spelling, "--ignored=matching", "--", "--ignore-sub=none"]);

        argv.TakeWhile(argument => argument != "--").Where(argument => argument.StartsWith("--ignore-", StringComparison.Ordinal)).Should().ContainSingle("E2G-S3: git takes a unique prefix of a long option and the last one wins, so the door's flag is the only --ignore- option left before the paths").Which.Should().Be("--ignore-submodules=all");
        argv.Should().Contain("--ignored=matching", "--ignored is another option and stays");
        argv.Should().EndWith(new[] { "--", "--ignore-sub=none" }, "what follows a lone -- is a path, not an option");
        argv.ToList().IndexOf("--ignore-submodules=all").Should().BeLessThan(argv.ToList().IndexOf("--"), "the door's flag comes before the paths");
    }

    [Theory]
    [InlineData("ssh")]
    [InlineData("filter")]
    public async Task WithTheDoorsOwnArgvAndEnvironment_AStatusRunsNoProgramOfTheNestedRepository(string road)
    {
        await using var scene = await Scene.CreateAsync();
        if (road == "ssh")
        {
            scene.PlantLazyFetchRepository();
            await scene.LinkAsync(FakeId, commit: false);
        }
        else
        {
            await scene.LinkAsync(await scene.PlantFilterRepositoryAsync(), commit: false);
        }

        // Bypassing the refusal on purpose: this is the SECOND wall — what git itself does with the door's argv and environment.
        var status = await scene.Launcher.RunAsync(
            new ProcessRequest("git", CoderGit.Argv(["--no-optional-locks", "status", "--porcelain=v1", "-z", "--untracked-files=all"]), scene.Tree.Root) { Environment = CoderGit.Environment, Timeout = TimeSpan.FromSeconds(60) },
            TestContext.Current.CancellationToken);

        status.ExitCode.Should().Be(0, status.StdErr);
        scene.Ran.Should().BeFalse($"GIT_NO_LAZY_FETCH=1 and --ignore-submodules=all: git did not start the nested repository's program ({road})");
    }

    [Theory]
    [InlineData("ssh", "status", "--porcelain")]
    [InlineData("ssh", "add", "-A")]
    [InlineData("ssh", "commit", "--allow-empty", "-m", "x")]
    [InlineData("ssh", "reset", "--hard", "--quiet", "HEAD")]
    [InlineData("filter", "status", "--porcelain")]
    [InlineData("filter", "add", "-A")]
    [InlineData("filter", "commit", "--allow-empty", "-m", "x")]
    public async Task ANestedRepositoryInTheTree_EndsTheCommandAtTheDoor_NoProcessStarts_AndNoProgramRuns(string road, params string[] args)
    {
        await using var scene = await Scene.CreateAsync();
        if (road == "ssh")
        {
            scene.PlantLazyFetchRepository();
            await scene.LinkAsync(FakeId, commit: false);
        }
        else
        {
            await scene.LinkAsync(await scene.PlantFilterRepositoryAsync(), commit: false);
        }

        var before = scene.Launcher.Requests.Count;

        var answer = await scene.Git.InCoderTreeAsync(scene.Tree, args, TestContext.Current.CancellationToken);

        scene.Ran.Should().BeFalse($"the program of the nested repository ran on the host for 'git {string.Join(' ', args)}' ({road})");
        answer.Ran.Should().BeFalse("a refusal, not a run that failed");
        answer.Refusal.Should().Contain($"{Nested}/.git").And.Contain("no git command was run");
        scene.Launcher.Requests.Count.Should().Be(before, "no process was started");
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task AFolderThatCannotBeLookedAt_IsTheRefusalSentence_NotAnException()
    {
        Assert.SkipWhen(Environment.UserName == "root", "a folder with a read right and no search right needs a user that is not root, on a system with modes");
        await using var scene = await Scene.CreateAsync();
        var closed = Path.Combine(scene.Tree.Root, "closed");
        Directory.CreateDirectory(Path.Combine(closed, "inner"));
        scene.Tree.NestedGit().Should().BeEmpty("CONTROL: the tree is plain until the folder is closed");
        File.SetUnixFileMode(closed, UnixFileMode.UserRead);
        try
        {
            var sentence = string.Empty;
            var look = () => sentence = scene.Tree.NestedGit();

            look.Should().NotThrow("E2G-S2: every look at the tree, the one at a child included, is inside the try, so the refusal is a sentence and not a fault of the door. (On this host the .NET enumerator itself stats the entries, so this case fails at the listing; the look at a child that fails alone, a path too long, cannot be made without changing the process's folder.)");
            sentence.Should().Contain("closed").And.Contain("could not be looked at").And.Contain("no git command was run");
            CoderGit.Refusal(scene.Tree, ["status"]).Should().Contain("could not be looked at");
        }
        finally
        {
            File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    // ---------- the sites of the finding: the commit of a turn, a later turn, the restore ----------

    [Fact]
    public async Task ATurnThatWroteANestedRepository_IsNotCommitted_NothingIsStaged_AndNoProgramRuns()
    {
        await using var scene = await Scene.CreateAsync();
        var head = await scene.HeadAsync();
        scene.PlantLazyFetchRepository();
        await File.WriteAllTextAsync(Path.Combine(scene.Tree.Root, "work.txt"), "honest work beside it\n", TestContext.Current.CancellationToken);

        var made = await CoderCommits.CommitAsync(scene.Git, scene.Tree, "turn", TestContext.Current.CancellationToken);

        scene.Ran.Should().BeFalse("git add -A made a gitlink of the planted repository and the next git command ran its program");
        made.Failure.Should().NotBeNull();
        made.Failure!.Stop.Should().Be("coder-commit");
        made.Failure.Reason.Should().Contain($"{Nested}/.git").And.Contain("no git command was run");
        (await scene.HeadAsync()).Should().Be(head);
        (await scene.PlainAsync(scene.Tree.Root, "ls-files", "--cached")).StdOut.Should().NotContain("work.txt", "nothing was staged: the refusal came before add");
    }

    [Fact]
    public async Task ALaterTurn_WhoseHeadAlreadyHoldsTheGitlink_IsNotCommitted_AndNoProgramRuns()
    {
        await using var scene = await Scene.CreateAsync();
        await scene.LinkAsync(FakeId, commit: true);
        var head = await scene.HeadAsync();
        scene.PlantLazyFetchRepository();
        await File.WriteAllTextAsync(Path.Combine(scene.Tree.Root, "work.txt"), "a later turn\n", TestContext.Current.CancellationToken);

        var made = await CoderCommits.CommitAsync(scene.Git, scene.Tree, "turn 2", TestContext.Current.CancellationToken);

        scene.Ran.Should().BeFalse("git add -A and git commit of a later turn ran the program of the nested repository");
        made.Failure.Should().NotBeNull();
        made.Failure!.Reason.Should().Contain($"{Nested}/.git");
        (await scene.HeadAsync()).Should().Be(head);
    }

    [Fact]
    public async Task TheRestore_OfATreeWithANestedRepository_EndsWithTheSentence_AndNoProgramRuns()
    {
        await using var scene = await Scene.CreateAsync();
        await scene.LinkAsync(FakeId, commit: true);
        var head = await scene.HeadAsync();
        scene.PlantLazyFetchRepository();

        var sentence = await CoderRestore.RestoreAsync(scene.Git, scene.Tree, head, TestContext.Current.CancellationToken);

        scene.Ran.Should().BeFalse("the status after the restore ran the program of the nested repository");
        sentence.Should().Contain($"{Nested}/.git", "the worktree was not put back and the job learns why");
    }

    // ---------- the controls the other way: a normal tree and the real mount still pass ----------

    [Fact]
    public async Task ANormalTree_StillCommitsAndRestores_ThroughTheDoor()
    {
        await using var scene = await Scene.CreateAsync();
        var head = await scene.HeadAsync();
        await File.WriteAllTextAsync(Path.Combine(scene.Tree.Root, "work.txt"), "honest work\n", TestContext.Current.CancellationToken);
        (await scene.Git.InCoderTreeAsync(scene.Tree, ["--no-optional-locks", "status", "--porcelain=v1"], TestContext.Current.CancellationToken)).Ok.Should().BeTrue();

        var made = await CoderCommits.CommitAsync(scene.Git, scene.Tree, "turn", TestContext.Current.CancellationToken);

        made.Failure.Should().BeNull();
        made.Head.Should().NotBe(head);
        await File.WriteAllTextAsync(Path.Combine(scene.Tree.Root, "left.txt"), "a model left this\n", TestContext.Current.CancellationToken);
        (await CoderRestore.RestoreAsync(scene.Git, scene.Tree, made.Head, TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task TheRealMountOfTheBase_AnEmptyFolderOnTheHost_StillPassesTheDoor_ForStatusCommitAndRestore()
    {
        await using var world = await CoderSubmoduleWorld.CreateAsync();
        foreach (var (key, value) in new[] { ("user.email", "t@t"), ("user.name", "t"), ("commit.gpgsign", "false") })
        {
            await world.Launcher.RunAsync(new ProcessRequest("git", ["config", key, value], world.Main.Path), TestContext.Current.CancellationToken);
        }

        var tree = await world.WorktreeAsync(CoderTestBed.JobId(31));
        var mounts = await new CoderSubmodules(world.Launcher).ProvideAsync(world.Main.Path, world.BaseSha, tree.Root, world.Folder, TestContext.Current.CancellationToken);
        tree = tree with { Protected = mounts.Protected };
        var git = new GitHistory(world.Launcher);
        Directory.Exists(Path.Combine(tree.Root, CoderSubmoduleWorld.MountPath)).Should().BeTrue("the mount's place is the empty folder git leaves for a gitlink");

        (await git.InCoderTreeAsync(tree, ["--no-optional-locks", "status", "--porcelain=v1"], TestContext.Current.CancellationToken)).Ok.Should().BeTrue();
        await File.WriteAllTextAsync(Path.Combine(tree.Root, "work.txt"), "honest work\n", TestContext.Current.CancellationToken);
        var made = await CoderCommits.CommitAsync(git, tree, "turn", TestContext.Current.CancellationToken);
        made.Failure.Should().BeNull();
        (await CoderRestore.RestoreAsync(git, tree, made.Head, TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    // ---------- the look for a repository below the root ----------

    private static CoderTree TreeAt(string root) => new(root, root, string.Empty);

    [Fact]
    public void ANestedGit_IsFound_AsAFolderAFileAndInAnyCase_AtAnyDepth()
    {
        using var folder = TempDir.For("coai-nr-walk-");
        var root = Directory.CreateDirectory(folder.At("tree")).FullName;
        var tree = TreeAt(root);
        File.WriteAllText(Path.Combine(root, ".git"), "gitdir: /x\n");
        tree.NestedGit().Should().BeEmpty("the root's own .git is the worktree's pointer, which Verify compares");

        Directory.CreateDirectory(Path.Combine(root, "a", "b", ".git"));
        tree.NestedGit().Should().Contain("a/b/.git").And.Contain("no git command was run");
        Directory.Delete(Path.Combine(root, "a", "b", ".git"));
        File.WriteAllText(Path.Combine(root, "a", "b", ".git"), "gitdir: /elsewhere\n");
        tree.NestedGit().Should().Contain("a/b/.git", "a .git FILE is a repository's pointer too");
        File.Delete(Path.Combine(root, "a", "b", ".git"));
        tree.NestedGit().Should().BeEmpty();

        Directory.CreateDirectory(Path.Combine(root, "c", ".GIT"));
        tree.NestedGit().Should().Contain("c/.GIT", "the case of the name is not a wall");
    }

    [Fact]
    public void NamesThatOnlyLookLikeGit_AreNotARepository()
    {
        using var folder = TempDir.For("coai-nr-walk-");
        var root = Directory.CreateDirectory(folder.At("tree")).FullName;
        File.WriteAllText(Path.Combine(root, ".git"), "gitdir: /x\n");
        foreach (var name in new[] { ".github", ".gitignore", ".gitmodules", ".gitattributes", "a.git", "git", "x.git.bak" })
        {
            Directory.CreateDirectory(Path.Combine(root, "sub", name));
            File.WriteAllText(Path.Combine(root, "sub", name, "f.txt"), "x\n");
            File.WriteAllText(Path.Combine(root, name + ".txt"), "x\n");
        }

        TreeAt(root).NestedGit().Should().BeEmpty();
    }

    [Fact]
    public void ALinkIsNotFollowed_ButALinkNamedGit_IsAHit()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "symbolic links need a privilege on Windows");
        using var folder = TempDir.For("coai-nr-walk-");
        var root = Directory.CreateDirectory(folder.At("tree")).FullName;
        var outside = Directory.CreateDirectory(folder.At("outside", ".git")).Parent!.FullName;
        File.CreateSymbolicLink(Path.Combine(root, "link"), outside);
        TreeAt(root).NestedGit().Should().BeEmpty("a link to a folder that holds a .git is not walked");

        File.CreateSymbolicLink(Path.Combine(Directory.CreateDirectory(Path.Combine(root, "d")).FullName, ".git"), outside);
        TreeAt(root).NestedGit().Should().Contain("d/.git");
    }

    [Fact]
    public async Task TheRealMount_IsNoNestedGit_AndAMountThatTheCoderFilledWithAGit_Is()
    {
        await using var world = await CoderSubmoduleWorld.CreateAsync();
        var tree = await world.WorktreeAsync(CoderTestBed.JobId(32));
        Directory.Exists(Path.Combine(tree.Root, CoderSubmoduleWorld.MountPath)).Should().BeTrue();
        tree.NestedGit().Should().BeEmpty("POSITIVE CONTROL: the empty folder git leaves for the gitlink of .agents/conventions");

        Directory.CreateDirectory(Path.Combine(tree.Root, CoderSubmoduleWorld.MountPath, ".git"));

        tree.NestedGit().Should().Contain($"{CoderSubmoduleWorld.MountPath}/.git");
    }
}
