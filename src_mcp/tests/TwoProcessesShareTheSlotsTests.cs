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

    [Fact]
    public void S1_TheMemoryOfAnotherProcess_IsCounted_ByTheLedgerTheyShare()
    {
        var holder = Child(2, Id(1), 5000, 60_000, _bed.At("data-one"), withoutSystemd: false, memory: 12_000);
        FirstLine(holder).Should().Be("taken heavy-0");
        var directory = OpenDirectory();

        // The capacity the first process kept is 12,000 - 4,096 = 7,904: 5,000 + 3,000 does not fit it, whatever MemAvailable says now.
        Broker(directory, 2, memory: 9000).Take(3000, Id(2)).Should().BeOfType<SlotAnswer.NoMemory>();
        var taken = Broker(directory, 2, memory: 9000).Take(2900, Id(3));

        taken.Should().BeOfType<SlotAnswer.Taken>().Which.Lease.Dispose();
    }

    // ---------- S5 ----------

    [Fact]
    public void S5_AHolderThatIsKilled_FreesItsSlotAndItsEntry_ForTheNextTaker_WithNoWait()
    {
        var holder = Child(1, Id(1), 3000, 60_000, _bed.At("data-one"), withoutSystemd: false);
        FirstLine(holder).Should().Be("taken heavy-0");
        var directory = OpenDirectory();
        var broker = Broker(directory, 1);
        broker.Take(3000, Id(2)).Should().BeOfType<SlotAnswer.NoSlot>("while the holder lives there is no slot");

        holder.Kill(entireProcessTree: true);
        holder.WaitForExit(10_000).Should().BeTrue();
        var started = Stopwatch.GetTimestamp();
        var answer = broker.Take(3000, Id(3));

        Stopwatch.GetElapsedTime(started).Should().BeLessThan(TimeSpan.FromSeconds(2), "no wait: the kernel freed the file with the process");
        using var lease = answer.Should().BeOfType<SlotAnswer.Taken>().Subject.Lease;
        lease.Slot.Should().Be("heavy-0");
        var book = new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value;
        book.Entries.Should().ContainSingle().Which.Holder.Should().Be(Id(3), "the dead holder's entry is gone");
    }

    [Fact]
    public void S5_AHolderThatEndsByItself_ReleasesItsEntry()
    {
        var holder = Child(1, Id(1), 3000, 300, _bed.At("data-one"), withoutSystemd: false);
        FirstLine(holder).Should().Be("taken heavy-0");

        holder.WaitForExit(20_000).Should().BeTrue();

        holder.ExitCode.Should().Be(0);
        new SlotLedger(OpenDirectory()).Read().Should().BeOfType<LedgerRead.Book>().Which.Value.Entries.Should().BeEmpty();
    }

    // ---------- S10 ----------

    [Fact]
    public void S10_SixFakeHoldersOverTwoSlots_NeverGiveMoreHoldersThanSlots()
    {
        var children = Enumerable.Range(1, 6).Select(index => Child(2, Id(index), 2000, 4000, _bed.At($"data-{index}"), withoutSystemd: index % 2 == 0)).ToList();

        var answers = children.Select(FirstLine).ToList();

        answers.Count(answer => answer.StartsWith("taken heavy-", StringComparison.Ordinal)).Should().Be(2, "exactly the slots, never more: " + string.Join(", ", answers));
        answers.Count(answer => answer == "no-slot").Should().Be(4);
        var directory = OpenDirectory();
        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Which.Value.Entries.Should().HaveCount(2);
        directory.Probe("heavy-0").Should().Be(LockProbe.Held);
        directory.Probe("heavy-1").Should().Be(LockProbe.Held);
        directory.Probe("heavy-2").Should().Be(LockProbe.Free, "only two slots are in use");
        children.ForEach(child => child.WaitForExit(30_000).Should().BeTrue());
        new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Which.Value.Entries.Should().BeEmpty("every holder released its entry on the way out");
    }

    [Fact]
    public void S10_Waves_OfHoldersAndKills_NeverLeaveMoreEntriesThanFilesHeld()
    {
        var directory = OpenDirectory();
        var broker = Broker(directory, 2);

        for (var wave = 0; wave < 5; wave++)
        {
            var wavers = Enumerable.Range(0, 4).Select(index => Child(2, Id(wave * 10 + index), 1000, 60_000, _bed.At($"data-{wave}-{index}"), withoutSystemd: false)).ToList();
            var lines = wavers.Select(FirstLine).ToList();

            lines.Count(line => line.StartsWith("taken", StringComparison.Ordinal)).Should().Be(2, $"wave {wave}");
            var entries = new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value.Entries;
            entries.Should().HaveCount(2, $"wave {wave}");

            wavers.ForEach(child => { child.Kill(entireProcessTree: true); child.WaitForExit(10_000); });
            var next = broker.Take(1000, Id(900 + wave));
            using var lease = next.Should().BeOfType<SlotAnswer.Taken>($"wave {wave}: both killed holders' slots are free").Subject.Lease;
            new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Which.Value.Entries.Should().ContainSingle().Which.Holder.Should().Be(Id(900 + wave));
        }
    }
}
