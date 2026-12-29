using System.Text;
using CoaiMcp.Api;
using CoaiMcp.Core.Api;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Reading a streamed answer off the wire (research/PLAN_api_streaming.md): a character split between two network reads
/// survives; one line without an end is refused; the ANSWER is capped, not the raw stream, which is several times the
/// answer; a connection that drops and a deadline that passes are told apart from an answer — and each keeps what had
/// arrived, so the shim can say how far it got.
/// </summary>
public sealed class AStreamIsReadAgainstItsLimitsTests
{
    private const string Done = "data: [DONE]\n\n";

    private static string Chunk(string content, string finish = "null") =>
        "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":" + System.Text.Json.JsonSerializer.Serialize(content, ChunkJson.Default.String)
        + "},\"finish_reason\":" + finish + "}]}\n\n";

    private static Task<StreamRead> ReadAsync(Stream body, long maxAnswer = 1_000_000, int maxLine = 100_000, CancellationToken token = default) =>
        StreamedBody.ReadAsync(new StreamContent(body), maxAnswer, maxLine, token);

    [Fact]
    public async Task The_stream_ends_at_its_DONE_even_when_the_connection_stays_open()
    {
        // A proxy that keeps the connection after [DONE] — or keeps sending keep-alives — must not turn a whole, paid
        // answer into a timeout (the own review of the code round).
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var bytes = Encoding.UTF8.GetBytes(Chunk("all of it", "\"stop\"") + Done + ": keep-alive\n\n");

        var read = await ReadAsync(new Trickle(bytes, 64, hangAtEnd: true), token: deadline.Token);

        read.Stop.Should().Be(StreamStop.Ended);
        read.Outcome.ContentChars.Should().Be("all of it".Length);
    }
}

[System.Text.Json.Serialization.JsonSerializable(typeof(string))]
internal sealed partial class ChunkJson : System.Text.Json.Serialization.JsonSerializerContext;
