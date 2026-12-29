using Xunit;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;

namespace CoaiMcp.Tests;

[Collection("fakecli-env")]
public sealed class BoundedSchedulerTests : IDisposable
{
    /// <summary>Every temporary directory this class made, gone when it ends.</summary>
    public void Dispose()
    {
        _dir.Dispose();
    }
    private readonly ReviewerExecutor _executor = new(new ProcessLauncher());
    private readonly TempDir _dir = TempDir.For("coai-sched-");

    /// <summary>
    /// The cap, measured where the slot is held rather than inferred from the clock.
    /// </summary>
    /// <remarks>
    /// The first version counted overlapping [start,end] ticks written by the child processes.
    /// On a loaded two-core CI runner it reported FIVE against a cap of three — a number the
    /// semaphore cannot produce, so the measurement was what was wrong, not the scheduler. The
    /// counter answers exactly the question being asked, with no clocks and no files in between.
    /// </remarks>
    [Fact]
    public async Task ConcurrentReviewers_NeverExceedTheGlobalCap()
    {
        var busyDir = Directory.CreateDirectory(Path.Combine(_dir, "global")).FullName;
        var work = Enumerable.Range(0, 6)
            .Select(i => new ReviewerWork(
                FakeCliInvocations.Invoke($"vendor{i % 3}", ["busy", busyDir, "300"])))
            .ToList();
        var scheduler = new BoundedScheduler(globalCap: 3, perProviderCap: 2);

        await scheduler.RunAllAsync(work, _executor, TestContext.Current.CancellationToken);

        scheduler.PeakConcurrency.Should().BeLessThanOrEqualTo(3, "the global semaphore is the machine's cap")
            .And.BeGreaterThan(1, "the fan-out must still be a fan-out, not a serial queue");
        Directory.GetFiles(busyDir, "*.end").Should().HaveCount(6, "every reviewer really ran");
    }

    [Fact]
    public async Task OneVendor_NeverHoldsMoreThanItsPerProviderCap()
    {
        var slowDir = Directory.CreateDirectory(Path.Combine(_dir, "slow")).FullName;
        var work = Enumerable.Range(0, 4)
            .Select(_ => new ReviewerWork(FakeCliInvocations.Invoke("slowvendor", ["busy", slowDir, "300"])))
            .ToList();
        var scheduler = new BoundedScheduler(globalCap: 4, perProviderCap: 2);

        await scheduler.RunAllAsync(work, _executor, TestContext.Current.CancellationToken);

        scheduler.PeakPerProvider["slowvendor"].Should().BeLessThanOrEqualTo(2,
            "a rate limit is per vendor — a global cap alone would put every slot on one provider");
        scheduler.PeakConcurrency.Should().BeLessThanOrEqualTo(2,
            "with one vendor, its own cap is the binding one");
    }

    /// <summary>
    /// The ladder: a limit that clears on the second wait is a reviewer that ANSWERS, where the
    /// single retry reported it as failed for the round.
    /// </summary>
    [Fact]
    public async Task RateLimitedTwice_ClimbsTheLadder_ThenAnswers()
    {
        var counter = Path.Combine(_dir, "ladder-count.txt");
        var work = new ReviewerWork(FakeCliInvocations.Invoke(
            "codex",
            ["count", counter, "fail-until", counter, "2", "429 Too Many Requests", "1", FakeCliInvocations.CleanReview]));

        var results = await new BoundedScheduler(retryLadder: Tiny(3))
            .RunAllAsync([work], _executor, TestContext.Current.CancellationToken);

        results.Single().Outcome.Should().BeOfType<ReviewerOutcome.Ok>(
            "the third attempt was not rate limited, and the ladder had a step left for it");
        (await File.ReadAllLinesAsync(counter, TestContext.Current.CancellationToken))
            .Should().HaveCount(3, "two limits, two waits, three launches");
    }

