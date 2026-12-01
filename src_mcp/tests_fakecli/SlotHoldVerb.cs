using System.Globalization;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Slots;

namespace CoaiMcp.FakeCli;

/// <summary>
/// A heavy slot held by a CHILD process (epoch 3 E5 s2 t4): the product's own <see cref="SlotBroker.Take"/> on the slot folder named, with a fake reading of <c>MemAvailable</c>. It prints one line — <c>taken &lt;slot&gt;</c> (and holds the slot, and its entry, for the time
/// given, then releases them and exits 0), <c>no-slot</c> or <c>no-memory</c> (exit 75), or <c>refused &lt;sentence&gt;</c> (exit 69). The kernel frees the slot when this process is killed, which is exactly the fact the tests of a dead holder stand on — so they kill it, as a real process.
/// <c>slot-hold &lt;folder&gt; &lt;slots&gt; &lt;memAvailableMb&gt; &lt;holder&gt; &lt;estimateMb&gt; &lt;ms&gt;</c>.
/// </summary>
internal static class SlotHoldVerb
{
    internal static int Run(string folder, string slots, string memoryMb, string holder, string estimateMb, string milliseconds)
    {
        var opened = SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? folder : null, "/nonexistent-home");
        if (opened is not SlotOpened.Ready ready)
        {
            return Said("refused " + ((SlotOpened.Refused)opened).Sentence, 69);
        }

        var broker = new SlotBroker(ready.Directory, (int)Number(slots), MemInfo.Fixed(Number(memoryMb)), host: HostKind.Linux);

        switch (broker.Take(Number(estimateMb), holder))
        {
            case SlotAnswer.Taken taken:
                using (taken.Lease)
                {
                    Said($"taken {taken.Lease.Slot}", 0);
                    Thread.Sleep((int)Number(milliseconds));
                }

                return 0;
            case SlotAnswer.NoSlot:
                return Said("no-slot", 75);
            case SlotAnswer.NoMemory:
                return Said("no-memory", 75);
            case SlotAnswer.Refused refused:
                return Said("refused " + refused.Sentence, 69);
            default:
                return Said("refused no slots on this host", 69);
        }
    }

    private static long Number(string text) => long.Parse(text, CultureInfo.InvariantCulture);

    private static int Said(string line, int code)
    {
        Console.Out.WriteLine(line);
        Console.Out.Flush();

        return code;
    }
}
