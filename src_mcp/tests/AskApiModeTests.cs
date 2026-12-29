using System.Text.Json;
using CoaiMcp.Api;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --ask-api</c>, in-process, against a real socket: the exit-code contract, the header,
/// the body the generic dialect spells — and that the key never reaches stdout or stderr.
/// </summary>
/// <remarks>
/// The key here is a real-looking <c>sk-</c> string on purpose: the redaction pass recognises that shape,
/// and a stub that echoes the request's <c>Authorization</c> back in an error body is exactly what some
/// gateways do. Every test asserts both streams are clean, so a new sentence that quoted the wrong thing
/// would go red in the test that added it. (PLAN_feature_review.md §4.10, the plan round of 2026-09-25.)
/// </remarks>
public sealed class AskApiModeTests : IDisposable
{
    private const string Key = "sk-live-0123456789abcdefghijklmnopqrstuv";

    private readonly ApiEndpointStub _stub = ApiEndpointStub.Start();
    private readonly string _dir = TempDir.For("coai-ask-api-").Path;
    private readonly List<string> _stderr = [];
    private readonly StringWriter _stdout = new();

    public void Dispose()
    {
        _stub.Dispose();
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Stderr => string.Join("\n", _stderr);

    private string Prompt() => Write("prompt.txt", "review this");

    private string Schema() => Write("schema.json", FindingSchema.Json);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);

        return path;
    }

    private Task<int> RunAsync(
        string? key = Key, string endpoint = "", string dialect = "openai", string schema = "", string vendor = "grok", string conversation = "")
    {
        var args = new List<string>
        {
            "--ask-api", "--vendor", vendor,
            "--endpoint", endpoint.Length > 0 ? endpoint : _stub.Endpoint,
            "--model", "grok-4", "--dialect", dialect,
            "--prompt-file", Prompt(), "--schema-file", schema.Length > 0 ? schema : Schema(),
            "--out", Path.Combine(_dir, "answer.json"),
            "--timeout-seconds", "20", "--max-tokens", "4096",
        };
        if (conversation.Length > 0)
        {
            args.AddRange(["--conversation", conversation]);
        }

        return AskApiMode.RunAsync([.. args], _stderr.Add, _stdout, name => name == ApiRuntime.KeyVariable ? key : null);
    }

    private void BothStreamsAreClean()
    {
        Stderr.Should().NotContain(Key, "the key must never reach stderr");
        _stdout.ToString().Should().NotContain(Key, "the key must never reach stdout");
    }

    /// <summary>
    /// An answer over the ceiling is refused without being buffered whole.
    /// </summary>
    /// <remarks>
    /// Epic 1's code round (codex): `ReadAsStringAsync` read the entire body before any cap ran, so an
    /// endpoint that ignored the token ceiling — or answered with a huge error page — could take the
    /// MCP process's memory down with every session in it.
    /// </remarks>
    [Fact]
    public async Task AnAnswerOverTheCeiling_IsRefused_NotBufferedWhole()
    {
        _stub.Answers = _ => new ApiEndpointStub.Answer(200, new string('x', AskApiMode.MaxAnswerBytes + 1));

        var code = await RunAsync();

        code.Should().Be(70);
        Stderr.Should().Contain("more than").And.Contain("refused");
    }

    [Fact]
    public async Task AnErrorBodyThatEchoesTheHeader_ComesOutRedacted()
    {
        // What a gateway that echoes the request looks like: the bearer verbatim, and a key-shaped
        // token beside it. Both must read [redacted] on stderr.
        _stub.Answers = seen => new ApiEndpointStub.Answer(
            500, "{\"error\":\"bad gateway; Authorization: " + seen.Authorization + " token sk-echoed-0123456789abcdef\"}");

        var code = await RunAsync();

        code.Should().Be(70);
        Stderr.Should().Contain("HTTP 500").And.Contain("[redacted]");
        Stderr.Should().NotContain("sk-echoed");
        BothStreamsAreClean();
    }

    // ---------- measured on 2026-09-26 against the Alibaba route (GLM-5.3, Qwen3.8-max) and xAI (grok-4.7) ----------

    /// <summary>
    /// An answer the vendor CUT at the token ceiling is a failure even when what arrived still parses.
    /// </summary>
    /// <remarks>
    /// Measured: at a 16,384 ceiling every GLM-5.3 call spent exactly 16,384 completion tokens and wrote
    /// <c>{"</c>; at another cut the fragment can be <c>{"findings":[]}</c> with the real findings never
    /// written — a clean review that was never given. <c>finish_reason: "length"</c> is the vendor saying
    /// so, and the shim ignored it: non-empty content became exit 0. The sentence must say the cause, and
    /// the tokens must still cross to stdout, because the cut call is billed like any other.
    /// </remarks>
    [Fact]
    public async Task AnAnswerCutAtTheTokenLimit_IsAFailure_EvenWhenTheFragmentParses()
    {
        _stub.Answers = _ => new ApiEndpointStub.Answer(200, Completion("{\"findings\":[]}", finish: "length", prompt: 500, completion: 4096, reasoning: 4000));

        var code = await RunAsync();

        code.Should().Be(70, $"stderr said: {Stderr}");
        Stderr.Should().Contain("cut at the token limit").And.Contain("4096").And.Contain("4000 reasoning").And.Contain("max_completion_tokens");
        File.Exists(Path.Combine(_dir, "answer.json")).Should().BeFalse("a fragment must not be left where the executor reads an answer");
        UsageOnStdout().TokensIn.Should().Be(500, "the cut call was billed, so its tokens travel to the ledger");
        BothStreamsAreClean();
    }

    private Usage UsageOnStdout() =>
        new ApiRuntime("grok", _stub.Endpoint).ReadUsage(
            new ReviewerInvocation("grok", "r", new ProcessRequest("x", [], ".")),
            new ProcessResult(0, _stdout.ToString(), string.Empty, false));

    /// <summary>A completion with the finish reason and the token details a reasoning vendor reports.</summary>
    private static string Completion(string content, string finish, long prompt, long completion, long reasoning)
    {
        var escaped = content.Replace("\\", "\\\\").Replace("\"", "\\\"");

        return "{\"id\":\"cmpl-9\",\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"" + escaped + "\"},"
            + "\"finish_reason\":\"" + finish + "\"}],\"usage\":{\"prompt_tokens\":" + prompt + ",\"completion_tokens\":" + completion
            + ",\"completion_tokens_details\":{\"reasoning_tokens\":" + reasoning + "}}}";
    }
}
