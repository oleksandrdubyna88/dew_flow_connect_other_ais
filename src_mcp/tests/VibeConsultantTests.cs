using System.Text.Json;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a Vibe CONSULTANT launch is (S3 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): it stands in the conversation's one
/// snapshot of the live tree and never in the checkout (D6), on the conversation's own home in the built environment (D17),
/// resumes by the session id Vibe reports (D7), and reads its usage per turn (M-V5) — each pinned to its cell of
/// research/RESULTS_vibe_confinement.md.
/// </summary>
public sealed class VibeConsultantTests
{
    private const string Repo = @"D:\rsd\some-checkout";
    private const string Folder = @"C:\Users\p\AppData\Local\coai-vibe\0123456789abcdef0123456789abcdef";
    private static readonly string Tree = Path.Combine(Folder, "tree");

    private static VibeConsultant Consultant() => new(new VibeRuntime("vibe", HostKind.Windows));

    private static ConsultantLaunch Turn(string handle = "", string model = "glm-5-3") =>
        new(Repo, "why is the count wrong\nsee the diff", handle, @"C:\data\consultations\answers",
            new ReviewerSettings("vibe") { Model = model, Timeout = TimeSpan.FromMinutes(5), OwnedScratch = Folder })
        {
            Workdir = Tree,
        };

    private static string After(IReadOnlyList<string> args, string flag) => args[args.ToList().IndexOf(flag) + 1];

    [Fact]
    public void AConsultTurn_StandsInTheConversationsSnapshot_NeverInTheCheckout()
    {
        var invocation = Consultant().Build(Turn());
        var request = invocation.Request;

        request.WorkingDirectory.Should().Be(Tree, "D6: the conversation's one stable copy of the live tree");
        After(request.Arguments, "--workdir").Should().Be(Tree);
        request.Arguments.Should().NotContain(argument => argument.Contains(Repo, StringComparison.OrdinalIgnoreCase),
            "M-V11: Vibe reads only its working folder, and the checkout carries the branch's own .vibe/ (D6)");
        request.Arguments.Should().ContainInConsecutiveOrder("--agent", "plan").And.ContainInConsecutiveOrder("--enabled-tools", "read_file");
        request.Arguments.Should().NotContain("--trust").And.NotContain("--add-dir").And.NotContain("--resume", "a first turn resumes nothing");
        request.StdIn.Should().Be("why is the count wrong\nsee the diff", "the prompt rides stdin (D7, §13)");
        invocation.Role.Should().Be(ConsultantRoles.Consult);
        invocation.Adapter.Should().BeOfType<VibeRuntime>("the answer and the usage are read by the reviewer adapter's one copy");
    }

    /// <summary>K1/K2: every consultant launch is capped at 20 assistant turns, after the time limit — and only once.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("4f1c2d3e-aaaa-bbbb-cccc-0123456789ab")]
    public void AConversationTurn_IsCapped_WithAndWithoutResume(string handle)
    {
        var args = Consultant().Build(Turn(handle)).Request.Arguments;

        args.Count(argument => argument == "--max-turns").Should().Be(1);
        args.Should().ContainInConsecutiveOrder("--max-turns", VibeLimits.ConsultantTurns.ToString(System.Globalization.CultureInfo.InvariantCulture));
        args.ToList().IndexOf("--max-turns").Should().BeGreaterThan(args.ToList().IndexOf("--time-limit"), "after --time-limit");
        VibeLimits.ConsultantTurns.Should().Be(20, "RESULTS §28: arm B took 2 requests, arm C at 10 cut every loop at 79–84 k tokens");
    }
}
