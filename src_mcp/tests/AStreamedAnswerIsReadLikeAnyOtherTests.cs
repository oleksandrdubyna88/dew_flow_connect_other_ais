using CoaiMcp.Core.Api;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A streamed completion (<c>"stream": true</c>, server-sent events) assembled into the ONE answer shape the
/// non-streaming path reads (research/PLAN_api_streaming.md, S4 and S5): <see cref="SseEvents"/> turns lines into
/// payloads by the SSE rules, <see cref="StreamAssembler"/> turns payloads into a completion that
/// <see cref="CompletionReader"/> reads unchanged — or into a failure, or a broken stream, never an answer it is not.
/// </summary>
/// <remarks>
/// The chunk shapes are the vendors' documented ones (research/RESULTS_api_streaming_vendors.md): usage in a last
/// <c>choices: []</c> chunk (OpenAI, Alibaba, Ollama), in every chunk (xAI), beside the <c>finish_reason</c> (Z.ai);
/// reasoning as <c>reasoning_content</c> (Alibaba, DeepSeek, Z.ai) or <c>reasoning</c> (OpenRouter, Ollama); keep-alive
/// comments (DeepSeek, OpenRouter); an error inside a 200 stream (OpenRouter). Synthetic until a live stream is recorded.
/// </remarks>
public sealed class AStreamedAnswerIsReadLikeAnyOtherTests
{
    private static StreamOutcome Assemble(string sse)
    {
        var events = new SseEvents();
        var assembler = new StreamAssembler();
        foreach (var line in sse.Split('\n'))
        {
            if (events.Add(line) is { } payload)
            {
                assembler.Add(payload);
            }
        }
        if (events.Finish() is { } last)
        {
            assembler.Add(last);
        }

        return assembler.Finish(events.Done);
    }

    private static string Chunk(string delta, string finish = "null") =>
        $"data: {{\"id\":\"c1\",\"model\":\"m\",\"choices\":[{{\"index\":0,\"delta\":{delta},\"finish_reason\":{finish}}}]}}\n\n";

    private const string UsageChunk =
        "data: {\"id\":\"c1\",\"choices\":[],\"usage\":{\"prompt_tokens\":120,\"completion_tokens\":45,\"total_tokens\":165,"
        + "\"completion_tokens_details\":{\"reasoning_tokens\":30}}}\n\n";

    [Fact]
    public void An_error_inside_the_stream_is_a_failure_even_after_a_stop()
    {
        var sse = Chunk("{\"content\":\"partial\"}", "\"stop\"")
            + "data: {\"error\":{\"message\":\"Rate limit exceeded\",\"code\":429},\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"error\"}]}\n\n"
            + "data: [DONE]\n\n";

        var outcome = Assemble(sse);

        outcome.End.Should().Be(StreamEnd.Failed);
        outcome.ErrorText.Should().Contain("Rate limit exceeded");
    }

    [Fact]
    public void A_stream_that_ended_with_neither_DONE_nor_a_finish_reason_is_broken_never_an_answer()
    {
        var outcome = Assemble(Chunk("{\"content\":\"half an ans\"}"));

        outcome.End.Should().Be(StreamEnd.Broken);
        outcome.ContentChars.Should().Be("half an ans".Length);
    }
}
