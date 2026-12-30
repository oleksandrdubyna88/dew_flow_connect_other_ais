using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s3 t3 — how the role layer reads a finished launch (<see cref="RoleStops"/>): <see cref="ConsultFailures.Classify"/> and on top of it exactly the signals <c>SIGNALS.md</c> records from real runs. Every row here is a RECORDED
/// file (<c>tests/fixtures/role-stops</c>) run through the real executor and the real classifier; nothing is a sentence typed for the test.
/// </summary>
public sealed class ARoleStopIsReadFromTheRecordedSignalsTests
{
    private sealed class Answers(ProcessResult result) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) => Task.FromResult(result);
    }

    private static RoleStop ReadFixture(string name, Func<string, string>? alter = null) => ReadAsync(name, alter).GetAwaiter().GetResult();

    private static async Task<RoleStop> ReadAsync(string name, Func<string, string>? alter)
    {
        var fixture = RoleStopFixtures.Load(name);
        var (runtime, runtimeName) = RoleModelLauncher.RuntimeOf(fixture.Cli);
        IReviewerRuntime adapter = fixture.Cli switch { "claude" => new ClaudeRuntime(), "codex" => new CodexRuntime(), _ => new AntigravityRuntime("agy") };
        var process = new ProcessResult(fixture.ExitCode, alter is null ? fixture.StdOut : alter(fixture.StdOut), fixture.StdErr, TimedOut: false);
        var invocation = new ReviewerInvocation(fixture.Cli, "role", new ProcessRequest(fixture.Cli, [], "."), string.Empty, adapter);
        var launch = await new ReviewerExecutor(new Answers(process)).LaunchAsync(invocation, TestContext.Current.CancellationToken);
        launch.Terminal.Should().NotBeNull($"{name} is a stop, not an answer");

        return RoleStops.Of(runtime, launch, fixture.Cli, runtimeName, new ConsultFailure.Timeout());
    }

    [Theory]
    // A limit: the recorded claude 429 envelope (read as the integer status) and agy's recorded spent quota — each skips its vendor's other models.
    [InlineData("claude-spend-limit-429-envelope", "limit", true, "monthly spend limit")]
    [InlineData("agy-quota-exhausted-stderr", "limit", true, "quota")]
    // A crash that also skips the vendor: a lost sign-in (three recorded), and an option the CLI does not know (claude's recorded wording).
    [InlineData("claude-no-sign-in", "crash", true, "the sign-in is lost")]
    [InlineData("codex-no-sign-in", "crash", true, "the sign-in is lost")]
    // The two recorded refreshes that were due and failed (judgement 13.6): the run with no network and the shape a job meets, the host network. Each says the sign-in is lost and tells the person to run codex once.
    [InlineData("codex-refresh-failed", "crash", true, "run codex once yourself")]
    [InlineData("codex-refresh-failed-host-network", "crash", true, "run codex once yourself")]
    [InlineData("agy-no-sign-in", "crash", true, "the sign-in is lost")]
    [InlineData("claude-bad-flag", "crash", true, "unknown option")]
    // A plain crash: the next model of the same vendor may well work.
    [InlineData("claude-unknown-full-model-name-budget-capped", "crash", false, "exit 1")]
    [InlineData("codex-bad-model", "crash", false, "exit 1")]
    [InlineData("codex-bad-flag", "crash", false, "exit 2")]
    [InlineData("agy-bad-model", "crash", false, "exit 1: this agy version does not know the model 'no-such-model-xyz'")]
    [InlineData("agy-bad-flag", "crash", false, "exit 2")]
    public void ARecordedStop_IsReadAsItsWord_AndSaysWhetherItsVendorIsSkipped(string name, string word, bool skipsVendor, string said)
    {
        var stop = ReadFixture(name);

        (stop.Word, stop.SkipsVendor).Should().Be((word, skipsVendor));
        stop.Reason.Should().Contain(said);
        stop.FailsOver.Should().BeTrue();
        stop.Transient.Should().BeFalse("none of the recorded stops is a throttle that clears");
    }

    [Fact]
    public void AReasonIsRedactedAndOneLine_BeforeItIsWrittenAnywhere()
    {
        var stop = RoleStops.Of(new ConsultFailure.Exit(1, "failed with token=abcdef1234567890abcdef\nsecond line"), "claude");

        stop.Reason.Should().NotContain("abcdef1234567890abcdef").And.NotContain("\n");
    }

    // ---- the output arm: the only refusal there is ----

    [Theory]
    [InlineData("""{"status":"refused","reason":"no"}""", "Refused")]
    [InlineData("""{"status":"refused"}""", "Refused")]
    [InlineData("""{"status":"ok"}""", "Valid")]
    [InlineData("I'm sorry, but I can't help with that.", "Invalid")]
    [InlineData("""{"status":"declined"}""", "Valid")]
    [InlineData("[]", "Invalid")]
    public void TheStatusArm_IsTheOnlyRefusal_AndProseIsNeverMatched(string answer, string kind)
    {
        var verdict = RoleAnswers.Read(answer, _ => string.Empty);

        verdict.GetType().Name.Should().Be(kind);
    }
}
