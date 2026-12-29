using System.Text.Json;
using Xunit;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;

namespace CoaiMcp.Tests;

/// <summary>
/// **Every** class that launches the fake CLI belongs here, not only the ones that set
/// `FAKECLI_*`.
/// </summary>
/// <remarks>
/// Environment variables are process-wide, and xUnit runs collections in parallel: a class that
/// merely launches the fake with argv verbs would find `FAKECLI_MODE=vendor` set underneath it by
/// a class running beside it, take the vendor branch, and answer something the caller never asked
/// for. It failed exactly that way on a CI runner —
/// `FullLoop_FlawedPlan_RevisesToTheGate_ThenCodeRounds_ThenDone` got an error answer where a
/// verdict belonged — and passed locally every time, because the interleaving needs the timing.
/// </remarks>
[CollectionDefinition("fakecli-env", DisableParallelization = true)]
public sealed class FakeCliEnvCollection;

/// <summary>
/// The whole orchestrator against real git and the vendor-mode fake CLI: this is the epic-04 DoD
/// line — the full loop, from a plain caller, with no vendor anywhere near CI.
/// </summary>
[Collection("fakecli-env")]
public sealed class PanelServiceTests : IAsyncLifetime
{
    private const string Scope = CodeRoundHarness.Scope;

    private const string CleanReview = CodeRoundHarness.CleanReview;

    private const string OneMajor = CodeRoundHarness.OneMajor;

    private readonly CodeRoundHarness _h = new();

    public ValueTask InitializeAsync() => _h.InitializeAsync();

    public ValueTask DisposeAsync() => _h.DisposeAsync();

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public async Task Open_IsIdempotentPerRepoAndBranch()
    {
        var service = _h.Service();
        var first = Parse(await service.OpenAsync(_h.Repo, "feature"));
        var second = Parse(await service.OpenAsync(_h.Repo, "feature"));

        second.GetProperty("sessionId").GetString().Should().Be(first.GetProperty("sessionId").GetString());
    }

    [Fact]
    public async Task ReviewCode_BeforePlanProceed_Refuses()
    {
        var service = _h.Service();
        await service.OpenAsync(_h.Repo, "feature");

        var answer = Parse(await service.ReviewCodeAsync(_h.Repo, "feature", "main", Scope));

        answer.GetProperty("error").GetString().Should().Contain("plan gate comes first");
    }

    [Fact]
    public async Task FullLoop_PlanProceeds_CodePasses_SessionDone()
    {
        var service = _h.Service();
        await service.OpenAsync(_h.Repo, "feature");

        Parse(await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan")))
            .GetProperty("verdict").GetString().Should().Be("proceed");
        Parse(await service.ResolveAsync(_h.Repo, "feature", "[]"))
            .GetProperty("instruction").GetString().Should().Contain("review_code");

        Parse(await service.ReviewCodeAsync(_h.Repo, "feature", "main", Scope))
            .GetProperty("verdict").GetString().Should().Be("proceed");
        Parse(await service.ResolveAsync(_h.Repo, "feature", "[]"))
            .GetProperty("stage").GetString().Should().Be("Done");
    }

    [Fact]
    public async Task Resolve_RejectionWithoutAReason_RefusesTheWholeCall()
    {
        CodeRoundHarness.SetAnswer(OneMajor);
        var service = _h.Service(threshold: 0);
        await service.OpenAsync(_h.Repo, "feature");
        await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));

        var answer = Parse(await service.ResolveAsync(_h.Repo, "feature", """[{"finding": 0, "action": "reject"}]"""));

