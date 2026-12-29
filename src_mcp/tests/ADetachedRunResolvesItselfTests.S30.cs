using CoaiMcp.Server.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Security verify E5-S30 of epoch 3 E5 s4 (t5): the answers of <c>store.Update</c> are checked. A resolver job that was started and whose attempt could not be written down is cancelled — it would run, be paid and be counted by nobody — and the step is an error with a sentence;
/// the stamp of the first ask that could not be written means no job is started and the clock never began: the same error.
/// </summary>
public sealed partial class ADetachedRunResolvesItselfTests
{
    private static string SentenceOf(SelfStep step) => step.GetType().GetProperty("Sentence")?.GetValue(step) as string ?? string.Empty;

    [Fact]
    public async Task S30_AJobThatWasStarted_AndWhoseAttemptCannotBeWritten_IsCancelled_AndTheStepIsAnErrorWithASentence()
    {
        await PendingRoundAsync();
        // the pending file cannot be read for a moment: after the stamp of the first ask, and before the attempt is written
        var jobs = new ControlledJobs(_store) { OnStart = () => File.WriteAllText(_store.PendingFile(Task), "{ broken") };
        var self = SelfWith(jobs);

        var step = await StepAfter(self, 60);

        jobs.Started.Should().ContainSingle();
        jobs.Cancelled.Should().Equal(jobs.Started, "a job that nobody counts must not run on");
        step.GetType().Name.Should().Be("Failed");
        SentenceOf(step).Should().Contain("attempt").And.Contain(jobs.Started[0]);
    }
}
