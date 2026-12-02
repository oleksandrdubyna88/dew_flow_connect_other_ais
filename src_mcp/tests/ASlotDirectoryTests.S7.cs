using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-S7): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    [Fact]
    public void S7_ATemporaryNameThatCannotBeCleared_IsRefusedWithItsCause()
    {
        var directory = Fresh();
        Directory.CreateDirectory(Path.Combine(directory.Path, SlotDirectory.LedgerTempName, "inside"));

        var said = new SlotLedger(directory).Write(new SlotBook(5000, [Entry("heavy-0", 1000)]));

        said.Should().Contain("reservations.json.tmp").And.Contain("cannot be removed");
    }
}
