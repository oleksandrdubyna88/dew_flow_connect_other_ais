using System.Text.Json;
using CoaiMcp.Api;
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
/// S3.6 and S3.7 of the "feature review" plan on the server's side: a vault key is a vendor the panel can
/// offer by NAME, a row may read a key filed under another name, and an <c>api</c> turn is priced from
/// the rates its row carried — at the cached rate for cached tokens, at the tier past the threshold, and
/// "no price set" rather than $0 when the row has none.
/// </summary>
/// <remarks>
/// The rates in the fixtures are the ones measured on 2026-09-26 for our routes: <c>xai/grok-4.7</c>
/// 2.00 / 0.50 / 6.00 per million with every rate doubled from 200K prompt tokens, and
/// <c>dashscope/qwen3.8-max</c> 2.00 / 0.25 / 6.00.
/// </remarks>
public sealed class AnApiReviewerIsPricedAndKeyedTests : IDisposable
{
    private const string Key = "sk-priced-0123456789abcdefghijklmnopqrstuv";

    private static readonly TokenPrice Grok = new(new TokenRates(2.00, 0.50, 6.00), 200_000, new TokenRates(4.00, 1.00, 12.00));

    private readonly ApiEndpointStub _stub = ApiEndpointStub.Start();
    private readonly string _dir = TempDir.For("coai-api-priced-").Path;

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

    // ---------- the turn, through the real shim ----------

    [Fact]
    public async Task An_api_turn_with_tokens_and_a_priced_row_writes_a_cost_to_the_ledger()
    {
        _stub.Answers = _ => new ApiEndpointStub.Answer(200, ApiEndpointStub.Completion("{\"findings\":[]}", 100_000, 10_000, cachedTokens: 60_000));

        var (result, invocation) = await RunShimAsync(Grok);
        var usage = new ApiRuntime("grok", _stub.Endpoint).ReadUsage(invocation, result);
        new UsageLedger(_dir).Record(invocation, new ReviewerOutcome.Ok(new NormalisedReview([], []), false, usage),
            "grok-4.7", "FeatureReview", TimeSpan.FromSeconds(4));

        result.ExitCode.Should().Be(0, $"stderr said: {result.StdErr}; {_stub.Journal()}");
        usage.CostUsd.Should().BeApproximately(0.17, 1e-9);
        usage.NoPriceSet.Should().BeFalse();
        var line = LedgerLine();
        line.GetProperty("costUsd").GetDouble().Should().BeApproximately(0.17, 1e-9);
        line.GetProperty("costNote").GetString().Should().BeEmpty();
        result.StdOut.Should().NotContain(Key);
        result.StdOut.Should().NotContain("costUsd", "the shim reports raw tokens; the money is worked out in the parent (#23)");
    }

    // ---------- the vault's names, and never its values ----------

    [Fact]
    public async Task Providers_reports_the_vaults_key_names_and_never_a_value()
    {
        var service = Service(new VaultKeys(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["qwen"] = Key, ["grok"] = "sk-other-0123456789abcdefghijkl" },
            string.Empty));

        var answer = await service.ProvidersAsync(TestContext.Current.CancellationToken);

        answer.Should().NotContain(Key).And.NotContain("sk-other");
        var names = JsonDocument.Parse(answer).RootElement.GetProperty("vaultKeyNames").EnumerateArray().Select(e => e.GetString());
        names.Should().Equal("grok", "qwen");
    }

    [Fact]
    public void A_round_hands_the_second_row_the_key_it_names_and_its_price()
    {
        var service = Service(new VaultKeys(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["qwen"] = Key }, string.Empty),
            ",\"price\":{\"in\":2,\"cached\":0.25,\"out\":6}");
        var scratch = TempDir.For("coai-api-roster-").Path;

        var work = service.Roster.BuildWork(
            [RoleCatalog.ArchitectureRole], scratch, "ctx", round: 1, stage: Stage.CodeReview, readsCheckout: true, codexTiers: CodexTiers.None).Reviewers;

        var reviewer = work.Should().ContainSingle().Subject.Invocation;
        reviewer.Request.Environment[ApiRuntime.KeyVariable].Should().Be(Key, "the row 'qwen-2' reads the key filed under 'qwen'");
        reviewer.Price.Should().Be(new TokenPrice(new TokenRates(2, 0.25, 6), 0, TokenRates.None), "the row's price rides on the invocation, for the parent to price the turn with");
        reviewer.Request.Arguments.Should().NotContain(a => a.StartsWith("--price-"));
    }

    private PanelService Service(VaultKeys keys, string rowTail = "") =>
        new(
            new PanelSettings
            {
                Providers = PanelSettings.ParseVendors(
                    "[{\"id\":\"qwen-2\",\"runtime\":\"api\",\"model\":\"qwen3.8-max\",\"baseUrl\":\"https://token-plan.example/v1\",\"key\":\"qwen\"" + rowTail + "}]"),
                Rounds = PanelConfig.Uniform(3, 2),
                DataDir = _dir,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
            },
            keys,
            default,
            new RecordingLauncher(stdOut: string.Empty),
            Logger.None,
            Noticing.None);

    private ReviewerInvocation Build(TokenPrice price)
    {
        var schema = Path.Combine(_dir, "schema.json");
        File.WriteAllText(schema, FindingSchema.Json);

        return new ApiRuntime("grok", _stub.Endpoint).Build(
            RoleCatalog.ArchitectureRole, "review this", _dir, schema, _dir,
            new ReviewerSettings("grok") { Model = "grok-4.7", ApiKey = Key, Price = price, Timeout = TimeSpan.FromMinutes(2) });
    }

    /// <summary>The adapter's argv and environment, run as the REAL binary — the wiring is what is under test.</summary>
    private async Task<(ProcessResult Result, ReviewerInvocation Invocation)> RunShimAsync(TokenPrice price)
    {
        var invocation = Build(price);
        var request = new ProcessRequest(
            ServerBinary.Path,
            [.. invocation.Request.Arguments.SkipWhile(a => a != "--ask-api")],
            _dir)
        {
            Environment = invocation.Request.Environment,
            Timeout = TimeSpan.FromMinutes(2),
        };

        return (await new ProcessLauncher().RunAsync(request, TestContext.Current.CancellationToken), invocation);
    }

    private JsonElement LedgerLine()
    {
        var lines = File.ReadAllLines(Path.Combine(_dir, "usage.jsonl"));

        return JsonDocument.Parse(lines.Should().ContainSingle().Subject).RootElement;
    }
}
