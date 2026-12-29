using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A call that ENDS before the vendor returns its usage — killed on the reviewer's deadline, cancelled
/// with the round, or an <c>api</c> call whose connection dropped — records its usage as UNKNOWN, never
/// as zero tokens or $0 (the plan round's accepted finding on the API-vendor calibration branch).
/// </summary>
/// <remarks>
/// <para>Why it matters: the request may well have been read and billed — a hosted reasoning model
/// killed at minute nineteen has spent nineteen minutes of tokens — and a ledger line that reads
/// <c>"tokensIn":0</c> with no cost, beside a row that HAS a price, is priced by every reader at $0.
/// The unknown is carried the way an unpriced metered run already is: a flag on <see cref="Usage"/>,
/// words on the ledger line and the round record, and a sentence in the audit.</para>
/// <para>And the other direction, which is what keeps the marker worth reading: a request that was
/// never SENT — refused by the shim before any socket opened — consumed nothing, and says nothing.</para>
/// </remarks>
public sealed class AUsageTheVendorNeverReportedIsUnknownTests : IDisposable
{
    private const string Key = "sk-unknown-0123456789abcdefghijklmnopqrstuv";

    private static readonly TokenPrice Grok = new(new TokenRates(2.00, 0.50, 6.00), 0, TokenRates.None);

    private readonly ApiEndpointStub _stub = ApiEndpointStub.Start();
    private readonly string _dir = TempDir.For("coai-usage-unknown-").Path;

    /// <summary>Holds the stub's answer past the shim's deadline; released on dispose, so the stub's thread never outlives the test.</summary>
    private readonly ManualResetEventSlim _hold = new(initialState: false);

    public void Dispose()
    {
        _hold.Set();
        _stub.Dispose();
        _hold.Dispose();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // ---------- the ledger ----------

    [Fact]
    public void A_killed_turns_ledger_line_reads_usage_not_captured_never_zero_tokens_or_free()
    {
        new UsageLedger(_dir).Record(Build(Grok), new ReviewerOutcome.TimedOut(), "grok-4.7", "FeatureReview", TimeSpan.FromSeconds(1200));

        var line = LedgerLine();
        line.GetProperty("usageNote").GetString().Should().Be(
            "usage not captured", "the turn was killed before the vendor could say what it consumed — unknown, not zero");
        line.GetProperty("costUsd").ValueKind.Should().Be(JsonValueKind.Null, "a priced row must not work an unknown out as $0");
        line.GetProperty("outcome").GetString().Should().Be("timeout");
    }

    private ReviewerInvocation Build(TokenPrice price)
    {
        var schema = Path.Combine(_dir, "schema.json");
        File.WriteAllText(schema, FindingSchema.Json);

        return new ApiRuntime("grok", _stub.Endpoint).Build(
            RoleCatalog.FeatureRole, "review this", _dir, schema, _dir,
            new ReviewerSettings("grok") { Model = "grok-4.7", ApiKey = Key, Price = price, Timeout = TimeSpan.FromMinutes(2) });
    }

    private JsonElement LedgerLine()
    {
        var lines = File.ReadAllLines(Path.Combine(_dir, "usage.jsonl"));

        return JsonDocument.Parse(lines.Should().ContainSingle().Subject).RootElement;
    }
}
