using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t4 — the host-level slots across REAL processes (scenarios S1, S2, S5 and S10 of the spec): the fake CLI's <c>slot-hold</c> verb runs the product's own <see cref="SlotBroker.Take"/> in a child, with a data folder of its own and one slot folder shared by all.
/// The kernel is what is measured: a killed holder frees its file and the next taker gets it with no wait; holders over the limit never give more holders than slots.
/// </summary>
/// <remarks>Made-up folders only (the slot folder is a temp folder named through <c>COAI_SLOTS_DIR</c> in the verb's own settings); the memory is a fake reading, so the number the host has decides nothing.</remarks>
[SupportedOSPlatform("linux")]
// Serial: a flock is held by the open file description, and a process that another class starts in the same moment holds a copy of every open descriptor between its fork and its exec — a slot file can look busy for that long. A class that races for slots runs when no other class starts a process.
[Collection("fakecli-env")]
public sealed class TwoProcessesShareTheSlotsTests : IDisposable
{
    private static readonly string[] SystemdVariables = ["XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS", "INVOCATION_ID", "JOURNAL_STREAM", "SYSTEMD_EXEC_PID", "MANAGERPID", "NOTIFY_SOCKET", "LISTEN_PID", "LISTEN_FDS"];

    private readonly TempDir _bed = TempDir.For("coai-slot-processes-");

    private readonly List<Process> _children = [];

    public TwoProcessesShareTheSlotsTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the slot files are held with flock");
    }

    public void Dispose()
    {
        foreach (var child in _children.Where(child => !child.HasExited))
        {
            child.Kill(entireProcessTree: true);
            child.WaitForExit(10_000);
        }

        _children.ForEach(child => child.Dispose());
        _bed.Dispose();
    }

    private string Folder => _bed.At("slots");

    private SlotDirectory OpenDirectory() =>
        SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? Folder : null, _bed.At("home")).Should().BeOfType<SlotOpened.Ready>().Subject.Directory;

    private SlotBroker Broker(SlotDirectory directory, int slots, long memory = 100_000) => new(directory, slots, MemInfo.Fixed(memory), TimeProvider.System, HostKind.Linux);

    /// <summary>A child that takes a slot and holds it for <paramref name="holdMs"/>; its data folder is its own. <paramref name="withoutSystemd"/> takes every variable of a systemd user manager out of its environment (S2).</summary>
    private Process Child(int slots, string holder, long estimate, int holdMs, string dataFolder, bool withoutSystemd, long memory = 100_000)
    {
        Directory.CreateDirectory(Folder);
        var info = new ProcessStartInfo(RoleJobWorld.FakeCli) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "slot-hold", Folder, slots.ToString(CultureInfo.InvariantCulture), memory.ToString(CultureInfo.InvariantCulture), holder, estimate.ToString(CultureInfo.InvariantCulture), holdMs.ToString(CultureInfo.InvariantCulture) })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["COAI_DATA_DIR"] = dataFolder;
        info.Environment["COAI_SLOTS_DIR"] = Folder;
        if (withoutSystemd)
        {
            SystemdVariables.ToList().ForEach(variable => info.Environment.Remove(variable));
        }

        var child = Process.Start(info)!;
        _children.Add(child);

        return child;
    }

    private static string FirstLine(Process child)
    {
        var line = child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();

        return line ?? "(no output)";
    }

    private static string Id(int index) => $"r20261130120{index:D3}-aaaaaaaa";

    // ---------- S1 and S2 ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void S1_S2_TwoProcessesWithTwoDataFolders_AndOneSlotFolder_TheThirdHeavyTakeIsRefused_AlsoWithNoSystemdUserManager(bool withoutSystemd)
    {
        var first = Child(2, Id(1), 3000, 60_000, _bed.At("data-one"), withoutSystemd);
        FirstLine(first).Should().StartWith("taken heavy-");
        var second = Child(2, Id(2), 3000, 60_000, _bed.At("data-two"), withoutSystemd);
        FirstLine(second).Should().StartWith("taken heavy-");
        var third = Child(2, Id(3), 3000, 60_000, _bed.At("data-three"), withoutSystemd);

        FirstLine(third).Should().Be("no-slot");
        third.WaitForExit(20_000).Should().BeTrue();
        third.ExitCode.Should().Be(75);

        var directory = OpenDirectory();
        var holders = new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value.Entries;
        holders.Select(entry => entry.Holder).Should().BeEquivalentTo([Id(1), Id(2)]);
        holders.Select(entry => entry.Slot).Should().BeEquivalentTo(["heavy-0", "heavy-1"]);
        Broker(directory, 2).Take(3000, Id(4)).Should().BeOfType<SlotAnswer.NoSlot>("the test's own process is a third taker too").Which.Holders.Should().HaveCount(2);
    }
}
