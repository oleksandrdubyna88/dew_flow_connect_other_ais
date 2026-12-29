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

    private static async Task<(string Base, string Candidate)> WithAGitlinkAsync(CandidateChecksRig rig, string? gitmodules = null)
    {
        var withLink = await rig.Bed.CommitGitlinkAsync("b1g", rig.B1, "b1g: a gitlink", "vendor", rig.Bed.Base, gitmodules);
        var made = await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, withLink, rig.H, Trailers);
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());

        return (withLink, ((CandidateOutcome.Made)made).Commit);
    }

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

    private static async Task<(string Base, string Candidate)> WithAGitlinkAsync(CandidateChecksRig rig, string gitmodules, string oid)
    {
        var withLink = await rig.Bed.CommitGitlinkAsync("b1m", rig.B1, "b1m: a gitlink and its .gitmodules", "vendor", oid, gitmodules);
        var made = await rig.Bed.Git.CandidateAsync(rig.Bed.Repo.Path, withLink, rig.H, Trailers);
        made.Should().BeOfType<CandidateOutcome.Made>(made.ToString());

        return (withLink, ((CandidateOutcome.Made)made).Commit);
    }
}
