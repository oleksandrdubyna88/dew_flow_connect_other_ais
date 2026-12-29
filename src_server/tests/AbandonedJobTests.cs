using CoaiMcp.Core.Findings;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// A job nobody is listening to any more.
/// </summary>
/// <remarks>
/// The client that submitted it can die without saying so — an extension host killed, a laptop shut —
/// and no promise survives that, which is why cancelling on tab close is best-effort by construction.
/// What is left is that nobody asks about it any more, and that is the only evidence the server has.
/// </remarks>
public sealed class AbandonedJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 9, 12, 0, 0, TimeSpan.Zero);

    private static JobRecord Queued(DateTimeOffset? polled = null) =>
        new("id", "dev@example.com", "codex", "m", "Architecture", "prompt", JobStatus.Queued,
            Now, Now + JobTransitions.DefaultQueueWait, TimeSpan.FromMinutes(20), LastPolledUtc: polled);

    [Fact]
    public void ARunningJobIsGivenFarLongerBecauseItHasAlreadyBeenPaidFor()
    {
        // The plan round's blocking finding, as a test. A queued job has cost nothing; a running one
        // has already been billed for whatever it has done, so killing it for a network blip destroys
        // work somebody paid for and saves only the remainder. (gemini.)
        var running = JobTransitions.Start(Queued(Now), "a", Now);

        JobTransitions.IsAbandoned(running, Now.AddMinutes(3)).Should().BeFalse(
            "three minutes is the QUEUED window, and a running job is a different question");
        JobTransitions.IsAbandoned(running, Now.AddMinutes(9)).Should().BeFalse();
        JobTransitions.IsAbandoned(running, Now.AddMinutes(10)).Should().BeTrue();

        JobTransitions.RunningAbandonedAfter.Should().BeGreaterThan(
            JobTransitions.QueuedAbandonedAfter,
            "expiring paid work as eagerly as unpaid work is the whole thing this asymmetry prevents");
    }

    [Fact]
    public void AFinishedJobIsNeverAbandoned()
    {
        var done = JobTransitions.Succeed(JobTransitions.Start(Queued(Now), "a", Now), "answer", new Usage(1, 2, null), Now);

        JobTransitions.IsAbandoned(done, Now.AddYears(1)).Should().BeFalse();
        JobTransitions.IsExpired(done, Now.AddYears(1)).Should().BeFalse();
    }

    [Fact]
    public void APollKeepsAJobAlive()
    {
        var jobs = new JobStore();
        jobs.Submit(Queued(Now), Now);

        // Two and a half minutes in, somebody asks. The clock restarts from there, not from submit.
        jobs.Polled("id", "dev@example.com", Now.AddSeconds(150)).Should().NotBeNull();

        jobs.Sweep(Now.AddMinutes(4)).Should().BeEmpty("it was heard from 90 seconds ago");
        jobs.Find("id", "dev@example.com")!.Status.Should().Be(JobStatus.Queued);
    }
}
