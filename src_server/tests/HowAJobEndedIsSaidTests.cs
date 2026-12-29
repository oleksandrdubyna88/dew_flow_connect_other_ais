using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// How a job ended is said, not guessed — story 3.2 of <c>research/PLAN_every_round_is_counted.md</c>, the Team server's
/// half: a launch the caller's token killed is <c>Cancelled</c> with its usage not captured, never the vendor's timeout;
/// WHY it was killed is set by the store AT the transition and read by the ledger from the record the store KEPT; and
/// both shapes of a cancellation — a <c>ProcessResult.Cancelled</c> and a thrown <c>OperationCanceledException</c> —
/// write exactly one line, with any earlier launch's usage kept.
/// </summary>
/// <remarks>
/// <para><b>What was wrong.</b> The deployed server's own ledger line for a review its client withdrew after 8.4 s
/// says <c>TimedOut</c> and 0/0 (<c>fixtures/usage/timed-out-withdrawal.jsonl</c>): <c>ReviewerExecutor</c> read only
/// the launcher's <c>TimedOut</c> flag. <c>JobStore.Cancel</c> and <c>JobStore.Expire</c> both stored
/// <c>FailureKind.Cancelled</c>, told apart by a sentence; <c>JobRunner</c> wrote its ledger line from its OWN
/// recomputed record, so a cancel that landed first was written as whatever the runner thought; and a thrown
/// cancellation finished the job and wrote nothing.</para>
/// <para><b>The seam rule.</b> A defect below <see cref="IReviewLauncher"/> runs through the REAL
/// <see cref="ReviewLauncher"/>, <see cref="JobRunner"/> and <see cref="JobStore"/> with a fake
/// <see cref="IProcessLauncher"/> that waits for its token like a real child does; the race and the thrown-at-once
/// shape are runner rules, so their fakes sit at <see cref="IReviewLauncher"/>. Every new test was RED for its real
/// symptom first, then GREEN, then RED again with a line of the fix planted back.</para>
/// </remarks>
public sealed class HowAJobEndedIsSaidTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-how-a-job-ended-");

    public void Dispose() => _dir.Dispose();

    private IReadOnlyList<JsonElement> Lines() => WithdrawnJob.Lines(_dir);

    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    // ---------- both shapes, exactly one line ----------

    [Fact]
    public async Task AThrownCancellation_WritesExactlyOneLine()
    {
        var (jobs, runner, job) = Queue(new ThrowsAtOnce(), "codex", "m");

        (await runner.PumpAsync("codex", CancellationToken.None)).Should().BeTrue();

        var ended = jobs.All().Single();
        ended.Failure.Should().Be(FailureKind.Cancelled);
        ended.EndCause.Should().Be(EndCauses.HostStopped, "nothing in the store ended it, so the runner's own word stands");
        var line = Lines().Should().ContainSingle("the thrown shape used to finish the job and write NOTHING").Subject;
        Text(line, "outcome").Should().Be(nameof(FailureKind.Cancelled));
        Text(line, "endCause").Should().Be(EndCauses.HostStopped);
        Text(line, "usageNote").Should().Be(CostText.UsageNotCaptured);
        Text(line, "turn").Should().Be(job.Id);
    }

    // ---------- the harness ----------

    private void Vendor(string json, string vendor, params string[] slots)
    {
        File.WriteAllText(Path.Combine(_dir, "vendors.json"), json);
        var registry = new SlotRegistry(_dir, new JsonFileStore());
        foreach (var slot in slots)
        {
            registry.MarkSignedIn(registry.Read(vendor, slot));
        }
    }

    private static JobRecord Job(string vendor, string model, TimeSpan runBudget) =>
        new(JobId.New(), "dev@example.com", vendor, model, "Architecture", "p", JobStatus.Queued,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10), runBudget);

    private (JobStore Jobs, JobRunner Runner, JobRecord Job) Queue(IReviewLauncher launcher, string vendor, string model, JobStore? jobs = null, TimeSpan? runBudget = null)
    {
        if (!File.Exists(Path.Combine(_dir, "vendors.json")))
        {
            Vendor("""[{ "id": "codex", "runtime": "codex", "models": ["m"], "slots": ["a"] }]""", "codex", "a");
        }

        var store = jobs ?? new JobStore();
        var runner = new JobRunner(store, new VendorCatalogHost(_dir), new SlotRegistry(_dir, new JsonFileStore()), launcher, new UsageLedger(_dir));
        var job = Job(vendor, model, runBudget ?? TimeSpan.FromSeconds(60));
        store.Submit(job);

        return (store, runner, job);
    }

    /// <summary>The thrown shape, before anything ran: a launcher that cancels out of its own accord.</summary>
    private sealed class ThrowsAtOnce : IReviewLauncher
    {
        public Task<ReviewAttempt> RunAsync(
            VendorConfig vendor, AccountSlot slot, JobRecord job, IReadOnlyDictionary<string, string?> environment, CancellationToken ct) =>
            throw new OperationCanceledException("the host is stopping");
    }
}

