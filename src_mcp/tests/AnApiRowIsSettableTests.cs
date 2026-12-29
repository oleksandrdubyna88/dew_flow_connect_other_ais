using System.Text.Json;
using CoaiMcp.Api;
using CoaiMcp.Core.Api;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The operator's per-model settings on the server's side (2026-09-27): an <c>api</c> row may set an
/// effort, a thinking switch and a whole-review limit over its module's calibrated defaults; the module
/// validates them before a launch; and <c>providers</c> reports the module's capabilities and the row's
/// effective settings so the panel can render a dropdown from the module and a "reset to calibrated
/// default" — names and values only, never a key.
/// </summary>
public sealed class AnApiRowIsSettableTests : IDisposable
{
    private const string Key = "sk-settable-0123456789abcdefghijklmnopqrstuv";

    private readonly ApiEndpointStub _stub = ApiEndpointStub.Start();
    private readonly string _dir = TempDir.For("coai-api-row-").Path;

    public void Dispose()
    {
        _stub.Dispose();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // ---------- the roster launches with the row's settings, and refuses what the module refuses ----------

    [Fact]
    public void A_feature_reviewer_runs_with_the_rows_effort_and_its_own_review_limit()
    {
        var reviewer = FeatureReviewer(Service(",\"effort\":\"low\",\"reviewMinutes\":12"));

        reviewer.Invocation.Request.Arguments.Should().ContainInOrder("--reasoning-effort", "low");
        reviewer.Invocation.Effort.Should().Be("low");
        reviewer.ConversationCap.Should().Be(TimeSpan.FromMinutes(12), "the row's own whole-review limit");
        reviewer.Invocation.Request.Arguments.Should().NotContain("--thinking", "thinking stays on unless a row turned it off");
    }

    // ---------- helpers ----------

    private const string QwenRow =
        "{\"id\":\"qwen-2\",\"runtime\":\"api\",\"model\":\"qwen3.8-max\",\"baseUrl\":\"https://api.example/v1\",\"dialect\":\"dashscope\",\"key\":\"qwen\",\"feature\":true{TAIL}}";

    private static string Row(string tail, string row = QwenRow) => "[" + row.Replace("{TAIL}", tail) + "]";

    private PanelService Service(string rowTail, ApiOverrides? overrides = null, string row = QwenRow) =>
        new(
            new PanelSettings
            {
                Providers = PanelSettings.ParseVendors(Row(rowTail, row)),
                Rounds = PanelConfig.Uniform(3, 2),
                DataDir = _dir,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
                ApiOverrides = overrides ?? ApiOverrides.None,
            },
            new VaultKeys(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["qwen"] = Key, ["grok"] = Key }, string.Empty),
            default,
            new RecordingLauncher(stdOut: string.Empty),
            Logger.None,
            Noticing.None);

    private static ReviewerWork FeatureReviewer(PanelService service) => Work(service).Reviewers.Single();

    private static RoundWork Work(PanelService service) =>
        service.Roster.BuildWork(
            [RoleCatalog.FeatureRole], TempDir.For("coai-api-row-work-").Path, "ctx",
            round: 1, stage: Stage.FeatureReview, readsCheckout: false, codexTiers: CodexTiers.None);
}
