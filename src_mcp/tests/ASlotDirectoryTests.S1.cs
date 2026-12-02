using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The security verify of t3 (E5-S1): see the notes of each test.</summary>
public sealed partial class ASlotDirectoryTests
{
    [Fact]
    public void S1_AnUnknownKeyThatIsNotAPlainName_IsNotShownInTheRefusal()
    {
        var directory = Fresh();
        var ledger = new SlotLedger(directory);

        foreach (var key in new[] { "line\nbreak", "esc\u001b[31mred", new string('a', 41), "has space", "dot.dot", "ünï", "a'b" })
        {
            PlantLedger(directory, $"{{\"capacityMb\":0,\"entries\":[],\"{System.Text.Json.JsonEncodedText.Encode(key)}\":1}}");

            var sentence = ledger.Read().Should().BeOfType<LedgerRead.Refused>().Subject.Sentence;

            sentence.Should().Contain("unknown key (not shown)", key).And.NotContain(key, "none of the text of the key is shown");
        }

        PlantLedger(directory, "{\"capacityMb\":0,\"entries\":[],\"plain_name-1\":1}");
        ledger.Read().Should().BeOfType<LedgerRead.Refused>().Which.Sentence.Should().Contain("unknown key 'plain_name-1'");
    }

}
