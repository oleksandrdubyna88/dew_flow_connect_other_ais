using System.Text.Json;
using CoaiMcp.Acp;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The shim's two E4.3 duties about the SESSION (S3.4–S3.10 of <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>): the asked model is checked against
/// what the session announced before any prompt is spent (D10), and after an answered turn <c>/usage</c> is asked and its totals reported (D15,
/// M-K2) — without the second prompt ever changing the first one's end, answer or exit.
/// </summary>
public sealed class AskAcpModelAndUsageTests
{
    private const string UsageText = "Context: 20004 / 262144 tokens (8%) Session total: 19973 input, 31 output";

    private readonly List<string> _stderr = [];
    private readonly StringWriter _stdout = new();

    private string Stderr => string.Join("\n", _stderr);

    private JsonElement Report() => JsonDocument.Parse(_stdout.ToString().Trim()).RootElement.Clone();

    private Task<int> RunAsync(FakeAcpAgent agent, string model = "m-1") =>
        AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", "fake", "--model", model, "--cwd", agent.Cwd, "--deadline-seconds", "30"],
            new StringReader("say hello"), _stderr.Add, _stdout, [agent.Profile()]);

    private static IEnumerable<string> PromptTexts(FakeAcpAgent agent) =>
        agent.Received("session/prompt").Select(prompt => prompt.GetProperty("params").GetProperty("prompt")[0].GetProperty("text").GetString() ?? string.Empty);

    // ---------- /usage after an answer (D15, M-K2) ----------

    [Fact]
    public async Task AfterAnAnswer_UsageIsTheSessionTotal()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("OK")], FakeAcpAgent.UsageReply(UsageText));

        var code = await RunAsync(agent);

        code.Should().Be(0, Stderr);
        var report = Report();
        var usage = report.GetProperty("usage");
        usage.GetProperty("tokensIn").GetInt64().Should().Be(19973);
        usage.GetProperty("tokensOut").GetInt64().Should().Be(31);
        usage.GetProperty("notCaptured").GetBoolean().Should().BeFalse();
        report.GetProperty("answer").GetString().Should().Be("OK", "the /usage reply is the agent’s own command output, never part of the answer");
        PromptTexts(agent).Should().Equal("say hello", "/usage");
    }

    [Fact]
    public async Task AUsagePromptThatFails_LeavesTheAnswerAlone()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("OK")], ""","promptErrorOnUsage":"usage is not available" """);

        var code = await RunAsync(agent);

        code.Should().Be(0, "the second prompt can never change the first one’s exit: " + Stderr);
        var report = Report();
        report.GetProperty("end").GetString().Should().Be("answered");
        report.GetProperty("answer").GetString().Should().Be("OK");
        report.GetProperty("usage").GetProperty("notCaptured").GetBoolean().Should().BeTrue();
    }
}
