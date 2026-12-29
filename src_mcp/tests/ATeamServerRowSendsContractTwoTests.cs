using CoaiMcp.Core.Catalog;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Team server row sends its effort and its system prompt as contract 2's FIELDS, and what the server did not apply
/// reaches that reviewer's note (research/PLAN_one_model_catalog.md, epic 2, story 5).
/// </summary>
/// <remarks>
/// <para>The system prompt travels in a file beside the prompt file — never argv, which is in every process listing — and
/// both files go when the turn does. A row with neither field launches, and sends, exactly what it did before.</para>
/// <para>"Sent" is not "applied": a contract-2 server names each field it dropped or lowered, and a contract-1 server
/// read none of them. Either way the person reads it on the reviewer, not in a log.</para>
/// </remarks>
public sealed class ATeamServerRowSendsContractTwoTests
{
    private const string Marker = "MARKER-c2 cite every line you rely on";

    private static ProviderSettings Row(string runtime, string effort = "", string systemPrompt = "") =>
        new("srv-claude") { Enabled = true, Runtime = runtime, Model = "opus", CliEffort = effort, SystemPrompt = systemPrompt };

    private static ReviewerInvocation Built(ReviewerSettings settings)
    {
        var dir = TempDir.For("coai-c2-").Path;

        return new RemoteRuntime("srv-claude", "https://coai.example", "claude")
            .Build(RoleCatalog.ArchitectureRole, "review this", dir, Path.Combine(dir, "schema.json"), dir, settings);
    }

    [Fact]
    public void TheRowsEffortAndPrompt_AreSentAsFields_ThePromptInAFile_NeverArgv()
    {
        var invocation = Built(new ReviewerSettings("srv-claude") { Model = "opus", ReasoningEffort = "high", SystemPrompt = Marker });
        var argv = invocation.Request.Arguments;

        argv.Should().ContainInConsecutiveOrder("--effort", "high");
        var file = argv[argv.ToList().IndexOf("--system-prompt-file") + 1];
        File.ReadAllText(file).Should().Be(Marker);
        argv.Should().NotContain(a => a.Contains("MARKER-c2"), "argv is in every process listing");
        invocation.TempFiles.Should().Contain(file, "the system prompt's file goes when the turn does");
    }

    [Fact]
    public void TheBody_CarriesBothFields_WhenSet()
    {
        var body = RemoteAsk.RequestBody("claude", "opus", "Architecture", "p", 60, "high", Marker);

        body.Should().Contain("\"effort\":\"high\"").And.Contain("\"systemPrompt\":\"MARKER-c2");
    }
}
