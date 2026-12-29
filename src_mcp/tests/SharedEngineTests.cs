using Xunit;
using FluentAssertions;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Tests;

/// <summary>
/// One local engine is one GPU, and a round must not put three reviewers on it at once.
/// </summary>
/// <remarks>
/// <para><b>Measured 2026-09-03</b>, from this machine's own log. A code round started
/// <c>local/Architecture</c> at 16:04:26 and it answered in <b>30.6 s</b>; it started
/// <c>local/SecurityReliability</c> at 16:04:33 and <c>local/UxDxPerformance</c> at 16:04:35, and
/// both were cancelled at <b>590 s</b> having produced nothing. The engine was neither down nor
/// unreachable: it was serving three requests at once (`COAI_MAX_PER_PROVIDER=3`,
/// Ollama 0.33.2, a 35B MoE resident on one card), so each got a third of the throughput and two
/// of them spent the whole round deadline.</para>
/// <para>Three concurrent calls is the right cap for a hosted vendor and the wrong one for a
/// card, so the cap that matters here is keyed by the ENGINE rather than by the vendor: two
/// vendors pointed at one Ollama share it, and two engines on different ports do not.</para>
/// </remarks>
public sealed class SharedEngineTests
{

    [Fact]
    public async Task TwoVendorsPointedAtOneEngine_StillShareIt()
    {
        // The case a per-VENDOR cap cannot see: two vendor ids, one card. Raised by Gemini against
        // this plan, which had proposed keying the cap on the provider name.
        var scheduler = new BoundedScheduler(globalCap: 4, perProviderCap: 3, sharedResourceCap: 1);
        var work = new[]
        {
            OnEngine("qwen", RoleCatalog.ArchitectureRole, "http://127.0.0.1:11434/v1"),
            OnEngine("llama", RoleCatalog.SecurityRole, "http://127.0.0.1:11434/v1"),
        };

        await scheduler.RunAllAsync(work, Executor());

        scheduler.PeakPerResource["http://127.0.0.1:11434/v1"].Should().Be(1);
    }

    [Fact]
    public async Task ARoundCancelledWhileAReviewerWaits_StillReportsThatReviewer()
    {
        // A cancellation escaping one of the fan-out's tasks faults `Task.WhenAll`, which discards
        // every sibling's result with it — so a round cancelled with five reviewers finished would
        // have reported none of them. Raised twice in this change's code round.
        using var cancel = new CancellationTokenSource();
        var scheduler = new BoundedScheduler(globalCap: 1, perProviderCap: 1, sharedResourceCap: 1);
        var work = new[]
        {
            OnEngine("local", RoleCatalog.ArchitectureRole, "http://127.0.0.1:11434/v1"),
            OnEngine("local", RoleCatalog.SecurityRole, "http://127.0.0.1:11434/v1"),
        };

        var run = scheduler.RunAllAsync(work, Executor(400), cancel.Token);
        await Task.Delay(80, TestContext.Current.CancellationToken);
        await cancel.CancelAsync();

        var outcomes = await run;
        outcomes.Should().HaveCount(2, "every reviewer of the round gets an outcome, cancelled or not");
        outcomes.Should().Contain(o => o.Outcome is ReviewerOutcome.NotStarted);
        outcomes
            .Select(o => o.Outcome)
            .OfType<ReviewerOutcome.NotStarted>()
            .Should()
            .OnlyContain(
                o => o.Reason.Contains("still queued") || o.Reason.Contains("while it was running"),
                "the sentence says what happened to it");
    }

    private static ReviewerWork OnEngine(string provider, string role, string engine, bool blocks = false) =>
        new(new ReviewerInvocation(
            provider,
            role,
            new ProcessRequest("dotnet", [blocks ? GatedLauncher.Blocks : "--version"], "."),
            SharedResource: engine));

    /// <summary>
    /// Launches marked to block wait for the gate; everything else answers after <paramref name="holdFor"/>
    /// milliseconds — long enough, where it matters, for overlap to be observable.
    /// </summary>
    private sealed class GatedLauncher(Task gate, int holdFor = 20) : IProcessLauncher
    {
        public const string Blocks = "--blocks-until-released";

        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            await (request.Arguments.Contains(Blocks) ? gate.WaitAsync(ct) : Task.Delay(holdFor, ct));
            return new ProcessResult(0, "{\"findings\":[]}", string.Empty, false);
        }
    }

    /// <summary>An executor whose reviewers all "answer" after a beat, so overlap is observable.</summary>
    private static ReviewerExecutor Executor(int millis = 30) =>
        new(new DelayLauncher(TimeSpan.FromMilliseconds(millis)));

    private sealed class DelayLauncher(TimeSpan delay) : IProcessLauncher
    {
        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            await Task.Delay(delay, ct);
            return new ProcessResult(0, "{\"findings\":[]}", string.Empty, false);
        }
    }
}
