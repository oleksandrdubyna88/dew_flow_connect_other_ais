using CoaiMcp.Core.Findings;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// One question, one job — even when the answer to the submit was lost on the way back.
/// </summary>
public sealed class IdempotencyTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 9, 12, 0, 0, TimeSpan.Zero);

    private static JobRecord Job(
        string id, string key, string prompt = "explain this", string email = "dev@example.com") =>
        new(id, email, "codex", "m", "Architecture", prompt, JobStatus.Queued,
            Now, Now + JobTransitions.DefaultQueueWait, TimeSpan.FromMinutes(2),
            IdempotencyKey: key,
            Fingerprint: Idempotency.Fingerprint(email, "codex", "m", "Architecture", prompt, JobKind.Review, 120));

    [Fact]
    public void OneKeyReusedForADifferentQuestionIsRefusedRatherThanAnswered()
    {
        // Silently returning the first job would hand somebody the answer to a question they did not
        // ask, while looking exactly like success — which is worse than any error. (codex and gemini,
        // plan round, independently.)
        var jobs = new JobStore();
        jobs.Submit(Job("a", "turn-1", "explain this"), Now);

        var (job, refusal, _) = jobs.Submit(Job("b", "turn-1", "explain something else"), Now);

        job.Should().BeNull();
        refusal.Should().Be(SubmitRefusal.KeyUsedForSomethingElse);
        jobs.All().Should().ContainSingle();
    }

    [Fact]
    public void TwoPeopleMayChooseTheSameKey()
    {
        // A key is whatever a client feels like generating, so they will collide. Handing one person
        // the other's job would be a data leak wearing an optimisation's clothes.
        var jobs = new JobStore();

        jobs.Submit(Job("a", "turn-1", email: "one@example.com"), Now);
        var (mine, refusal, _) = jobs.Submit(Job("b", "turn-1", email: "two@example.com"), Now);

        refusal.Should().Be(SubmitRefusal.None);
        mine!.Id.Should().Be("b");
        jobs.All().Should().HaveCount(2);
    }

    [Fact]
    public void AJobWithNoKeyIsNeverMatchedAgainstAnother()
    {
        // Sending no key means "I accept that a retry may make a second job", which is what every
        // client did before this existed. Two of them must not collapse into one.
        var jobs = new JobStore();

        jobs.Submit(Job("a", ""), Now);
        jobs.Submit(Job("b", ""), Now);

        jobs.All().Should().HaveCount(2);
    }

    [Fact]
    public void ARepeatOfAFinishedJobStillAnswersWithIt()
    {
        // Within the keep window a retry must find the ANSWER, not start the work again. This is the
        // ordinary shape of the failure: the submit was accepted, the response was lost, and by the
        // time the person presses send again the vendor has already answered.
        var jobs = new JobStore();
        jobs.Submit(Job("a", "turn-1"), Now);
        var claimed = jobs.TryClaim("codex", "slot", Now);
        jobs.Finish(JobTransitions.Succeed(claimed.Job!, "the answer", new Usage(1, 2, null), Now));

        var (again, refusal, _) = jobs.Submit(Job("b", "turn-1"), Now);

        refusal.Should().Be(SubmitRefusal.None);
        again!.Id.Should().Be("a");
        again.Answer.Should().Be("the answer");
    }
}
