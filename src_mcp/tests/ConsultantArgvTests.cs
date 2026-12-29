using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every consult flag asserted literally. These argvs were verified against the real CLI
/// (codex-cli 0.153.4) on 2026-09-12 — see PLAN_consultant.md, phase 0b.
/// </summary>
public sealed class ConsultantArgvTests
{
    private const string Repo = "D:/rsd/some-checkout";
    private const string Answers = "D:/data/consultations/answers";

    private static CodexConsultant Consultant() => new(new CodexRuntime());

    private static ReviewerInvocation Build(string handle = "", string prompt = "help me", string model = "") =>
        Consultant().Build(new ConsultantLaunch(Repo, prompt, handle, Answers, new ReviewerSettings("codex") { Model = model }));

    [Fact]
    public void AFirstTurn_IsReadOnly_AndCarriesNoEphemeral()
    {
        // MEASURED 2026-09-12: with --ephemeral the thread cannot be resumed — `thread/resume
        // failed: no rollout found` in 0.7 s. Copying the review argv wholesale would make every
        // turn 2 a fresh conversation that LOOKS like a model which lost the thread.
        var args = Build().Request.Arguments;

        args.Should().ContainInOrder("exec", "-s", "read-only");
        args.Should().NotContain("--ephemeral", "a consultation must be resumable");
        // The expectations are an ARRAY: `ContainInOrder("-C", Repo, "because…")` would assert the
        // reason as a third expected ITEM, which is a trap this family has paid for before.
        args.Should().ContainInOrder(["-C", Repo], "the consultant stands in the live checkout");
        args.Should().Contain("--json").And.Contain("-o");
        args[^1].Should().Be("-", "the prompt comes from stdin");
    }

    [Fact]
    public void AResumedTurn_CarriesTheHandle_AndTheSandboxAsAConfigOverride()
    {
        // `codex exec resume` accepts neither -s nor -C (measured): the sandbox rides a config
        // override, and the cwd — which the launch sets to the repository — is what locates the thread.
        var invocation = Build(handle: "0198f2c1-aaaa-bbbb-cccc-0123456789ab");
        var args = invocation.Request.Arguments;

        args.Should().ContainInOrder("exec", "resume", "0198f2c1-aaaa-bbbb-cccc-0123456789ab");
        args.Should().ContainInOrder("-c", "sandbox_mode=read-only");
        args.Should().NotContain("-s").And.NotContain("-C");
        invocation.Request.WorkingDirectory.Should().Be(Repo);
    }
}

/// <summary>Reading the vendor's own conversation id back off its stream — and refusing to believe a bad one.</summary>
public sealed class ConsultantHandleTests
{
    private static readonly CodexConsultant Codex = new(new CodexRuntime());

    private static ProcessResult Said(string stdout, string stderr = "", int exit = 0) =>
        new(exit, stdout, stderr, TimedOut: false);

    [Fact]
    public void ATruncatedStreamStillYieldsTheHandle_WhichIsTheWholePointOnATimeout()
    {
        // The vendor accepted the turn and the kill came before the answer. That handle is the only
        // thing standing between the caller and paying for the same turn twice.
        var stdout = "{\"type\":\"thread.started\",\"thread_id\":\"0198f2c1-bbbb\"}\n{\"type\":\"item.st";

        Codex.ReadHandle(Said(stdout, exit: -1)).Should().Be("0198f2c1-bbbb");
    }

    [Theory]
    [InlineData("0198f2c1-aaaa-bbbb", true)]
    [InlineData("abc_DEF-123", true)]
    [InlineData("", false)]
    [InlineData("-leading-dash", false)]
    [InlineData("has space", false)]
    [InlineData("has\"quote", false)]
    [InlineData("../escape", false)]
    [InlineData("abc\n", false)] // .NET's `$` matches before a final newline; the end is `\z` (E5.2 review)
    public void TheGuardIsTheSameShapeTheExtensionUses(string candidate, bool wellFormed)
    {
        ConsultantHandle.IsWellFormed(candidate).Should().Be(wellFormed);
    }

    /// <summary>
    /// The model QUOTING the phrase in its advice is not the vendor losing the conversation.
    /// </summary>
    /// <remarks>
    /// Stdout is where the answer arrives on both routes that ask this question, and the consult
    /// prompt carries the working tree — so a consultant asked about this repository, whose plan
    /// contains both literals, can produce them in a perfectly good turn. Without the exit code the
    /// turn is discarded and the handle reset, which costs the caller a turn and the conversation
    /// its memory. (CodeRabbit, on the pull request.)
    /// </remarks>
    [Fact]
    public void AGoodTurnQuotingTheVendorsOwnFailurePhrase_IsNotADroppedConversation()
    {
        var advice = "Your resume path is wrong: codex answers `thread/resume failed: no rollout found` "
            + "when the id is stale, so branch on the exit code rather than on that text.";

        Codex.DroppedTheConversation(Said(advice)).Should().BeFalse("the process succeeded — this is the ANSWER");
        Codex.DroppedTheConversation(Said(string.Empty, advice)).Should().BeFalse("still a zero exit");

        var agy = new AntigravityConsultant(new AntigravityRuntime());
        agy.DroppedTheConversation(Said("I could not find it: conversation not found, it said.")).Should().BeFalse();
        agy.DroppedTheConversation(Said(string.Empty, "conversation not found", exit: 1)).Should().BeTrue();
    }
}