/// <summary>
/// The withdrawal as this server records it — shared with <c>UsageLedgerFixtureTests</c>, which holds the deployed
/// server's own line for the same event beside it (story 1.2 kept the bytes; story 3.2 changes the server).
/// </summary>
internal static class WithdrawnJob
{
    /// <summary>
    /// A codex job run through the real <see cref="ReviewLauncher"/> and a child that waits for its token, ended by
    /// <paramref name="end"/> (the caller's DELETE by default) once it is running; the record as the store kept it, and
    /// the one ledger line.
    /// </summary>
    public static async Task<(JobRecord Job, JsonElement Line)> RunAsync(
        string dir, Action<JobStore, JobRecord, CancellationTokenSource>? end = null, TimeSpan? runBudget = null)
    {
        File.WriteAllText(Path.Combine(dir, "vendors.json"), """[{ "id": "codex", "runtime": "codex", "models": ["m"], "slots": ["a"] }]""");
        var registry = new SlotRegistry(dir, new JsonFileStore());
        registry.MarkSignedIn(registry.Read("codex", "a"));
        var jobs = new JobStore();
        var child = new KilledByTheToken();
        var runner = new JobRunner(jobs, new VendorCatalogHost(dir), registry, new ReviewLauncher(child), new UsageLedger(dir));
        var job = new JobRecord(
            JobId.New(), "dev@example.com", "codex", "m", "Architecture", "p", JobStatus.Queued,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10), runBudget ?? TimeSpan.FromSeconds(60));
        jobs.Submit(job);
        using var host = new CancellationTokenSource();
        var started = new TaskCompletionSource<bool>();

        var pumping = runner.PumpAsync("codex", host.Token, started);
        (await started.Task).Should().BeTrue("the job is claimed and its child is waiting");
        await UntilAsync(() => child.Waiting);
        (end ?? ((store, running, _) => store.Cancel(running.Id, running.Email, DateTimeOffset.UtcNow)))(jobs, job, host);
        (await pumping).Should().BeTrue();

        return (jobs.All().Single(), Lines(dir).Should().ContainSingle("one killed launch is one line, never none and never two").Subject);
    }

    public static IReadOnlyList<JsonElement> Lines(string dir) =>
        [.. File.ReadAllLines(Path.Combine(dir, "usage.jsonl")).Select(l => JsonDocument.Parse(l).RootElement.Clone())];

    /// <summary>Waits, briefly, for a child to reach its wait — a cancel fired before it would be a cancel of nothing.</summary>
    public static async Task UntilAsync(Func<bool> condition)
    {
        for (var tries = 0; tries < 500 && !condition(); tries++)
        {
            await Task.Delay(10);
        }

        condition().Should().BeTrue("the child never reached its wait");
    }

    /// <summary>A child that runs until the caller's token kills it, reported as the real launcher reports that kill: both flags.</summary>
    private sealed class KilledByTheToken : IProcessLauncher
    {
        private volatile bool _waiting;

        public bool Waiting => _waiting;

        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            _waiting = true;
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            }
            catch (OperationCanceledException)
            {
                // The real launcher never throws on cancellation: it kills the tree and reports it.
            }

            return new ProcessResult(-1, string.Empty, string.Empty, TimedOut: true, Cancelled: true);
        }
    }
}
