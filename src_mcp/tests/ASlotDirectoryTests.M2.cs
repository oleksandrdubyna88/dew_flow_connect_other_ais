using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-M2): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    [Fact]
    public async Task D3_AHardLinkRacedToTheTemporaryName_IsNeverWrittenInto_In500Writes()
    {
        var directory = Fresh();
        var marker = PlantMarker();
        var temp = Path.Combine(directory.Path, SlotDirectory.LedgerTempName);
        var ledger = new SlotLedger(directory);
        using var stop = new CancellationTokenSource();
        var racer = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                _ = Link(marker.Path, temp);
            }
        });
        var refusals = new List<string>();
        try
        {
            for (var round = 0; round < 500; round++)
            {
                if (ledger.Write(new SlotBook(5000, [Entry("heavy-0", 1000 + round)])) is { Length: > 0 } said)
                {
                    refusals.Add(said);
                }
            }
        }
        finally
        {
            stop.Cancel();
            await racer;
        }

        MarkerIsUntouched(marker);
        refusals.Should().OnlyContain(said => said.Contains("reservations.json.tmp"), "a write is done, or it is refused by the name of the temporary file");
    }

}
