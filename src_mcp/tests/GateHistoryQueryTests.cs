using System.Globalization;
using System.Text;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The gate's history of one piece of work (S2.3 of the feature-review plan, §4.8): which earlier
/// rounds and consultations are attached to a feature review, which are not, and what is said when
/// the history cannot be read.
/// </summary>
/// <remarks>
/// <para>Real SQLite seeded through the product's own writer (<see cref="RoundsDb"/>), and a real
/// temporary git repository, because every rule here is a claim about one of the two: a squash merge
/// makes an epic's commits unreachable from main, a rebase-merged epic is reviewed before the base
/// commit's committer time, and a fake of either would assert what we believe about git rather than
/// what git does.</para>
/// <para><b>T0 is read back from git</b>, never assumed: the base commit is made during the test, and
/// every round is seeded at an offset from the committer time git reports for it.</para>
/// </remarks>
public sealed class GateHistoryQueryTests : IAsyncLifetime
{
    private const string EpicBranch = "feat/e1";
    private const string FeatureSession = "d:/repo#:feature#feature:todo/plan_widget.md";

    private const string PlanText = """
        # PLAN — the widget grows a handle, and the handle turns

        > Status: **plan only, nothing implemented yet, 2026-09-26.**

        ## 1. The goal
        """;

    private readonly IProcessLauncher _launcher = new ProcessLauncher();
    private readonly string _dataDir = Path.Combine(TempDir.Root, "coai-history-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;
    private TempGitRepo _repo = null!;
    private string _base = string.Empty;
    private DateTime _t0;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-history-git-");
        await _repo.WriteAsync("a.txt", "base\n");
        await _repo.CommitAsync("base");
        _base = await _repo.HeadAsync();
        var at = await _repo.RunAsync("log", "-1", "--format=%ct", _base);
        _t0 = DateTimeOffset.FromUnixTimeSeconds(long.Parse(at.StdOut.Trim(), CultureInfo.InvariantCulture)).UtcDateTime;
    }

