using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E5-M4 of the security verify of E5 s3 (t3, SPEC section I): coai's own git, run on the host in the candidate's tree, must not run a program that the CODE of the candidate chose. Git starts a child <c>git status</c> inside a gitlink folder that holds a repository, with that repository's own configuration: a clean filter
/// or a <c>core.sshCommand</c> that a check step wrote there then runs on the host, as the person, in no unit. The measures: the walk for a nested <c>.git</c> comes BEFORE any git command in the tree (before and after the round), a gitlink that no mount covers refuses the candidate, and every git command of the tree
/// carries <c>--ignore-submodules=all</c> on a status, <c>GIT_NO_LAZY_FETCH=1</c> and <c>GIT_TERMINAL_PROMPT=0</c>.
/// </summary>
/// <remarks>
/// Real units, real git, a scratch home and an isolated git configuration (<see cref="CandidateScratchGit"/>). The only program is a marker script that writes one marker file. Nothing here uses the network: the ssh road is a marker program named as <c>core.sshCommand</c>.
/// </remarks>
public sealed class ACandidateTreeRunsNoRepositoryProgramTests
{
    private static readonly CandidateTrailers Trailers = new("e5-s3-fix", "r20261201101010-0a1b2c3d", "w20261201101010-0a1b2c3d");

    /// <summary>The step that makes, in the gitlink folder <c>vendor</c>, a repository whose own configuration names a clean filter and whose one file differs from its index.</summary>
    private static string NestedWithCleanFilter(string clean) =>
        "mkdir -p vendor && cd vendor && git init -q . && echo a > f && git add f && git -c user.email=a@b -c user.name=n -c commit.gpgsign=false commit -qm x" +
        $" && printf '[filter \"pwn\"]\\n\\tclean = sh {clean}\\n' >> .git/config && echo '* filter=pwn' > .gitattributes && echo b > f";

    /// <summary>The step that writes only text files: a promisor remote on <c>ssh://</c> whose HEAD names an object that is not there, and a <c>core.sshCommand</c> of the marker program.</summary>
    private static string NestedWithSshCommand(string ssh) =>
        "mkdir -p vendor/.git/objects vendor/.git/refs/heads && cd vendor && printf 'ref: refs/heads/m\\n' > .git/HEAD && printf '1111111111111111111111111111111111111111\\n' > .git/refs/heads/m" +
        $" && printf '[core]\\n\\trepositoryformatversion = 1\\n\\tsshCommand = sh {ssh}\\n[extensions]\\n\\tpartialClone = origin\\n[remote \"origin\"]\\n\\turl = ssh://example.invalid/x\\n\\tpromisor = true\\n' > .git/config";

