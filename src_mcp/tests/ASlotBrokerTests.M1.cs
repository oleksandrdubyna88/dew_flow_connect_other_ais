using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-M1): a ledger with an undecodable text is refused, never thrown.</summary>
public sealed partial class ASlotBrokerTests
{

    [Fact]
    public void M1_ALedgerWithATextDotNetCannotDecode_IsRefusedByName_OthersIsOne_AndAReleaseDoesNotThrow()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        var lease = Taken(broker.Take(1000, A));
        var path = Path.Combine(directory.Path, SlotDirectory.LedgerName);

        foreach (var bad in new byte[][] { "{\"\\ud800\":0}"u8.ToArray(), "{\"capacityMb\":1,\"entries\":[{\"slot\":\"heavy-0\",\"mb\":1,\"holder\":\"\\ud800\",\"at\":\"x\"}]}"u8.ToArray(), [.. "{\"capacityMb\":1,\"entries\":[],\""u8, 0xFF, .. "\":1}"u8] })
        {
            File.WriteAllBytes(path, bad);

            broker.Others(B).Should().Be(1, "the ledger cannot be used: the conservative answer, never a throw into the round of checks");
            broker.Take(1000, B).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("reservations.json");
            broker.Peek(1000).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("reservations.json");
            broker.Holders().Should().BeEmpty();
        }

        FluentActions.Invoking(() => lease.Release()).Should().NotThrow("a lease that is released over a ledger nobody can read lets its slot file go and says why");
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

}