    public async ValueTask DisposeAsync()
    {
        await _repo.DisposeAsync();
        try
        {
            Directory.Delete(_dataDir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DirectoryNotFoundException) { }
    }

    [Fact]
    public async Task ARoundOfAnotherRepository_NeverBelongs()
    {
        var head = await CommitOnMainAsync("work");
        SeedRound("elsewhere#feat/e1", EpicBranch, "CodeReview", 1, _t0.AddMinutes(1), Unreachable('8'),
            ("Elsewhere", "another repository"), repoPath: "D:/somewhere/else");
        // The same repository written the other way round — back-slashed, upper-cased, a trailing
        // separator — is still this repository, as the session key already decides.
        SeedRound("here#feat/e1", EpicBranch, "CodeReview", 1, _t0.AddMinutes(2), Unreachable('9'),
            ("Here", "this repository"), repoPath: _repo.Path.Replace('/', '\\').ToUpperInvariant() + "\\");

        var (history, _) = await HistoryAsync(head, [EpicBranch]);

        history.Rounds.Should().ContainSingle().Which.SessionId.Should().Be("here#feat/e1");
        history.NotAttached.Should().Be(0, "a round of another repository is not a round of this one at all");
    }

    /// <summary>
    /// Issue #1295: a feature named by its pull requests is not told what was argued about another feature of the same release, though both stand in
    /// <c>base..head</c>.
    /// </summary>
    [Fact]
    public async Task ARoundOfAnotherPullRequestInTheSameRange_IsNotAttached_WhenTheFeatureNamesItsCommits()
    {
        var mine = await CommitOnMainAsync("this feature");
        var foreign = await CommitOnMainAsync("another feature of the same release");
        SeedRound("mine#x", "feat/mine", "CodeReview", 1, _t0.AddMinutes(1), mine, ("Mine", "about this feature"));
        SeedRound("foreign#y", "feat/foreign", "CodeReview", 1, _t0.AddMinutes(2), foreign, ("Foreign", "about the other feature"));
        SeedRound("mine#branch", "feat/mine", "CodeReview", 1, _t0.AddMinutes(-9), Unreachable('5'), ("Before the merge", "on the branch, before it landed"));
        SeedRound("used#again", "feat/mine", "CodeReview", 1, _t0.AddDays(2), Unreachable('6'), ("Foreign again", "about the other feature, on a branch of the same name"));
        SeedRound("like#plan", "feat/foreign", "PlanReview", 1, _t0.AddMinutes(-8), Unreachable('7'),
            "PLAN — the widget grows a handle, and the handle turns", "# PLAN — the widget grows a handle, and the handle turns blue", ("Foreign plan", "about the other feature's plan"));

        SeedRound("whole#title", "feat/foreign", "PlanReview", 1, _t0.AddMinutes(-7), Unreachable('8'), "PLAN — the widget", "# " + LongHeading, ("Long title", "on the plan of this feature, whose title is long"));
        SeedRound("early#again", "feat/early", "CodeReview", 1, _t0.AddMinutes(8), Unreachable('9'), ("Early again", "about the other feature, on a branch used again between two parts"));
        SeedRound("early#mine", "feat/early", "CodeReview", 1, _t0.AddMinutes(-6), Unreachable('a'), ("Early", "about this feature's first part"));

        var history = await GateHistoryQuery.ReadAsync(Ask(foreign, ["feat/mine"]) with { Commits = [mine] }, _launcher);
        var two = await GateHistoryQuery.ReadAsync(
            Ask(foreign, ["feat/early", "feat/mine"]) with { Commits = [foreign, mine], Landed = [("feat/mine", foreign), ("feat/early", _base)], PlanText = "# " + LongHeading }, _launcher);
        var endless = await GateHistoryQuery.ReadAsync(Ask(foreign, ["feat/mine"]) with { Commits = [Unreachable('b'), mine] }, _launcher);
        var root = await GateHistoryQuery.ReadAsync(Ask(foreign, []) with { BaseSha = string.Empty, Commits = [mine, _base] }, _launcher);

        history.Rounds.Select(r => r.SessionId).Should().BeEquivalentTo(["mine#x", "mine#branch"]);
        two.Rounds.Select(r => r.SessionId).Should().Contain(["early#mine", "whole#title"]).And.NotContain("early#again", "its own pull request had landed");
        endless.Unavailable.Should().NotBeEmpty("without the end of the work, later rounds of other work would pass for its own");
        root.Unavailable.Should().BeEmpty("a feature that begins with the repository has a history too");
        GateHistoryText.Render(history).Should().NotContain("about the other feature");
    }

    // ----------------------------------------------------------------------------------------------

    /// <summary>Longer than what was once read of a plan.</summary>
    private static readonly string LongHeading = "PLAN — " + string.Concat(Enumerable.Repeat("the widget grows a handle ", 18)).Trim();

    private async Task<string> CommitOnMainAsync(string message)
    {
        await _repo.WriteAsync("a.txt", message + "\n");
        await _repo.CommitAsync(message);

        return await _repo.HeadAsync();
    }

    private GateHistoryAsk Ask(string head, IReadOnlyList<string> epics) =>
        new(_dataDir, _repo.Path, _base, head, epics, PlanText, FeatureSession);

    private async Task<(GateHistory History, string Text)> HistoryAsync(string head, IReadOnlyList<string> epics)
    {
        var history = await GateHistoryQuery.ReadAsync(Ask(head, epics), _launcher);

        return (history, GateHistoryText.Render(history));
    }

    /// <summary>A full commit id no ref in the test repository reaches.</summary>
    private static string Unreachable(char digit) => new(digit, 40);

    private static string Words(int n) =>
        string.Join(' ', n.ToString(CultureInfo.InvariantCulture).Select(d => "w" + d + "q" + n));

    private void SeedRound(
        string sessionId, string branch, string stage, int number, DateTime started, string headSha,
        params (string Title, string Reason)[] rejected) =>
        Seed(sessionId, branch, stage, number, started, headSha, "SCOPE — something", "SCOPE — something", rejected, _repo.Path);

    private void SeedRound(
        string sessionId, string branch, string stage, int number, DateTime started, string headSha,
        (string Title, string Reason) rejected, string repoPath) =>
        Seed(sessionId, branch, stage, number, started, headSha, "SCOPE", "SCOPE", [rejected], repoPath);

    private void SeedRound(
        string sessionId, string branch, string stage, int number, DateTime started, string headSha,
        string subject, string planText, params (string Title, string Reason)[] rejected) =>
        Seed(sessionId, branch, stage, number, started, headSha, subject, planText, rejected, _repo.Path);

    private void Seed(
        string sessionId, string branch, string stage, int number, DateTime started, string headSha,
        string subject, string planText, (string Title, string Reason)[] rejected, string repoPath)
    {
        var state = new SessionState(sessionId, repoPath, branch, new PanelConfig());
        Finding[] findings = [.. rejected.Select((r, i) =>
            new Finding(Severity.Major, Category.Reliability, "src/Handle.cs", 10 + (i * 20), r.Title, r.Title + " — why", "fix it", ["codex"]))];
        var round = new RoundRecord(stage, number, "revise", findings.Length, "3 reviewers answered", started.AddMinutes(2))
        {
            StartedUtc = started,
            Subject = subject,
        };
        using var db = RoundsDb.Open(_dataDir, _log)!;
        db.RecordRound(state, round, findings, new RoundContext(PlanText: planText, HeadSha: headSha));
        db.RecordDecisions(sessionId, stage, number, [.. findings.Select((_, i) => Decisions.Reject(findings, i, rejected[i].Reason))]);
    }
}
