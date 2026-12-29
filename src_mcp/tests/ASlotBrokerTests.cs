using System.Diagnostics;
using System.Runtime.Versioning;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Slots;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t4 — <see cref="SlotBroker"/>: a slot file and its RAM reservation taken in ONE step under <c>slots.lock</c> (scenarios S3, S4, S6), no slot and no memory leaving nothing held (d1), the answers of <see cref="SlotBroker.Peek"/> and
/// <see cref="SlotBroker.Others"/> (d4), and <see cref="MemInfo"/> with its seam. In-process; the two-process scenarios (S1, S2, S5, S10) are in <see cref="TwoProcessesShareTheSlotsTests"/>.
/// </summary>
/// <remarks>Made-up folders only: every test names its own slot folder through <c>COAI_SLOTS_DIR</c>, and the memory is a fake reading — never the real HOME, never the real slot folder, never the host's <c>/proc/meminfo</c> (but for the one test of the real reader).</remarks>
[SupportedOSPlatform("linux")]
// Serial: a flock is held by the open file description, and a process that another class starts in the same moment holds a copy of every open descriptor between its fork and its exec — a slot file can look busy for that long. A class that races for slots runs when no other class starts a process.
[Collection("fakecli-env")]
public sealed partial class ASlotBrokerTests : IDisposable
{
    private const string A = "r20261130120000-aaaaaaaa";
    private const string B = "r20261130120001-bbbbbbbb";
    private const string C = "r20261130120002-cccccccc";

    private static readonly DateTimeOffset Noon = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDir _bed = TempDir.For("coai-slot-broker-");

    private readonly List<IDisposable> _leases = [];

    private long _memory = 100_000;

    public ASlotBrokerTests()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the slot files are held with flock");
    }

    public void Dispose()
    {
        _leases.ForEach(lease => lease.Dispose());
        _bed.Dispose();
    }

    private SlotDirectory OpenDirectory()
    {
        var opened = SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? _bed.At("slots") : null, _bed.At("home"));

        return opened.Should().BeOfType<SlotOpened.Ready>(opened is SlotOpened.Refused refused ? refused.Sentence : string.Empty).Subject.Directory;
    }

    private SlotBroker Broker(int slots = 2, HostKind host = HostKind.Linux, TimeSpan? lockWait = null, SlotDirectory? directory = null) =>
        new(directory ?? OpenDirectory(), slots, MemInfo.Of(() => _memory), TimeProvider.System, host, lockWait);

    private SlotLease Taken(SlotAnswer answer)
    {
        var lease = answer.Should().BeOfType<SlotAnswer.Taken>((answer as SlotAnswer.Refused)?.Sentence ?? answer.GetType().Name).Subject.Lease;
        _leases.Add(lease);

        return lease;
    }

    private static SlotBook Ledger(SlotDirectory directory) => new SlotLedger(directory).Read().Should().BeOfType<LedgerRead.Book>().Subject.Value;

    [Fact]
    public void D1_TheEntriesOfDeadHolders_AreDropped_BeforeTheTake_AndTheCapacityIsReadAgain()
    {
        var directory = OpenDirectory();
        new SlotLedger(directory).Write(new SlotBook(7904, [new SlotEntry("heavy-0", 4000, A, Noon), new SlotEntry("heavy-1", 3000, B, Noon)])).Should().BeEmpty();
        _memory = 20_000;

        var lease = Taken(Broker(2, directory: directory).Take(2000, C));

        lease.Slot.Should().Be("heavy-0", "nobody holds either file, so both entries are a dead holder's");
        var book = Ledger(directory);
        book.Entries.Should().ContainSingle().Which.Holder.Should().Be(C);
        book.CapacityMb.Should().Be(20_000 - 4096, "the ledger had no live entry, so the capacity is read again");
    }

    [Fact]
    public async Task S4_ManyTakersOnTwoSlots_NeverGiveMoreHoldersThanSlots_AndTheLedgerAgreesWithTheHeldFiles()
    {
        var directory = OpenDirectory();
        var brokers = Enumerable.Range(0, 8).Select(_ => Broker(2, directory: directory)).ToList();

        for (var round = 0; round < 25; round++)
        {
            using var barrier = new Barrier(brokers.Count);
            var tasks = brokers.Select((broker, index) => Task.Run(() => { barrier.SignalAndWait(); return broker.Take(500, $"r20261130120{index:D3}-aaaaaaaa"); })).ToList();
            var answers = (await Task.WhenAll(tasks)).ToList();

            answers.OfType<SlotAnswer.Taken>().Should().HaveCount(2, $"round {round}");
            answers.Should().OnlyContain(answer => answer is SlotAnswer.Taken || answer is SlotAnswer.NoSlot);
            Ledger(directory).Entries.Select(entry => entry.Slot).Should().BeEquivalentTo(["heavy-0", "heavy-1"]);
            answers.OfType<SlotAnswer.Taken>().ToList().ForEach(taken => taken.Lease.Dispose());
        }
    }

    [Fact]
    public void D2_Release_DropsTheEntry_AndClosesTheFile_AndASecondReleaseDoesNothing()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        var lease = Taken(broker.Take(1000, A));
        var other = Taken(broker.Take(1000, B));

        lease.Release().Should().BeEmpty();

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        directory.Probe("heavy-1").Should().Be(LockProbe.Held);
        Ledger(directory).Entries.Select(entry => entry.Holder).Should().Equal(B);
        lease.Release().Should().BeEmpty();
        lease.Dispose();
        Ledger(directory).Entries.Select(entry => entry.Holder).Should().Equal(B);
        other.Dispose();
        Ledger(directory).Entries.Should().BeEmpty();
        Ledger(directory).CapacityMb.Should().Be(0);
    }

    private static string Describe(SlotAnswer answer) => answer switch
    {
        SlotAnswer.NoSlot none => "no-slot: " + none.Sentence,
        SlotAnswer.Refused refused => "refused: " + refused.Sentence,
        _ => answer.GetType().Name,
    };

    /// <summary>One case: a fresh folder, <paramref name="held"/> leases already taken at a memory of 100,000 MiB, then the memory set to <paramref name="level"/> and the same estimate asked by a peek and by a take.</summary>
    private (SlotAnswer Peek, SlotAnswer Take) Asked(int slots, int held, long level, long estimate)
    {
        using var bed = TempDir.For("coai-slot-broker-case-");
        var directory = SlotDirectory.Open(key => key == SlotDirectory.SettingKey ? bed.At("slots") : null, bed.At("home")).Should().BeOfType<SlotOpened.Ready>().Subject.Directory;
        var memory = 100_000L;
        var broker = new SlotBroker(directory, slots, MemInfo.Of(() => memory), TimeProvider.System, HostKind.Linux);
        var leases = Enumerable.Range(0, held).Select(index => Taken(broker.Take(500, $"r2026113012000{index}-aaaaaaaa"))).ToList();
        memory = level;

        var peek = broker.Peek(estimate);
        var take = broker.Take(estimate, C);
        if (take is SlotAnswer.Taken taken)
        {
            taken.Lease.Dispose();
        }

        leases.ForEach(lease => lease.Dispose());

        return (peek, take);
    }
}