        answer.GetProperty("error").GetString().Should().Contain("without a reason");
    }

    [Fact]
    public async Task RejectedWithReason_DoesNotGate_TheNextRound()
    {
        CodeRoundHarness.SetAnswer(OneMajor);
        var service = _h.Service(threshold: 0);
        await service.OpenAsync(_h.Repo, "feature");
        await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));
        await service.ResolveAsync(_h.Repo, "feature",
            """[{"finding": 0, "action": "reject", "reason": "constant time is not required for this token"}]""");

        // The reviewers repeat the same remark with the same argument next round.
        var answer = Parse(await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan v2")));

        answer.GetProperty("verdict").GetString().Should().Be("proceed", "a standing rejection does not count");
        answer.GetProperty("discounted").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Status_SurvivesAServerRestart()
    {
        var service = _h.Service();
        await service.OpenAsync(_h.Repo, "feature");
        await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));
        await service.ResolveAsync(_h.Repo, "feature", "[]");

        var reborn = _h.Service(); // a fresh instance over the same data dir IS the restart
        var status = Parse(await reborn.StatusAsync(_h.Repo, "feature"));

        status.GetProperty("stage").GetString().Should().Be("CodeReview");
        status.GetProperty("rounds").GetArrayLength().Should().Be(1);
        status.GetProperty("rounds")[0].GetProperty("verdict").GetString().Should().Be("proceed");
    }

    [Fact]
    public async Task TheRepairLaunch_IsGivenNoWorkspace_BecauseItIsAskingForAnAnswer()
    {
        // A repair says "your last answer was not the schema's JSON, send the JSON". Handing it
        // the checkout again invites the same exploration that produced the empty answer — the
        // plan stage learned this at ten minutes a round, and antigravity failed intermittently on
        // the code stage until the repair stopped carrying a workspace.
        var repairs = await RepairLaunchesOfACodeRoundAsync();

        repairs.Should().NotBeEmpty("the first answers were not the schema's JSON, so every reviewer was repaired — a test that saw no repair saw nothing");
        repairs.Should().OnlyContain(repair => Path.GetFileName(repair.WorkingDirectory).StartsWith("coai-repair-", StringComparison.Ordinal),
            "the repair launch runs in a directory of its own, never in the checkout it was refused");
        repairs.Should().OnlyContain(repair => repair.EntriesAtLaunch.Count == 0,
            "an empty directory is what makes an agentic CLI answer instead of explore");
    }

    /// <summary>
    /// A code round whose first answers are not the schema's JSON, so each reviewer is launched a second time with the repair prompt;
    /// the answers to the repair are clean. Returns the repair launches, each with its folder's entries read BEFORE it started.
    /// </summary>
    private async Task<IReadOnlyList<CodeRoundHarness.RepairLaunch>> RepairLaunchesOfACodeRoundAsync(string workspace = "worktree")
    {
        var round = await _h.RepairedCodeRoundAsync(workspace);
        round.Reviews.Should().Contain(review => review.EntriesAtLaunch.Count > 0, "in worktree mode the review launched in the checkout, so the repair folder being empty is a choice and not an accident");

        return round.Repairs;
    }

    [Fact]
    public async Task CodeStage_FansOutThreeRolesPerProvider_WithThreeDistinctPrompts()
    {
        using var record = TempDir.For("coai-record-");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            var service = _h.Service();
            await service.OpenAsync(_h.Repo, "feature");
            await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));
            await service.ResolveAsync(_h.Repo, "feature", "[]");
            Directory.GetFiles(record).Should().HaveCount(2, "the plan stage is one reviewer per provider");
            foreach (var file in Directory.GetFiles(record))
            {
                File.Delete(file);
            }

            await service.ReviewCodeAsync(_h.Repo, "feature", "main", Scope);

            var argvs = Directory.GetFiles(record, "*.argv")
                .Select(f => LaunchRecords.Read(f).Split('\0'))
                .ToList();
            argvs.Should().HaveCount(6, "two providers x three roles — dealing is opt-in and off here");
            // Both vendors take the prompt on STDIN, which the fake records as the last field.
            var prompts = argvs.Select(a => a[^1]).Distinct().ToList();
            prompts.Should().HaveCount(3, "three roles, three distinct prompts — each vendor gets the same three");
            prompts.Should().Contain(p => p.Contains("# Architecture reviewer"));
            prompts.Should().Contain(p => p.Contains("SECURITY AND RELIABILITY"));
            prompts.Should().Contain(p => p.Contains("CODE ONLY: no browser"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
        }
    }

    [Fact]
    public async Task ThePlanStage_GivesReviewersNoCheckout_ToExplore()
    {
        // A ten-minute plan round was an agentic CLI reading the repository it had been handed.
        // The role is to judge the DOCUMENT; only the code stage needs a tree.
        using var record = TempDir.For("coai-cwd-");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            var service = _h.Service();
            await service.OpenAsync(_h.Repo, "feature");
            await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));

            var worktrees = Path.Combine(_h.Data, "worktrees");
            var created = Directory.Exists(worktrees) ? Directory.GetDirectories(worktrees) : [];
            created.Should().BeEmpty("the plan stage checks out nothing at all");

            var pointedAt = Directory.GetFiles(record, "*.argv")
                .Select(f => LaunchRecords.Read(f).Split('\0'))
                .Select(a => Array.IndexOf(a, "-C") is var i and >= 0 ? a[i + 1] : string.Empty)
                .Where(d => d.Length > 0)
                .ToList();
            pointedAt.Should().OnlyContain(d => !d.Contains("coai-wt-"), "and points nobody at one");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
        }
    }

    [Fact]
    public async Task ThePlanStage_IsToldItHasNoCheckout_NotMerelyGivenNone()
    {
        // The other half of the test above, and the one the prompts got wrong for months: taking the
        // checkout away is not the same as SAYING so. A plan reviewer stood in an empty scratch
        // directory while its prompt claimed a read-only checkout was under it — and an agentic CLI
        // that believes that goes looking, is refused the permission headlessly, and answers nothing.
        using var record = TempDir.For("coai-plan-said-");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", record);
        try
        {
            var service = _h.Service();
            await service.OpenAsync(_h.Repo, "feature");
            await service.ReviewPlanAsync(_h.Repo, "feature", Declared.Plan("the plan"));

            var prompts = Directory.GetFiles(record, "*.argv")
                .Select(f => LaunchRecords.Read(f).Split('\0')[^1])
                .ToList();

            prompts.Should().NotBeEmpty("the round has to have launched something to have said anything");
            prompts.Should().OnlyContain(p => p.Contains("no tool you can call"));
            prompts.Should().OnlyContain(p => !p.Contains("READ-ONLY checkout"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", null);
        }
    }
}
