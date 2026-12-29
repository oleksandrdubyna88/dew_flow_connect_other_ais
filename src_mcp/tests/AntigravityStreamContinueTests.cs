using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Continuing an antigravity conversation names it ONCE — whether or not the launch being continued
/// already resumed one — and a denial is read from what the CLI says it denied, nowhere else.
/// </summary>
/// <remarks>
/// <para>The reviewer's #504 follow-up APPENDED <c>--conversation &lt;id&gt;</c>, which is right for a
/// review: its first launch never carries the flag. A consultation's later turn does — it resumes the
/// vendor's own thread — so appending gave the CLI two of them, and which one agy honours is not something
/// this product measured or should depend on. Observed RED before <c>Continue</c> existed, against the
/// reviewer's follow-up applied to a resumed argv: <c>found 2</c>.</para>
/// <para>Denials (E1.2): measured 2026-10-02, <c>result.denied_actions</c> names agy's PERMISSION words and
/// a denied step can still report <c>DONE</c>; the <c>auto-denied</c> sentence belongs to stderr, because
/// stdout carries the model's own tool parameters.</para>
/// </remarks>
public sealed class AntigravityStreamContinueTests
{
    private const string Conversation = "5e1f2a3b-4c5d-4e6f-8a9b-0c1d2e3f4a5b";

    private static readonly string Repo = TempDir.Root;

    private static ReviewerInvocation Resumed(string handle = Conversation) =>
        new AntigravityConsultant(new AntigravityRuntime()).Build(new ConsultantLaunch(
            Repo,
            "and now?",
            handle,
            TempDir.Root,
            new ReviewerSettings("antigravity") { Timeout = TimeSpan.FromMinutes(1) }));

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "antigravity", name));

    private static ReviewerLaunch Launched(string stdout, string stderr, string? answer = "") =>
        new(null, answer, new CoaiMcp.Core.Findings.Usage(1, 1, null), string.Empty, new ProcessResult(0, stdout, stderr, false));

    [Fact]
    public void TheConsultantsFollowUp_OnTheRealDeniedStream_ContinuesThatConversationOnce()
    {
        var first = Resumed();
        var launched = Launched(Fixture("consult-denied.ndjson"), Fixture("consult-denied.stderr.txt"));

        var next = new AntigravityConsultant(new AntigravityRuntime()).FollowUp(first, launched);

        next.Should().NotBeNull();
        next!.Request.Arguments.Count(arg => arg == "--conversation").Should().Be(1);
        next.Request.Arguments.Should().ContainInConsecutiveOrder("--conversation", Conversation);
        next.Request.StdIn.Should().Contain("run_command was denied and will stay denied");
    }
}
