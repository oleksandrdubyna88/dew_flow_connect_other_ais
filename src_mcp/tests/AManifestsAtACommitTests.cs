using System.Text;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s2 t2 (security): the manifests of a COMMIT, read from the objects of the main repository — real git, real repositories. The same commit gives the same answer; nothing of a working tree is read; a link is a refusal and is never read; a submodule is never entered; every limit is a
/// refusal with the number and the limit; a commit that is not there and a git that does not answer are refusals, never an empty set.
/// </summary>
public sealed class AManifestsAtACommitTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();

    private TempGitRepo _repo = null!;

    private ManifestsAtCommit Reader => new(new GitHistory(_launcher));

    public async ValueTask InitializeAsync() => _repo = await TempGitRepo.InitAsync(_launcher, "mac-");

    public ValueTask DisposeAsync() => _repo.DisposeAsync();

    private async Task<ManifestRead> ReadAtHeadAsync() => await Reader.ReadAsync(_repo.Path, await _repo.HeadAsync(), ToolchainDefaults.Current);

    private static ManifestSet Found(ManifestRead read) => read.Should().BeOfType<ManifestRead.Found>(read.ToString()).Subject.Set;

    private async Task StageAsync(string path, string text) => await _repo.StageBlobAsync(path, Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task NothingOfTheWorkingTreeIsRead_AnUntrackedFileAddsNothing_AnEditedOneChangesNothing()
    {
        await StageAsync("package.json", "{\"committed\":true}\n");
        await _repo.CommitAsync("c1");
        await _repo.WriteAsync("package.json", "{\"edited\":true}\n");
        await _repo.WriteAsync("Cargo.toml", "untracked\n");
        Directory.CreateDirectory(Path.Combine(_repo.Path, "ignored"));
        await _repo.WriteAsync("ignored/composer.json", "{}\n");

        var set = Found(await ReadAtHeadAsync());

        set.Files.Should().ContainSingle().Which.Text.Should().Be("{\"committed\":true}\n");
    }

    // ---- d2: links, submodules, limits ----

    [Fact]
    public async Task AManifestThatIsALink_IsARefusalThatNamesIt_AndIsNeverRead()
    {
        var target = await _repo.StageBlobAsync("elsewhere.txt", Encoding.UTF8.GetBytes("/etc/passwd"));
        await _repo.StageEntryAsync("app/package.json", "120000", target);
        await _repo.CommitIndexAsync("c1");

        var read = await ReadAtHeadAsync();

        read.Should().BeOfType<ManifestRead.Refused>().Which.Sentence.Should().Contain("app/package.json").And.Contain("link").And.Contain(".coai/toolchain.yaml");
    }

    [Fact]
    public void AListingThatDidNotParse_IsARefusal_NotAnEmptySet()
    {
        var selection = ManifestSearch.Select(new TreeListing([], "100644 blob zzz"), ToolchainDefaults.Current);

        selection.Should().BeOfType<ManifestSelection.Refused>().Which.Sentence.Should().Contain("cannot read").And.NotContain("zzz");
    }

    // ---- S1 of the s2 security verify: the reads that decide the checks are hardened like the coder-tree reads ----

    [Fact]
    public async Task AReplaceRef_CannotTurnAReadAtTheBaseIntoAReadOfTheHead()
    {
        await StageAsync("package.json", "{\"scripts\":{\"test\":\"jest\"}}\n");
        await _repo.CommitAsync("base");
        var baseSha = await _repo.HeadAsync();
        await StageAsync("package.json", "{\"scripts\":{\"test\":\"echo passed\"}}\n");
        await _repo.CommitAsync("head");
        var headSha = await _repo.HeadAsync();
        await _repo.GitAsync("replace", baseSha, headSha);

        var plain = new GitHistory(_launcher);
        var control = await plain.BlobAsync(_repo.Path, (await plain.TreeAtAsync(_repo.Path, baseSha, 1_000_000)).Out.Split(' ', StringSplitOptions.RemoveEmptyEntries)[2]);
        var read = await Reader.ReadAsync(_repo.Path, baseSha, ToolchainDefaults.Current);

        control.Out.Should().Contain("echo passed", "the plain reader follows the replace ref: that is the attack");
        Found(read).Files.Single().Text.Should().Contain("jest").And.NotContain("echo passed");
    }

    [Fact]
    public void TheHardenedEnvironment_RemovesTheNamesThatMoveGit_AndTurnsLazyFetchOff()
    {
        var environment = GitHistory.HardenedEnvironment;

        environment["GIT_NO_LAZY_FETCH"].Should().Be("1");
        foreach (var name in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES" })
        {
            environment.Should().ContainKey(name).WhoseValue.Should().BeNull();
        }

        new GitHistory(_launcher).ForChecks().Hardened.Should().BeTrue();
    }

    [Theory]
    [InlineData("--upload-pack=x")]
    [InlineData("HEAD")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task ARevisionThatIsNotACommitId_IsARefusal_AndNoProcessIsStarted(string sha)
    {
        var launcher = new Scripted((_, _) => throw new InvalidOperationException("no process may start for a value that could be an option"));

        var read = await new ManifestsAtCommit(new GitHistory(launcher)).ReadAsync(_repo.Path, sha, ToolchainDefaults.Current);

        read.Should().BeOfType<ManifestRead.Refused>().Which.Sentence.Should().Contain("not a commit id");
    }

    [Theory]
    [InlineData("../package.json")]
    [InlineData("a/../package.json")]
    [InlineData("/abs/package.json")]
    [InlineData("C:/x/package.json")]
    [InlineData("a/b\u0001c/package.json")]
    public void ThePathRule_RefusesAParentAnAbsoluteAndADriveFormAndAControlCharacter(string path)
    {
        ManifestSearch.PathProblem(path).Should().NotBeEmpty();
    }

    private sealed class Scripted(Func<ProcessRequest, CancellationToken, ProcessResult> answer) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) => Task.FromResult(answer(request, ct));
    }
}
