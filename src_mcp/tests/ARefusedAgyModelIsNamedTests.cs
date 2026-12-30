using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A reviewer whose model agy does not know says THAT (issue #1194). agy prints its refusal first and a long model list after it;
/// the summary used to keep the list only, so every review of the default row failed with <c>exit 1: Gemini Helium (High)</c>.
/// </summary>
public sealed class ARefusedAgyModelIsNamedTests
{
    private sealed class Answers(ProcessResult result) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) => Task.FromResult(result);
    }

    [Fact]
    public async Task TheRecordedRefusal_ReachesTheSummary_AsTheModelNameAndWhatToDo()
    {
        var recorded = RoleStopFixtures.Load("agy-bad-model");
        var invocation = new ReviewerInvocation("antigravity", "PlanCritique", new ProcessRequest("agy", [], "."), string.Empty, new AntigravityRuntime());
        var executor = new ReviewerExecutor(new Answers(new ProcessResult(recorded.ExitCode, recorded.StdOut, recorded.StdErr, TimedOut: false)));

        var said = ReviewerSummaryFactory.Describe(await executor.RunAsync(invocation, ct: TestContext.Current.CancellationToken));

        said.Should().StartWith("exit 1: this agy version does not know the model 'no-such-model-xyz' — choose another model in the settings; `agy models` lists the ones it knows");
    }
}
