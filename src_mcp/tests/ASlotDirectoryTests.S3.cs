using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-S3): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    [Fact]
    public void S3_AHardLinkAtEachFileName_IsRefusedLikeALink_AndNothingIsHeldReadOrWrittenThroughIt()
    {
        var directory = Fresh();
        var marker = PlantMarker(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var ledger = new SlotLedger(directory);
        foreach (var name in AllFiveNames)
        {
            Link(marker.Path, Path.Combine(directory.Path, name)).Should().Be(0, name);
        }

        foreach (var name in AllFiveNames)
        {
            directory.OpenFile(name, create: true).Should().BeOfType<SlotFile.Refused>(name).Which.Sentence.Should().Contain(Path.Combine(directory.Path, name)).And.Contain("more than one name");
            directory.OpenFile(name, create: false).Should().BeOfType<SlotFile.Refused>(name);
            if (name != SlotDirectory.LedgerName)
            {
                directory.Take(name).Should().BeOfType<Hold.Unusable>(name);
                directory.Probe(name).Should().Be(LockProbe.Unknown, name);
            }
        }

        ledger.Read().Should().BeOfType<LedgerRead.Refused>().Which.Sentence.Should().Contain("more than one name");
        ledger.Write(new SlotBook(5000, [Entry("heavy-0", 1000)])).Should().Contain("more than one name");
        MarkerIsUntouched(marker);
    }

}
