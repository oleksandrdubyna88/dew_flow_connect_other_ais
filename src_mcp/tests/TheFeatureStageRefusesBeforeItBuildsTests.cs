using System.Text.Json;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every refusal <c>review_feature</c> gives before it builds anything — each its own sentence, each
/// naming what to pass instead — on a real repository, through the public service entry (plan §4.5).
/// </summary>
/// <remarks>
/// No reviewer is configured to launch: a refusal starts none, and a test that needed one to fail would
/// be testing the wrong layer. The one positive (<see cref="AGoodCall_IsNotRefused"/>) is the check that
/// the fixture passes every guard, so the refusals below are refusals of the thing each one names.
/// </remarks>
public sealed class TheFeatureStageRefusesBeforeItBuildsTests : IAsyncLifetime
{
    private const string PlanPath = "todo/PLAN_x.md";

    private const string Epics = """
        [{"title": "One", "summary": "The first epic."}, {"title": "Two", "summary": "The second epic."},
         {"title": "Three", "summary": "The third epic."}]
        """;

    private const string Lessons = """
        {"pitfalls": ["The parser read a trailing comma as an empty entry until epic 2 fixed the tokenizer."],
         "blockers": ["none — nothing blocked; the one open question was the flag name and it was settled in review."],
         "findings": ["Epic 3 relies on the tokenizer fix from epic 2; a reviewer of the whole should check the seam."]}
        """;

