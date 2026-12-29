using System.Text;
using CoaiMcp.Api;
using CoaiMcp.Core.Api;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--ask-api --stream on</c> end to end against a local endpoint (research/PLAN_api_streaming.md, S4 and S5): the request
/// asks for a stream and its usage; a streamed answer reaches the out file exactly as an unstreamed one does; and every
/// way a stream that began with a 200 can end prints its usage line FIRST — the last usage seen, or "not captured",
/// never a zero for a paid generation — then its exit.
/// </summary>
public sealed class AStreamedAskTests : IDisposable
{
    private const string Key = "sk-live-0123456789abcdefghijklmnopqrstuv";

    private readonly ApiEndpointStub _stub = ApiEndpointStub.Start();
    private readonly string _dir = TempDir.For("coai-ask-stream-").Path;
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

    private string OutFile => Path.Combine(_dir, "answer.json");

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);

        return path;
    }

    private Task<int> RunAsync(bool stream = true)
    {
        var args = new List<string>
        {
            "--ask-api", "--vendor", "grok", "--endpoint", _stub.Endpoint, "--model", "grok-4", "--dialect", "openai",
            "--prompt-file", Write("prompt.txt", "review this"), "--schema-file", Write("schema.json", FindingSchema.Json),
            "--out", OutFile, "--timeout-seconds", "20", "--max-tokens", "4096",
        };
        if (stream)
        {
            args.AddRange(["--stream", "on"]);
        }

        return AskApiMode.RunAsync([.. args], _stderr.Add, _stdout, name => name == ApiRuntime.KeyVariable ? Key : null);
    }

    private static string Chunk(string content, string finish = "null") =>
        "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + content.Replace("\"", "\\\"") + "\"},\"finish_reason\":" + finish + "}]}\n\n";

    private const string Usage =
        "data: {\"choices\":[],\"usage\":{\"prompt_tokens\":11,\"completion_tokens\":22,\"total_tokens\":33}}\n\n";

    private void Streams(bool drop, params string[] pieces) =>
        _stub.Answers = _ => new ApiEndpointStub.Answer(200, string.Empty, ContentType: "text/event-stream",
            Chunks: [.. pieces.Select(Encoding.UTF8.GetBytes)], Drop: drop);

    [Fact]
    public async Task The_request_asks_for_a_stream_and_its_usage_and_the_streamed_answer_reaches_the_out_file()
    {
        Streams(false, Chunk("{\"findings\":"), Chunk("[]}", "\"stop\""), Usage, "data: [DONE]\n\n");

        var code = await RunAsync();

        code.Should().Be(0, Stderr);
        File.ReadAllText(OutFile).Should().Be("{\"findings\":[]}");
        _stub.Requests.Single().Body.Should().Contain("\"stream\":true,\"stream_options\":{\"include_usage\":true}");
        _stdout.ToString().Should().Contain("\"tokensIn\":11,\"tokensOut\":22");
    }

    [Fact]
    public async Task A_gateway_that_ignored_the_stream_and_answered_one_JSON_is_read_whole_as_always()
    {
        _stub.Answers = _ => new ApiEndpointStub.Answer(200, ApiEndpointStub.Completion("{\"findings\":[]}"));

        (await RunAsync()).Should().Be(0, Stderr);
        File.ReadAllText(OutFile).Should().Be("{\"findings\":[]}");
        // ...and its usage line does NOT say it streamed: the row's Check reports a stream it asked for and did not get
        // (the plan gate's finding 1, Story C).
        _stdout.ToString().Should().NotContain("streamed");
    }
}
