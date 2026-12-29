using System.Text.Json;
using CoaiMcp.Acp;
using CoaiMcp.Runners.Acp;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --ask-acp</c>, in-process, over the scripted agent: the exit-code contract — never 64 — and the one
/// JSON object on stdout the future <c>KimiRuntime</c> reads.
/// </summary>
public sealed class AskAcpModeTests
{
    private readonly List<string> _stderr = [];
    private readonly StringWriter _stdout = new();

    private string Stderr => string.Join("\n", _stderr);

    private JsonElement Report() => JsonDocument.Parse(_stdout.ToString().Trim()).RootElement.Clone();

    private Task<int> RunAsync(FakeAcpAgent agent, string prompt = "say hello", int deadlineSeconds = 30, IReadOnlyList<AcpKnownFailure>? failures = null, string profile = "fake") =>
        AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", profile, "--model", "m-1", "--cwd", agent.Cwd, "--deadline-seconds", deadlineSeconds.ToString()],
            new StringReader(prompt), _stderr.Add, _stdout, [agent.Profile(failures: failures)]);

    [Fact]
    public async Task AnAnsweredTurn_Exits0_AndPrintsTheAnswerUsageAndTrace()
    {
        using var agent = new FakeAcpAgent(
        [
            FakeAcpAgent.ToolCall("t1", "Write x", "edit", "pending"),
            FakeAcpAgent.Permission("Write x", "edit", ("a", "allow_once"), ("r", "reject_once")),
            FakeAcpAgent.Chunk("Hello, "), FakeAcpAgent.Chunk("world"),
            FakeAcpAgent.Usage(20553, 262144),
        ]);

        var code = await RunAsync(agent);

        code.Should().Be(0, Stderr);
        var report = Report();
        report.GetProperty("answer").GetString().Should().Be("Hello, world");
        report.GetProperty("end").GetString().Should().Be("answered");
        report.GetProperty("stopReason").GetString().Should().Be("end_turn");
        report.GetProperty("sessionId").GetString().Should().Be("fake-session");
        var usage = report.GetProperty("usage");
        usage.GetProperty("tokensIn").GetInt64().Should().Be(0);
        usage.GetProperty("notCaptured").GetBoolean().Should().BeTrue("ACP reports context tokens with no input/output split (D15)");
        usage.GetProperty("contextUsed").GetInt64().Should().Be(20553);
        usage.GetProperty("contextSize").GetInt64().Should().Be(262144);
        report.GetProperty("refusals")[0].GetRawText().Should().Be("""{"tool":"Write x","kind":"edit","option":"reject_once"}""");
        report.GetProperty("toolCalls")[0].GetProperty("title").GetString().Should().Be("Write x");
        report.GetProperty("reads").GetArrayLength().Should().Be(0);
        report.TryGetProperty("failure", out _).Should().BeFalse("nothing was diagnosed");
    }

    [Fact]
    public async Task APrematureEof_Exits76_AndKeepsWhatArrived()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("half"), FakeAcpAgent.Exit(0)]);

        var code = await RunAsync(agent);

        code.Should().Be(76, Stderr);
        Stderr.Should().Contain("before answering");
        Report().GetProperty("end").GetString().Should().Be("protocol");
        Report().GetProperty("answer").GetString().Should().Be("half");
    }

    // ---------- E4.3: the home, the refusal of the agent's request, the lock folder ----------

    /// <summary>The real `kimi` profile with its flags — and an executable that does not exist, so a test that is RED today fails on an assertion and never starts the person's own Kimi.</summary>
    private Task<int> KimiAsync(TempDir folder, params string[] flags) =>
        AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", "kimi", "--model", "kimi-code/k3", "--cwd", folder.Path, "--executable", folder.At("no-such-kimi.exe"), .. flags],
            new StringReader("say hello"), _stderr.Add, _stdout);

    [Fact]
    public async Task ATurnWithoutAHome_IsRefused65()
    {
        using var folder = TempDir.For("kimi-shim-");

        var code = await KimiAsync(folder);

        code.Should().Be(65, "a Kimi turn without --home would run on the person's own home and environment (D19): " + Stderr);
        Stderr.Should().Contain("--home");
        _stdout.ToString().Should().BeEmpty("a refused request prints no report — nothing was started");
    }

    [Fact]
    public async Task AnAgentEnvironmentThatIsNotCoais_IsRefusedBeforeStart()
    {
        using var agent = new FakeAcpAgent([FakeAcpAgent.Chunk("x")]);
        const string sentence = "the os/ folder is missing — this agent request is refused (D19)";

        var code = await AskAcpMode.RunAsync(
            ["--ask-acp", "--profile", "fake", "--model", "m-1", "--cwd", agent.Cwd], new StringReader("say hello"), _stderr.Add, _stdout, [agent.Profile(agentRefusal: sentence)]);

        code.Should().Be(65, Stderr);
        Stderr.Should().Contain(sentence);
        Report().GetProperty("end").GetString().Should().Be("not_started");
        File.Exists(agent.Log).Should().BeFalse("the agent never started, so it never wrote its log");
    }

    [Fact]
    public async Task AKimiProfileWithoutLocks_IsRefused65()
    {
        using var folder = TempDir.For("kimi-shim-");
        Directory.CreateDirectory(folder.At("root"));
        Directory.CreateDirectory(folder.At("bin"));

        var code = await KimiAsync(folder, "--home", folder.At("root"), "--persons-bin", folder.At("bin"));

        code.Should().Be(65, "no --locks: the hold that keeps two refreshers apart cannot be taken, and there is no warning-only fallback: " + Stderr);
        Stderr.Should().Contain("--locks");
    }
}