    private readonly ProcessLauncher _launcher = new();
    private string _repo = string.Empty;
    private string _data = string.Empty;
    private string _base = string.Empty;
    private string _head = string.Empty;
    private string _links = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-feature-refusals-").Path;
        _data = TempDir.For("coai-feature-refusals-data-").Path;
        await Git("init", "-b", "main");
        Write(PlanPath, "# PLAN — x\n\nThree epics.\n");
        Write("src/A.cs", "public sealed class A { }\n");
        await Commit("base");
        _base = await Rev("HEAD");
        Write("src/A.cs", "public sealed class A { public int B() => 1; }\n");
        await Commit("head");
        _head = await Rev("HEAD");
    }

    public ValueTask DisposeAsync()
    {
        // The link first, and never recursively, so no delete walks through it into the repository.
        if (_links.Length > 0)
        {
            DirectoryLink.Remove(Path.Combine(_links, "repo"));
        }

        foreach (var dir in ((string[])[_repo, _data, _links]).Where(d => d.Length > 0))
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        return ValueTask.CompletedTask;
    }

    private void Write(string path, string text)
    {
        var full = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private async Task Commit(string message)
    {
        await Git("add", "-A");
        await Git("commit", "-m", message);
    }

    private async Task Git(params string[] args) => await Run(args);

    /// <summary>The repository, reached through a directory link made for this test.</summary>
    private async Task<string> LinkedRepoAsync()
    {
        _links = TempDir.For("coai-feature-refusals-link-").Path;
        var linked = Path.Combine(_links, "repo");
        await DirectoryLink.MakeAsync(_launcher, linked, _repo);

        return linked;
    }

    private async Task<string> Rev(string rev) => (await Run("rev-parse", rev)).Trim();

    private async Task<string> Run(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut;
    }

    /// <summary>No vendor is ticked for features, so a call that passes every guard is a recorded skip, and nothing launches.</summary>
    private PanelService Service() =>
        new(
            new PanelSettings { Providers = [new("codex") { ExecutablePath = "no-such-cli" }], DataDir = _data },
            VaultKeys.None("no vault in tests"),
            default,
            _launcher,
            Logger.None, Noticing.None);

    private async Task<string> Refusal(
        string planPath = PlanPath, string baseRef = "", string epics = Epics, string lessons = Lessons, string repo = "")
    {
        var answer = JsonDocument.Parse(await Service().ReviewFeatureAsync(
            repo.Length > 0 ? repo : _repo, planPath, baseRef.Length > 0 ? baseRef : _base, epics, lessons)).RootElement;
        answer.TryGetProperty("error", out var error).Should().BeTrue($"a refusal was expected: {answer}");

        return error.GetString()!;
    }

    [Fact]
    public async Task APlanOutsideTheRepository_IsRefused()
    {
        var outside = Path.Combine(TempDir.Root, $"coai-not-in-repo-{Guid.NewGuid():N}.md");
        await File.WriteAllTextAsync(outside, "# PLAN — elsewhere\n");
        try
        {
            (await Refusal(planPath: outside)).Should().Contain("is not inside").And.Contain("identity");
        }
        finally
        {
            File.Delete(outside);
        }
    }

    /// <summary>D15 reaches the plan too: a file named like a credential is refused by its NAME, before it is read — even when it exists and reads like a plan.</summary>
    [Fact]
    public async Task APlanNamedLikeACredentialFile_IsRefused_ByItsNameAlone()
    {
        Write(".env.production", "# PLAN — the deploy\n\nThree epics.\nDB_PASSWORD=hunter2\n");

        (await Refusal(planPath: ".env.production")).Should().Contain("looks like a credential file").And.Contain(".env*");
    }

    /// <summary>
    /// A <c>head</c> the checkout does not hold is refused naming BOTH commits (§9.30): the head reviewed is
    /// the checkout's HEAD, so a caller naming another commit is on the wrong checkout, and a clean review of
    /// the tree it happens to be on is the one answer it must not get.
    /// </summary>
    [Fact]
    public async Task AHeadOtherThanTheCheckoutsHead_IsRefused_NamingBothCommits() =>
        (await HeadRefusal(_base)).Should().Contain(_base, "the commit the caller named")
            .And.Contain(_head, "the commit the checkout holds, which is what would have been reviewed")
            .And.Contain("check out");

    private async Task<string> HeadRefusal(string head, string epics = Epics)
    {
        var answer = JsonDocument.Parse(await Service().ReviewFeatureAsync(_repo, PlanPath, _base, epics, Lessons, head: head)).RootElement;
        answer.TryGetProperty("error", out var error).Should().BeTrue($"a head of '{head}' must be refused: {answer}");

        return error.GetString()!;
    }

    /// <summary>
    /// A repository reached through a directory link IS its own top level — git answers the real path, the
    /// caller holds the linked one, and they are one directory.
    /// </summary>
    /// <remarks>
    /// Every macOS temp directory is this shape (<c>/var</c> is a link to <c>/private/var</c>), so the
    /// comparison that only normalised spelling refused every repository there: "'/var/folders/…' is
    /// inside a repository whose top level is '/private/var/folders/…'" — 23 tests on the macOS job. The
    /// link is made here, so it fails on every platform, not only on the one runner that showed it.
    /// </remarks>
    [Fact]
    public async Task ARepositoryReachedThroughALink_IsItsOwnTopLevel()
    {
        var linked = await LinkedRepoAsync();

        var answer = JsonDocument.Parse(await Service().ReviewFeatureAsync(linked, PlanPath, _base, Epics, Lessons)).RootElement;

        answer.TryGetProperty("error", out var error).Should().BeFalse($"a link to the top level is the top level: {error}");
        answer.GetProperty("verdict").GetString().Should().Be("skipped", "nobody is ticked — the D1 skip, not a refusal");
    }

    /// <summary>A review with one round run — which read <see cref="_head"/> — admitted to its second on <paramref name="ground"/>.</summary>
    private PersistedSession OpenOn(SecondRoundGround ground) =>
        new(
            new SessionState("s1", _repo, SessionKey.FeatureBranch, new PanelConfig()) { Feature = PlanPath, Stage = Stage.FeatureReview, RoundsRunThisStage = 1, SecondRound = ground },
            [new RoundRecord(nameof(Stage.FeatureReview), 1, "revise", 0, "0 of 1", DateTime.UtcNow) { Sha = _head }])
        {
            FeatureBase = _base,
        };

    /// <summary>
    /// D23's retry and the person's request read the SAME head by design: a reviewer that failed is asked
    /// the question it never answered, and a person who wants a second look wants it at what is there.
    /// </summary>
    [Theory]
    [InlineData(SecondRoundGround.ReviewerFailure, true)]
    [InlineData(SecondRoundGround.ReviewerFailure, false)]
    [InlineData(SecondRoundGround.PersonAsked, true)]
    [InlineData(SecondRoundGround.PersonAsked, false)]
    public void AnUnmovedHead_IsNotRefused_ForARetryOrThePersonsRequest_WithOrWithoutAgain(SecondRoundGround ground, bool again) =>
        FeatureStage.WhyNotThisRound(OpenOn(ground), _head, _base, again).Should().BeEmpty($"a {ground} second round needs no new head");

    /// <summary>
    /// A blocking finding's second round is the one that reads a FIX, so the head must have moved for it —
    /// whether or not the caller passes <c>again</c>. Until 2026-09-26 only <c>again: true</c> was held to
    /// D14 here, so a plain <c>review_feature</c> after a blocking round 1 ran round 2 over the very head
    /// round 1 had read, with no fix in it (found by epic 3's code round).
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABlockingSecondRound_OverTheUnmovedHead_IsRefused_WithOrWithoutAgain(bool again) =>
        FeatureStage.WhyNotThisRound(OpenOn(SecondRoundGround.BlockingFinding), _head, _base, again)
            .Should().Contain("the head has not moved", $"round 2 reads the fix, and again: {again} does not change what it would read");
}
