using CoaiMcp.Core.Findings;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>The rules a job obeys, without a queue, a clock or a filesystem.</summary>
public sealed class JobTransitionTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 6, 12, 0, 0, TimeSpan.Zero);

    private static JobRecord Queued(TimeSpan? budget = null, TimeSpan? queueWait = null) =>
        new("id", "dev@example.com", "codex", "m", "Architecture", "prompt", JobStatus.Queued,
            Now, Now + (queueWait ?? JobTransitions.DefaultQueueWait), budget ?? TimeSpan.FromSeconds(120));

    [Fact]
    public void TheRunClockStartsWhenTheJobStartsNotWhenItWasSubmitted()
    {
        // The plan round's blocking finding, as a test. One deadline stamped at submit burns down
        // while the job waits, so with a global concurrency of one the SECOND job of a pair arrives
        // at its slot with almost no time left — or expires having never run at all, which is a
        // review the caller paid for in latency and got nothing for.
        var job = Queued(TimeSpan.FromSeconds(120));
        var waitedTwoMinutes = Now.AddMinutes(2);

        var started = JobTransitions.Start(job, "a", waitedTwoMinutes);

        started.RunDeadlineUtc.Should().Be(waitedTwoMinutes + TimeSpan.FromSeconds(120) + JobTransitions.RunSlack);
        JobTransitions.IsExpired(started, waitedTwoMinutes.AddSeconds(119)).Should().BeFalse(
            "it has had two seconds of vendor time, not two minutes of queue time");
    }
}

/// <summary>The queue: who may submit, what may start, and what must never start.</summary>
public sealed class JobStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 6, 12, 0, 0, TimeSpan.Zero);

    private static JobRecord Job(string email = "dev@example.com", string vendor = "codex", TimeSpan? queueWait = null, DateTimeOffset? at = null) =>
        new(JobId.New(), email, vendor, "m", "Architecture", "p", JobStatus.Queued,
            at ?? Now, (at ?? Now) + (queueWait ?? TimeSpan.FromMinutes(10)), TimeSpan.FromSeconds(60));

    [Fact]
    public void AnExpiredQueuedJobIsNeverHandedASlot()
    {
        // THE money test. An abandoned job that wins a slot ten minutes later spends the team's
        // subscription on an answer nobody will collect.
        var store = new JobStore();
        store.Submit(Job(queueWait: TimeSpan.FromMinutes(1)));

        store.TryClaim("codex", "a", Now.AddMinutes(2)).Job.Should().BeNull("it ran out of queue time");
    }

    [Fact]
    public void OneCallerCannotFillTheQueue()
    {
        var store = new JobStore(perCallerQueued: 2);
        store.Submit(Job()).Refusal.Should().Be(SubmitRefusal.None);
        store.Submit(Job()).Refusal.Should().Be(SubmitRefusal.None);

        store.Submit(Job()).Refusal.Should().Be(SubmitRefusal.TooManyQueued);
        store.Submit(Job(email: "other@example.com")).Refusal.Should().Be(
            SubmitRefusal.None, "somebody else's queue is their own");
    }

    [Fact]
    public void AnotherCallerIsNotBlockedByOneBusyPerson()
    {
        var store = new JobStore(perCallerRunning: 1);
        // Distinct submission times, because the point of this test is that the SECOND caller is not
        // blocked by the first — which needs a defined first. Submitted in the same tick, the order
        // falls to the id tie-break, and ids are random: the test then passed about half the time.
        // Found by running the suite repeatedly rather than once.
        store.Submit(Job(at: Now));
        store.Submit(Job(email: "other@example.com", at: Now.AddSeconds(1)));
        store.TryClaim("codex", "a", Now.AddSeconds(2)).Job.Should().NotBeNull();

        store.TryClaim("codex", "b", Now.AddSeconds(2)).Job!.Email.Should().Be("other@example.com");
    }

    [Fact]
    public void CancellingARunningJobFiresItsToken()
    {
        // Marking the record terminal is not enough: the CLI goes on running and goes on spending
        // against the account, and the slot is held the whole time. (Blocking, code round.)
        var store = new JobStore();
        store.Submit(Job());
        var claimed = store.TryClaim("codex", "a", Now);
        claimed.Token.IsCancellationRequested.Should().BeFalse();

        store.Cancel(claimed.Job!.Id, claimed.Job.Email, Now);

        claimed.Token.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void ExpiringARunningJobAlsoFiresItsToken()
    {
        var store = new JobStore();
        store.Submit(Job());
        var claimed = store.TryClaim("codex", "a", Now);

        store.Sweep(Now.AddMinutes(5));

        claimed.Token.IsCancellationRequested.Should().BeTrue("a deadline that does not stop the process is not a deadline");
    }
}