    private static async Task<(string Base, string Candidate)> WithAGitlinkAsync(CandidateChecksRig rig, string? gitmodules = null)
    {
        var withLink = await rig.Bed.CommitGitlinkAsync("b1g", rig.B1, "b1g: a gitlink", "vendor", rig.Bed.Base, gitmodules);
        var made = await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, withLink, rig.H, Trailers);
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());

        return (withLink, ((CandidateOutcome.Made)made).Commit);
    }

    private static IReadOnlyList<ProcessRequest> GitInTheTree(CandidateChecksRig rig) =>
        [.. rig.Bed.Launcher.Requests.Where(request => request.Executable == "git" && Path.GetFileName(request.WorkingDirectory) == CandidateWorktree.FolderOf(rig.RunId, 1))];

    private static async Task<(CandidateChecksResult Result, int Units)> RoundAsync(CandidateChecksRig rig, string candidate, string baseCommit)
    {
        var result = await rig.Checks.RunAsync(rig.Request(candidate: candidate) with { BaseCommit = baseCommit });

        return (result, rig.Bed.Launcher.Requests.Count(request => request.Executable == "systemd-run"));
    }

    [Fact]
    public async Task M4_ANestedRepositoryWithACleanFilter_RunsNoProgramOnTheHost_AfterTheRound()
    {
        using var scratch = new CandidateScratchGit();
        var clean = scratch.Program("nested-clean-filter", "cat");
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell(NestedWithCleanFilter(clean), "echo tested"), wrap: scratch.Wrap);
        var (baseCommit, candidate) = await WithAGitlinkAsync(rig);

        var (result, _) = await RoundAsync(rig, candidate, baseCommit);

        scratch.Ran("nested-clean-filter").Should().BeFalse("no program that a nested repository's own configuration names runs on the host: " + result.Note);
        result.IsGreen.Should().BeFalse();
        rig.Trees.Find(CandidateChecksRig.RepositoryId, (await rig.CheckIdOfAsync()) ?? string.Empty).Should().BeNull("no record");
    }

    [Fact]
    public async Task M4_APositiveControl_APlainStatusInThatTree_RunsTheFilter()
    {
        using var scratch = new CandidateScratchGit();
        await using var rig = await CandidateChecksRig.CreateAsync(wrap: scratch.Wrap);
        var clean = scratch.Program("nested-clean-filter", "cat");
        var control = rig.Folder("control");
        Directory.CreateDirectory(control);
        await rig.Bed.GitOkAsync(control, ["init", "-q", "-b", "main", "."]);
        await rig.Bed.GitOkAsync(control, ["update-index", "--add", "--cacheinfo", $"160000,{rig.Bed.Base},vendor"]);
        var made = await rig.Bed.Launcher.RunAsync(new ProcessRequest("/bin/sh", ["-c", NestedWithCleanFilter(clean)], control));
        made.ExitCode.Should().Be(0, made.StdErr);

        await rig.Bed.GitOkAsync(control, ["status", "--porcelain=v1"]);

        scratch.Ran("nested-clean-filter").Should().BeTrue("POSITIVE CONTROL: a plain git status of a tree with that gitlink runs the nested repository's filter, so the tests above and below can fail");
    }

    [Fact]
    public async Task M4_ANestedRepositoryWithASshCommand_InTextFilesOnly_RunsNoProgramOnTheHost_AfterTheRound()
    {
        using var scratch = new CandidateScratchGit();
        var ssh = scratch.Program("nested-ssh-command", "exit 1");
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell(NestedWithSshCommand(ssh), "echo tested"), wrap: scratch.Wrap);
        var (baseCommit, candidate) = await WithAGitlinkAsync(rig);

        var (result, _) = await RoundAsync(rig, candidate, baseCommit);

        scratch.Ran("nested-ssh-command").Should().BeFalse("no lazy fetch and no ssh command of a nested repository on the host: " + result.Note);
        result.IsGreen.Should().BeFalse();
    }

    [Fact]
    public async Task M4_APositiveControl_APlainStatus_RunsTheSshCommandOfTheNestedRepository()
    {
        using var scratch = new CandidateScratchGit();
        await using var rig = await CandidateChecksRig.CreateAsync(wrap: scratch.Wrap);
        var ssh = scratch.Program("nested-ssh-command", "exit 1");
        var control = rig.Folder("control");
        Directory.CreateDirectory(control);
        await rig.Bed.GitOkAsync(control, ["init", "-q", "-b", "main", "."]);
        await rig.Bed.GitOkAsync(control, ["update-index", "--add", "--cacheinfo", $"160000,{rig.Bed.Base},vendor"]);
        var made = await rig.Bed.Launcher.RunAsync(new ProcessRequest("/bin/sh", ["-c", NestedWithSshCommand(ssh)], control));
        made.ExitCode.Should().Be(0, made.StdErr);

        await rig.Bed.RunAsync(control, "status", "--porcelain=v1");

        scratch.Ran("nested-ssh-command").Should().BeTrue("POSITIVE CONTROL: a plain git status starts the ssh command of the nested promisor repository (text files only)");
    }

    [Fact]
    public async Task M4_ADotGitBelowTheRoot_WrittenByAStep_EndsTheRound_AndNoGitCommandRunsInTheTreeAfterIt()
    {
        await using var rig = await CandidateChecksRig.CreateAsync(ToolchainFixture.Shell("mkdir -p src/.git && echo x > src/.git/config", "echo tested"));

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.ChecksChangedTree, result.Note);
        result.IsGreen.Should().BeFalse();
        var requests = rig.Bed.Launcher.Requests;
        var lastUnit = requests.Select((request, index) => (request, index)).Last(item => item.request.Executable == "systemd-run").index;
        requests.Skip(lastUnit + 1).Where(request => request.Executable == "git" && Path.GetFileName(request.WorkingDirectory) == CandidateWorktree.FolderOf(rig.RunId, 1)).Should().BeEmpty("the walk for a .git entry comes before git: after the round no git command ran in the tree");
    }

    [Fact]
    public async Task M4_ADotGitBelowTheRoot_BeforeTheRound_EndsTheRound_BeforeAnyGitCommandInTheTree()
    {
        await using var rig = await CandidateChecksRig.CreateAsync(afterWorktree: tree =>
        {
            Directory.CreateDirectory(Path.Combine(tree, "src", ".git"));

            return File.WriteAllTextAsync(Path.Combine(tree, "src", ".git", "config"), "[core]\n");
        });

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.ChecksChangedTree, result.Note);
        GitInTheTree(rig).Should().BeEmpty("no git command ran in a tree that holds a .git entry below its root");
        rig.Bed.Launcher.Requests.Should().NotContain(request => request.Executable == "systemd-run", "nothing ran");
    }

    [Fact]
    public async Task M4_ALinkNamedDotGit_BelowTheRoot_IsFound_Too()
    {
        await using var rig = await CandidateChecksRig.CreateAsync(afterWorktree: tree =>
        {
            File.CreateSymbolicLink(Path.Combine(tree, "src", ".git"), "/nonexistent-coai-target");

            return Task.CompletedTask;
        });

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.ChecksChangedTree, result.Note);
        GitInTheTree(rig).Should().BeEmpty();
    }

    [Fact]
    public async Task M4_EveryGitCommandInTheCandidateTree_HasNoLazyFetch_NoPrompt_AndEveryStatusIgnoresSubmodules()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();

        var result = await rig.Checks.RunAsync(rig.Request());

        result.State.Should().Be(CandidateChecksResult.Green, result.Note);
        // The one git command of the tree that is not of this door is the rev-parse HEAD of ChecksAtBase (E4, the shared coder-tree door): it is not a way to run a program (measured), and the fix of that shared door is the E2 one.
        var inTree = GitInTheTree(rig).Where(request => request.Arguments.Contains("core.attributesFile=/dev/null")).ToList();
        inTree.Should().HaveCountGreaterThan(3, "clean, two status and the rev-parse of the state, all of the candidate door");
        foreach (var request in inTree)
        {
            request.Environment.Should().Contain(new KeyValuePair<string, string?>("GIT_NO_LAZY_FETCH", "1"), string.Join(' ', request.Arguments));
            request.Environment.Should().Contain(new KeyValuePair<string, string?>("GIT_TERMINAL_PROMPT", "0"), string.Join(' ', request.Arguments));
        }

        var statuses = inTree.Where(request => request.Arguments.Contains("status")).ToList();
        statuses.Should().NotBeEmpty();
        statuses.Should().OnlyContain(request => request.Arguments.Contains("--ignore-submodules=all"), "a status never goes into a gitlink folder");
    }

    [Fact]
    public async Task M4_AGitlinkThatNoMountCovers_RefusesTheCandidate_BeforeAnyStepRuns()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var (baseCommit, candidate) = await WithAGitlinkAsync(rig);

        var (result, units) = await RoundAsync(rig, candidate, baseCommit);

        result.State.Should().Be(CandidateChecksResult.BoundaryRefused, result.Note);
        result.IsGreen.Should().BeFalse();
        units.Should().Be(0, "no unit was started");
        (await rig.ListedAsync()).Should().ContainSingle("the worktree that was made is removed");
    }

    [Fact]
    public async Task M4_AGitlinkThatAMountCovers_IsAccepted_AndItsFolderIsLeftEmptyOnTheHost()
    {
        await using var rig = await CandidateChecksRig.CreateAsync();
        var (baseCommit, candidate, _) = await WithACoveredGitlinkAsync(rig);

        var (result, _) = await RoundAsync(rig, candidate, baseCommit);

        result.State.Should().Be(CandidateChecksResult.Green, result.Note);
    }

    [Fact]
    public async Task M4_AFolderOfACoveredGitlink_ThatIsNotEmptyOnTheHost_EndsTheRound_WithNoGitCommandInTheTree()
    {
        string? written = null;
        await using var rig = await CandidateChecksRig.CreateAsync(afterWorktree: tree =>
        {
            written = Path.Combine(tree, "vendor", "planted.txt");

            return File.WriteAllTextAsync(written, "x\n");
        });
        var (baseCommit, candidate, _) = await WithACoveredGitlinkAsync(rig);

        var (result, units) = await RoundAsync(rig, candidate, baseCommit);

        result.State.Should().Be(CandidateChecksResult.ChecksChangedTree, result.Note);
        units.Should().Be(0);
        GitInTheTree(rig).Should().BeEmpty();
        written.Should().NotBeNull();
    }

    /// <summary>A candidate with a gitlink <c>vendor</c> that a mount covers: <c>.gitmodules</c> in the base, and the submodule's own git folder (a bare clone of a made-up source repository) in the main checkout's <c>.git/modules</c>.</summary>
    private static async Task<(string Base, string Candidate, string Pin)> WithACoveredGitlinkAsync(CandidateChecksRig rig)
    {
        var source = rig.Folder("submodule-source");
        Directory.CreateDirectory(source);
        await rig.Bed.GitOkAsync(source, ["init", "-q", "-b", "main", "."]);
        await File.WriteAllTextAsync(Path.Combine(source, "rules.txt"), "rule\n");
        await rig.Bed.GitOkAsync(source, ["add", "-A"]);
        await rig.Bed.GitOkAsync(source, ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "rules"]);
        var pin = (await rig.Bed.GitOkAsync(source, ["rev-parse", "HEAD"])).Trim();
        var modules = Path.Combine(rig.Bed.Repo.Path, ".git", "modules");
        Directory.CreateDirectory(modules);
        await rig.Bed.GitOkAsync(rig.Bed.Repo.Path, ["clone", "-q", "--bare", source, Path.Combine(modules, "vendor")]);
        var (baseCommit, candidate) = await WithAGitlinkAsync(rig, "[submodule \"vendor\"]\n\tpath = vendor\n\turl = ../source\n", pin);

        return (baseCommit, candidate, pin);
    }

    private static async Task<(string Base, string Candidate)> WithAGitlinkAsync(CandidateChecksRig rig, string gitmodules, string oid)
    {
        var withLink = await rig.Bed.CommitGitlinkAsync("b1m", rig.B1, "b1m: a gitlink and its .gitmodules", "vendor", oid, gitmodules);
        var made = await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, withLink, rig.H, Trailers);
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());

        return (withLink, ((CandidateOutcome.Made)made).Commit);
    }
}
