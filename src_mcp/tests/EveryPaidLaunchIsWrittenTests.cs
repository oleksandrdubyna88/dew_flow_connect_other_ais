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
/// Every paid launch is written, and written whole — story 3.3 of <c>research/PLAN_every_round_is_counted.md</c>, the
/// local half: one ledger line per launch of a reviewer turn, each saying what it was and sharing its turn's id, and a
/// vendor's reason kept whole in the ledger and the log.
/// </summary>
/// <remarks>
/// <para><b>What was wrong.</b> A ledger line was one terminal TURN. A repair, a follow-up and every step of the
/// rate-limit ladder were folded into the line of their turn (<c>ReviewerExecutor.AfterTheRepair</c>,
/// <c>first.Usage.Add(second.Usage)</c>; <c>BoundedScheduler.LadderAsync</c>), so how many retries, repairs and
/// follow-ups a week took could only be inferred from sums — the paid-path census in
/// <c>research/RESULTS_vendor_quota_gauges.md</c> §5.1 lists every fold. And a vendor's refusal reached the ledger and
/// the log through the summary's 160-character cut: agy's weekly line arrived as <c>…Resets in 110h12m4…</c>.</para>
/// <para><b>What must hold.</b> One line per launch; the lines of one turn share a non-empty turn id and name their
/// attempt; their tokens add up to EXACTLY what the folded line said, so no total anywhere moves; a split that would
/// not add up is never written; and the reason a vendor gave is the ledger's outcome and the log's reason, whole, to a
/// safety cap far past any sentence a vendor writes.</para>
/// <para>The launcher is faked IN PROCESS — the seam rule of the plan's test plan: the defect sits above
/// <see cref="IProcessLauncher"/>, in the executor, the ladder and the ledger, so the real ones run.</para>
/// </remarks>
public sealed class EveryPaidLaunchIsWrittenTests : IDisposable
{
    /// <summary>A vendor that answers prose and reports its usage beside it — billed, and malformed.</summary>
    private const string ProseWithUsage = """{"note":"prose, not findings","input_tokens":1000,"output_tokens":50}""";

    /// <summary>agy 1.3.3's refusal on stderr, verbatim but for the error id (RESULTS_vendor_quota_gauges.md §3.1).</summary>
    private const string AgyQuotaLine =
        "error: Individual quota reached. Please upgrade your subscription to increase your limits. Resets in 88h49m9s.";

    private readonly TempDir _dir = TempDir.For("coai-every-launch-");

    public void Dispose() => _dir.Dispose();

    private static ReviewerInvocation Bare(string provider = "gemini") =>
        new(provider, RoleCatalog.ArchitectureRole, new ProcessRequest("vendor", [], ".") { Timeout = TimeSpan.FromMinutes(1) });

    private static ProcessResult Exited(int code, string stdOut, string stdErr = "") => new(code, stdOut, stdErr, TimedOut: false);

    private IReadOnlyList<UsageEntry> Recorded(ReviewerOutcome outcome, string under, string provider = "gemini")
    {
        var ledger = new UsageLedger(_dir.At(under));
        ledger.Record(Bare(provider), outcome, "m", "CodeReview", TimeSpan.FromSeconds(9));

        return [.. File.ReadAllLines(ledger.Path).Select(l => JsonSerializer.Deserialize(l, LedgerJsonContext.Default.UsageEntry)!)];
    }

    /// <summary>What the turn's ONE folded line used to say — every launch of the last turn, summed.</summary>
    private static (long In, long Out, long Cached, long Reasoning) Folded(ReviewerOutcome outcome) =>
        (outcome.LastTurnUsage.TokensIn, outcome.LastTurnUsage.TokensOut, outcome.LastTurnUsage.TokensCached, outcome.LastTurnUsage.TokensReasoning);

    private static (long In, long Out, long Cached, long Reasoning) Summed(IEnumerable<UsageEntry> lines) =>
        lines.Aggregate((In: 0L, Out: 0L, Cached: 0L, Reasoning: 0L),
            (sum, l) => (sum.In + l.TokensIn, sum.Out + l.TokensOut, sum.Cached + l.TokensCached, sum.Reasoning + l.TokensReasoning));

    /// <summary>
    /// The epic-3 code round: a cancellation that lands while the ladder WAITS used to throw out of the ladder, and the
    /// launches it had already paid for lived only in its locals — the turn reached the ledger as nothing.
    /// </summary>
    [Fact]
    public async Task ACancelDuringTheLaddersWait_KeepsTheLaunchesAlreadyPaid()
    {
        // A first launch that answered prose and billed 1000, whose repair was refused — a refusal worth waiting out.
        var launcher = new ScriptedResults(Exited(0, ProseWithUsage), Exited(1, string.Empty, "429 Too Many Requests"));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var results = await new BoundedScheduler(retryLadder: [TimeSpan.FromSeconds(30)])
            .RunAllAsync([new ReviewerWork(Bare(), Bare())], new ReviewerExecutor(launcher), cts.Token,
                onProgress: progress =>
                {
                    if (progress.Note.Contains("waiting", StringComparison.Ordinal))
                    {
                        cts.Cancel();
                    }
                });

        var outcome = results.Single().Outcome;
        outcome.LastTurnUsage.TokensIn.Should().Be(1000, "the malformed first launch billed 1000 before the wait was cancelled");
        var lines = Recorded(outcome, "cancelled-wait");
        lines.Select(l => l.Attempt).Should().Equal(LaunchAttempts.First, LaunchAttempts.Repair);
        lines.Select(l => l.TokensIn).Should().Equal([1000, 0], "each paid launch keeps its own line, the refused repair included");
        lines[1].Outcome.Should().StartWith("rate limited", "the repair's refusal is what the turn last saw — no launch was cancelled");
        Summed(lines).Should().Be(Folded(outcome));
    }

    [Fact]
    public void AWholeReason_IsStillRedacted()
    {
        const string bearer = "abcdefghijklmnopqrstuvwxyz0123456789";
        var said = ReviewerSummaryFactory.DescribeWhole(new ReviewerOutcome.NonZeroExit(1,
            $"error: Authorization: Bearer {bearer} was refused by the gateway, which then explained at length why it refused it"));

        said.Should().NotContain(bearer, "a vendor's stderr is written down whole only after it is redacted")
            .And.Contain("which then explained at length why it refused it", "and redaction is not a cut");
    }
}
