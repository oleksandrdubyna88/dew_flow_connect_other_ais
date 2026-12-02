using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-M1): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    /// <summary>E5-M1: a text .NET cannot decode (a lone surrogate escape, bytes that are not UTF-8) in each place the reader reads a text.</summary>
    public static TheoryData<string, string, string> Undecodable
    {
        get
        {
            var places = new (string Place, string Template)[]
            {
                ("the first key", "{\"@@\":0}"),
                ("a root key", "{\"capacityMb\":0,\"entries\":[],\"@@\":1}"),
                ("an entry key", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\",\"@@\":1}")),
                ("the slot", Valid(entry: "{\"slot\":\"@@\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"2026-11-30T12:00:00.000Z\"}")),
                ("the holder", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"@@\",\"at\":\"2026-11-30T12:00:00.000Z\"}")),
                ("the time", Valid(entry: "{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"r20261130120000-aaaaaaaa\",\"at\":\"@@\"}")),
            };
            var data = new TheoryData<string, string, string>();
            foreach (var (place, template) in places)
            {
                foreach (var kind in new[] { "high", "low", "ff" })
                {
                    data.Add(place, template, kind);
                }
            }

            return data;
        }
    }

    private static byte[] Planted(string template, string kind)
    {
        var at = template.IndexOf("@@", StringComparison.Ordinal);
        byte[] middle = kind switch
        {
            "high" => "\\ud800"u8.ToArray(),
            "low" => "\\udc00"u8.ToArray(),
            _ => [0xFF],
        };

        return [.. System.Text.Encoding.UTF8.GetBytes(template[..at]), .. middle, .. System.Text.Encoding.UTF8.GetBytes(template[(at + 2)..])];
    }

    [Theory]
    [MemberData(nameof(Undecodable))]
    public void D3_ATextDotNetCannotDecode_IsRefusedByName_NeverThrown(string place, string template, string kind)
    {
        var directory = Fresh();
        var bytes = Planted(template, kind);
        var path = PlantBytes(directory, bytes);

        var read = new SlotLedger(directory).Read();

        var sentence = read.Should().BeOfType<LedgerRead.Refused>($"{place}, {kind}").Subject.Sentence;
        sentence.Should().Contain("reservations.json").And.Contain("never repaired");
        File.ReadAllBytes(path).Should().Equal(bytes, "the file is refused, not repaired");
    }

    private sealed class FailingStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("the disk answered an error");

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void D3_AReadThatFailsWithAnIOException_IsARefusal_NotAThrow()
    {
        var read = SlotLedger.ReadFrom("/made/up/reservations.json", new FailingStream());

        read.Should().BeOfType<LedgerRead.Refused>().Which.Sentence.Should().Contain("/made/up/reservations.json").And.Contain("could not be read");
    }

}
