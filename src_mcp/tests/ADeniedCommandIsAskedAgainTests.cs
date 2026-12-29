using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// An Antigravity reviewer whose shell command was auto-denied is asked again IN THE SAME conversation,
/// told the command will not come — never re-run from scratch into the same denial (issue #504).
/// </summary>
/// <remarks>
/// Measured on the real CLI (agy 1.2.10), 2026-09-24: a reviewer that calls <c>run_command</c> in headless
/// <c>--mode plan</c> has it auto-denied and ends its turn with <c>status: SUCCESS</c> and an empty
/// response; <c>--sandbox</c> and a project-level <c>settings.json</c> change nothing. Resumed with
/// <c>--conversation</c> and told that commands are unavailable, the same conversation answered with the
/// schema's JSON in its second turn. The ordinary repair — a fresh launch of the same question — met the
/// same denial, which is how #504's rounds ended "unparseable … after one repair attempt".
/// </remarks>
public sealed class ADeniedCommandIsAskedAgainTests
{
    /// <summary>agy's denial on stderr, verbatim — shared with <c>ARoundHasAnIdOnTheWireTests</c>, whose follow-up is the same one.</summary>
    internal const string Denied =
        "jetski: no output produced — a tool required the \"command\" permission that headless mode cannot "
        + "prompt for, so it was auto-denied.";

    /// <inheritdoc cref="Denied"/>
    internal static readonly string DeniedStream =
        """{"event":"init","conversation_id":"conv-7","init":{"model":"gemini-3.8-flash-low"}}""" + "\n"
        + """{"event":"result","result":{"conversation_id":"conv-7","status":"SUCCESS","response":""}}""" + "\n";

    /// <inheritdoc cref="Denied"/>
    internal static string Transcript(string stdout, string stderr) => $"--- stdout ---\n{stdout}\n--- stderr ---\n{stderr}";

    private static ReviewerInvocation First() =>
        new AntigravityRuntime().Build("Architecture", "review this", TempDir.Root, "schema.json", TempDir.Root,
            new ReviewerSettings("antigravity") { Timeout = TimeSpan.FromMinutes(1) });

    [Fact]
    public void ADeniedCommand_IsFollowedUpInTheSameConversation_ToldTheCommandWillNotCome()
    {
        var first = First();

        var next = first.Adapter!.FollowUp(first, Transcript(DeniedStream, Denied));

        next.Should().NotBeNull();
        var args = next!.Request.Arguments;
        args.Should().ContainInConsecutiveOrder("--conversation", "conv-7");
        // The follow-up is as read-only as the first launch.
        args.Should().ContainInConsecutiveOrder("--mode", "plan");
        args.Should().ContainInConsecutiveOrder("--json-schema", "schema.json");
        next.Request.StdIn.Should().Contain("not available").And.Contain("Answer now");
    }
}
