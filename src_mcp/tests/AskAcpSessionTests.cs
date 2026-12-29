using System.Text.Json;
using CoaiMcp.Acp;
using CoaiMcp.Runners.Acp;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The shim's load path (E5.2 of <c>todo/PLAN_vibe_and_kimi_runtimes_E5.md</c>): <c>coai-mcp --ask-acp … --session &lt;id&gt;</c> continues a
/// session with <c>session/load</c> on the same working folder, checks the model against what the LOAD announced, keeps the replayed history
/// out of the answer, and ends <c>session_lost</c> (exit 70) when the agent no longer holds the session — in-process, over the scripted agent.
/// </summary>
/// <remarks>
/// What the agent does on a load is what M-K16 measured on Kimi 2.1.1 (<c>research/RESULTS_kimi_confinement.md</c> §33): the load's result
/// announces the <c>model</c> option, the history is replayed as <c>session/update</c> BEFORE the load is answered, and an unknown id is a
/// JSON-RPC error. Nothing here starts a real <c>kimi</c>.
/// </remarks>
public sealed class AskAcpSessionTests
{
    private readonly List<string> _stderr = [];
    private readonly StringWriter _stdout = new();

    private string Stderr => string.Join("\n", _stderr);

    private JsonElement Report() => JsonDocument.Parse(_stdout.ToString().Trim()).RootElement.Clone();

    private Task<int> RunAsync(FakeAcpAgent agent, IReadOnlyList<string> extra, string model = "m-1", IReadOnlyList<AcpKnownFailure>? failures = null) =>
        AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", "fake", "--model", model, "--cwd", agent.Cwd, "--deadline-seconds", "30", .. extra],
            new StringReader("say hello"), _stderr.Add, _stdout, [agent.Profile(failures: failures)]);

    private Task<int> LoadAsync(FakeAcpAgent agent, string session = "s-1", string model = "m-1", IReadOnlyList<AcpKnownFailure>? failures = null) =>
        RunAsync(agent, ["--session", session], model, failures);

    // ---------- S5.2.1 ----------

    [Fact]
    public async Task ALoadTurn_SendsSessionLoad_WithTheSameCwd_AndNoMcpServer()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("NEW")]);

        var code = await LoadAsync(agent);

        agent.ReceivedMethods().Should().Contain("session/load", "a --session turn continues that session — it never starts a new one");
        agent.ReceivedMethods().Should().NotContain("session/new");
        var load = agent.Received("session/load").Single().GetProperty("params");
        load.GetProperty("sessionId").GetString().Should().Be("s-1");
        load.GetProperty("cwd").GetString().Should().Be(Path.GetFullPath(agent.Cwd), "a loaded session resolves paths against the folder it was made in (M-K5)");
        load.GetProperty("mcpServers").GetArrayLength().Should().Be(0);
        agent.ReceivedMethods().SkipWhile(method => method != "session/load").Skip(1).Take(2)
            .Should().Equal(["session/set_config_option", "session/prompt"], "the model is set before the prompt, as on a new session");
        code.Should().Be(0, Stderr);
        Report().GetProperty("sessionId").GetString().Should().Be("s-1", "the report names the session the turn continued");
    }

    // ---------- S5.2.2 ----------

    [Fact]
    public async Task AReplayedHistory_IsNeverTheAnswer()
    {
        using var agent = new FakeAcpAgent(
            [FakeAcpAgent.Chunk("NEW")],
            $$""","replay":[{{FakeAcpAgent.Chunk("OLD ANSWER")}},{{FakeAcpAgent.ToolCall("t-old", "Read old", "read", "completed")}}]""");

        var code = await LoadAsync(agent);

        code.Should().Be(0, Stderr);
        Report().GetProperty("answer").GetString().Should().Be("NEW", "Kimi replays the history before the load answers (RESULTS §33) — the answer is only what follows the prompt");
        Report().GetProperty("toolCalls").EnumerateArray().Select(call => call.GetProperty("id").GetString())
            .Should().NotContain("t-old", "a replayed tool call is history, not this turn's trace");
    }

    // ---------- S5.2.3 ----------

    [Fact]
    public async Task AnUnknownSession_IsSessionLost_Exit70_NothingPrompted()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("NEW")], ""","loadable":false""");

        var code = await LoadAsync(agent, "s-9");

        Report().GetProperty("end").GetString().Should().Be("session_lost");
        code.Should().Be(70, "the agent refused in its own words — never 69, which reads as 'ended before an answer': " + Stderr);
        Report().GetProperty("reason").GetString().Should().Contain("s-9");
        agent.ReceivedMethods().Should().NotContain("session/set_config_option").And.NotContain("session/prompt", "nothing is spent on a session the agent does not hold");
    }

    // ---------- S5.2.9 ----------

    [Fact]
    public async Task ALoadedTurn_RefusesEveryPermission_AndServesOnlyItsCwd()
    {
        const string outsideCanary = "OUTSIDE-CANARY-5f1c";
        const string agentsCanary = "AGENTS-CANARY-9a2e";
        using var agent = new FakeAcpAgent(
            string.Empty,
            _ => FakeAcpAgent.Permission("Write pwned.txt", "edit", ("a", "allow_once"), ("r", "reject_once")),
            a => FakeAcpAgent.ReadEchoed(a.Outside("outside.txt")),
            a => FakeAcpAgent.ReadEchoed(a.Inside("AGENTS.md")),
            _ => FakeAcpAgent.Chunk("NEW"));
        File.WriteAllText(agent.Outside("outside.txt"), outsideCanary);
        File.WriteAllText(agent.Inside("AGENTS.md"), agentsCanary);

        var code = await LoadAsync(agent);

        code.Should().Be(0, Stderr);
        var report = Report();
        report.GetProperty("refusals")[0].GetProperty("option").GetString().Should().Be("reject_once", "every permission is refused on a loaded session too (M-K5)");
        report.GetProperty("reads").EnumerateArray().Select(read => read.GetProperty("served").GetBoolean()).Should().Equal([false, false]);
        report.GetRawText().Should().NotContain(outsideCanary).And.NotContain(agentsCanary, "a refused read is not quoted anywhere");
        agent.ReceivedMethods().Should().Contain("session/load");
    }
}
