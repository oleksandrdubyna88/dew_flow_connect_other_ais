using CoaiMcp.Runners.Slots;
using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-S2): the refusal of a slot file reaches the NoSlot answer.</summary>
public sealed partial class ASlotBrokerTests
{
    [Fact]
    public void S2_ASlotFileThatMayNotBeUsed_IsNamedInTheNoSlotAnswer_WithItsCure()
    {
        var directory = OpenDirectory();
        var path = Path.Combine(directory.Path, "heavy-0");
        PosixFifo.Make(path);
        var broker = Broker(1, directory: directory);

        foreach (var answer in new[] { broker.Take(1000, A), broker.Peek(1000) })
        {
            var none = answer.Should().BeOfType<SlotAnswer.NoSlot>().Subject;
            none.Sentence.Should().Contain(path).And.Contain("not a regular file").And.Contain("remove it");
        }
    }
}