    /// <summary>
    /// A ladder that is spent is the answer, and the count of attempts travels with it — the
    /// summary used to say "after one retry" whatever had happened.
    /// </summary>
    [Fact]
    public async Task RateLimitedThroughout_IsNamed_WithTheAttemptsItActuallyTook()
    {
        var counter = Path.Combine(_dir, "ladder-spent.txt");
        var work = new ReviewerWork(FakeCliInvocations.Invoke(
            "codex",
            ["count", counter, "stderr-exit", "429 Too Many Requests", "1"]));

        var results = await new BoundedScheduler(retryLadder: Tiny(2))
            .RunAllAsync([work], _executor, TestContext.Current.CancellationToken);

        results.Single().Outcome.Should().BeOfType<ReviewerOutcome.RateLimited>()
            .Which.Attempts.Should().Be(3, "one launch plus a step each for the two waits");
        (await File.ReadAllLinesAsync(counter, TestContext.Current.CancellationToken)).Should().HaveCount(3);
        ReviewerSummaryFactory.From(results).Failures.Single()
            .Should().Contain("after 3 attempts", "a person reading the round gets the real number");
    }

    /// <summary>
    /// The limit that started issue #165, driven through the real scheduler and a real process.
    /// </summary>
    /// <remarks>
    /// <para>Measured on 2026-09-09 before this existed: four codex reviewers of one code round
    /// failed after 204.4, 212.6, 209.9 and 240.8 seconds, five attempts each, and a plan round spent
    /// 213 of its 213 seconds on a single reviewer — all waiting out "You've hit your usage limit.
    /// Upgrade to Pro … to purchase", which no wait can change.</para>
    /// <para><b>The launch count is not the whole guarantee.</b> One launch and a long wait would
    /// satisfy a count and still be the thing that was complained about, so the progress notes are
    /// asserted too: the scheduler says "rate limited on attempt N — waiting Ns" before every rung it
    /// climbs, and here it must say it never. (The plan round asked for this separately from the
    /// count.)</para>
    /// </remarks>
    [Fact]
    public async Task ASpentAllowance_IsNotWaitedOn_AndNoWaitIsAnnounced()
    {
        var counter = Path.Combine(_dir, "spent-count.txt");
        var said = System.Collections.Immutable.ImmutableList<string>.Empty;
        var gate = new object();
        var work = new ReviewerWork(FakeCliInvocations.Invoke(
            "codex",
            [
                "count", counter, "stderr-exit",
                "{\"type\":\"error\",\"message\":\"You've hit your usage limit. Upgrade to Pro "
                    + "(https://chatgpt.com/explore/pro), visit https://chatgpt.com/codex/settings/usage to purchase more.\"}",
                "1",
            ]));

        var results = await new BoundedScheduler(retryLadder: Tiny(4)).RunAllAsync(
            [work],
            _executor,
            TestContext.Current.CancellationToken,
            onProgress: p => { lock (gate) { said = said.Add(p.Note); } });

        results.Single().Outcome.Should().BeOfType<ReviewerOutcome.RateLimited>()
            .Which.Attempts.Should().Be(1);
        (await File.ReadAllLinesAsync(counter, TestContext.Current.CancellationToken))
            .Should().HaveCount(1, "an allowance that is spent is not bought back by waiting");
        said.Should().NotContain(n => n.Contains("rate limited on attempt", StringComparison.Ordinal),
            "a reviewer that waits for nothing is the whole of issue #165");
    }

    /// <summary>A ladder of n steps, each too short to slow a test down.</summary>
    private static IReadOnlyList<TimeSpan> Tiny(int steps) =>
        [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(1), steps)];

    [Fact]
    public async Task FourOfSixAnswer_TheSummaryNamesWhoFailedAndWhy()
    {
        var work = new List<ReviewerWork>
        {
            new(FakeCliInvocations.Invoke("codex", ["emit", FakeCliInvocations.CleanReview])),
            new(FakeCliInvocations.Invoke("codex", ["emit", FakeCliInvocations.CleanReview])),
            new(FakeCliInvocations.Invoke("gemini", ["emit", FakeCliInvocations.CleanReview])),
            new(FakeCliInvocations.Invoke("gemini", ["emit", FakeCliInvocations.CleanReview])),
            new(FakeCliInvocations.Invoke("codex", ["stderr-exit", "boom", "3"])),
            new(FakeCliInvocations.Invoke("gemini", ["sleep", "20000"], timeout: TimeSpan.FromMilliseconds(700))),
        };

        var results = await new BoundedScheduler().RunAllAsync(work, _executor, TestContext.Current.CancellationToken);
        var summary = ReviewerSummaryFactory.From(results);

        summary.Sentence.Should().Contain("4 of 6");
        summary.Sentence.Should().Contain("codex/Architecture: exit 3");
        summary.Sentence.Should().Contain("gemini/Architecture: timeout");
    }
}
