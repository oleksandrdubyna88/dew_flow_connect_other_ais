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

    private static string LedgerText(SlotDirectory directory) => File.ReadAllText(Path.Combine(directory.Path, SlotDirectory.LedgerName));

    // ---------- d1: one step ----------

    [Fact]
    public void D1_ATakeOnAFreeSlot_HoldsTheFile_AndWritesOneEntry()
    {
        var directory = OpenDirectory();
        var broker = Broker(directory: directory);

        var lease = Taken(broker.Take(4000, A));

        lease.Slot.Should().Be("heavy-0");
        lease.Holder.Should().Be(A);
        lease.EstimateMb.Should().Be(4000);
        directory.Probe("heavy-0").Should().Be(LockProbe.Held);
        var book = Ledger(directory);
        book.Entries.Should().ContainSingle().Which.Should().Match<SlotEntry>(entry => entry.Slot == "heavy-0" && entry.Mb == 4000 && entry.Holder == A);
        book.CapacityMb.Should().Be(100_000 - 4096);
    }

    [Fact]
    public void D1_TheSecondTake_GetsTheNextSlot_AndTheNamesAreTheSlotFilesInOrder()
    {
        var broker = Broker(3);

        Taken(broker.Take(1000, A)).Slot.Should().Be("heavy-0");
        Taken(broker.Take(1000, B)).Slot.Should().Be("heavy-1");
        Taken(broker.Take(1000, C)).Slot.Should().Be("heavy-2");
    }

    [Fact]
    public void D1_NoSlot_LeavesNothingHeld_AndNoEntry_AndNamesTheLiveHolders()
    {
        var directory = OpenDirectory();
        var broker = Broker(1, directory: directory);
        var first = Taken(broker.Take(3000, A));
        var before = LedgerText(directory);

        var answer = broker.Take(1000, B);

        var none = answer.Should().BeOfType<SlotAnswer.NoSlot>().Subject;
        none.Holders.Should().ContainSingle().Which.Should().Match<SlotHolder>(holder => holder.Holder == A && holder.Slot == "heavy-0" && holder.Mb == 3000);
        none.Sentence.Should().Contain("heavy-0").And.Contain(A).And.Contain("3000");
        LedgerText(directory).Should().Be(before, "no entry was added and none was changed");
        directory.Probe("heavy-1").Should().Be(LockProbe.Free);
        first.Release().Should().BeEmpty();
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

    [Fact]
    public void S3_AStartThatFitsTheSlotsButNotTheMemory_IsRefused_AndItsSlotFileIsFreeAfterwards()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        _memory = 7000;

        var answer = broker.Take(4000, A);

        var none = answer.Should().BeOfType<SlotAnswer.NoMemory>().Subject;
        none.Sentence.Should().Contain("capacity");
        none.Holders.Should().BeEmpty();
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        directory.Probe("heavy-1").Should().Be(LockProbe.Free);
        Ledger(directory).Entries.Should().BeEmpty();
        directory.Take("heavy-0").Should().BeOfType<Hold.Taken>("the slot file is free at once").Which.Stream.Dispose();
    }

    [Fact]
    public void S3_TheMemoryOfTheMomentLine_RefusesToo_AndNamesTheHolders()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        _memory = 100_000;
        Taken(broker.Take(1000, A));
        _memory = 2500;

        var answer = broker.Take(1000, B);

        var none = answer.Should().BeOfType<SlotAnswer.NoMemory>().Subject;
        none.Holders.Should().ContainSingle().Which.Holder.Should().Be(A);
        none.Sentence.Should().Contain("2500");
        directory.Probe("heavy-1").Should().Be(LockProbe.Free);
    }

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
    public void D1_AnEntryWhoseFileIsHeld_IsKept_AndItsSlotIsNotTaken()
    {
        var directory = OpenDirectory();
        var holding = directory.Take("heavy-0").Should().BeOfType<Hold.Taken>().Subject.Stream;
        using (holding)
        {
            new SlotLedger(directory).Write(new SlotBook(9000, [new SlotEntry("heavy-0", 4000, A, Noon)])).Should().BeEmpty();

            var lease = Taken(Broker(2, directory: directory).Take(2000, B));

            lease.Slot.Should().Be("heavy-1");
            Ledger(directory).Entries.Select(entry => entry.Holder).Should().Equal(A, B);
            Ledger(directory).CapacityMb.Should().Be(9000, "an entry is live: the capacity stays");
        }
    }

    [Fact]
    public void D1_ADeadEntryIsDropped_EvenWhenTheTakeIsRefusedForMemory()
    {
        var directory = OpenDirectory();
        new SlotLedger(directory).Write(new SlotBook(7904, [new SlotEntry("heavy-0", 4000, A, Noon)])).Should().BeEmpty();
        _memory = 3000;

        Broker(2, directory: directory).Take(4000, B).Should().BeOfType<SlotAnswer.NoMemory>();

        Ledger(directory).Entries.Should().BeEmpty("the dead holder's entry went, whatever the taker got");
    }

    [Fact]
    public void S6_TheCapacityOfTheFirstReading_IsKept_AndASecondJobIsNotRefusedForTheMemoryTheFirstUses()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        _memory = 12_000;
        Taken(broker.Take(4000, A));

        _memory = 8000;
        var second = Taken(broker.Take(3500, B));

        second.Slot.Should().Be("heavy-1");
        Ledger(directory).CapacityMb.Should().Be(12_000 - 4096);
    }

    [Fact]
    public void S6_AfterTheLedgerIsEmptyAgain_TheCapacityIsReadFresh()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);
        _memory = 12_000;
        Taken(broker.Take(4000, A)).Release().Should().BeEmpty();

        _memory = 30_000;
        Taken(broker.Take(4000, B));

        Ledger(directory).CapacityMb.Should().Be(30_000 - 4096);
    }

    [Fact]
    public void D1_AHolderThatHoldsOne_CannotTakeASecond()
    {
        var broker = Broker(2);
        Taken(broker.Take(1000, A));

        broker.Take(1000, A).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain(A).And.Contain("already holds heavy-0");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-job-id")]
    [InlineData("../../x")]
    [InlineData("r20261130120000-AAAAAAAA")]
    public void D1_AHolderThatIsNotAJobId_IsRefused_AndNothingIsTaken(string holder)
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);

        broker.Take(1000, holder).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("not a job id");

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        File.Exists(Path.Combine(directory.Path, SlotDirectory.LedgerName)).Should().BeFalse();
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(1_048_577L)]
    public void D1_AnEstimateOutOfRange_IsRefused(long estimate)
    {
        Broker().Take(estimate, A).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("1 to 1048576");
    }

    [Fact]
    public void D1_ALedgerThatIsNotTrusted_RefusesTheTake_ByName_AndNothingIsHeld()
    {
        var directory = OpenDirectory();
        File.WriteAllText(Path.Combine(directory.Path, SlotDirectory.LedgerName), "{\"capacityMb\":1,\"entries\":[],\"x\":1}");
        File.SetUnixFileMode(Path.Combine(directory.Path, SlotDirectory.LedgerName), (UnixFileMode)0x180);

        Broker(2, directory: directory).Take(1000, A).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("reservations.json").And.Contain("unknown key 'x'");

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

    [Fact]
    public void D1_AMemoryThatCannotBeRead_IsARefusal_NotAGuess()
    {
        var directory = OpenDirectory();
        var broker = new SlotBroker(directory, 2, new MemInfo(() => "MemTotal: 5 kB\n"), TimeProvider.System, HostKind.Linux);

        broker.Take(1000, A).Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("MemAvailable");

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

    [Fact]
    public void D1_TheLockWait_IsFiveSecondsAtMost_AndALockThatStaysHeldIsARefusal()
    {
        SlotBroker.LockWait.Should().Be(TimeSpan.FromSeconds(5));
        var directory = OpenDirectory();
        using var lockHeld = directory.Take(SlotDirectory.LockName).Should().BeOfType<Hold.Taken>().Subject.Stream;
        var started = Stopwatch.GetTimestamp();

        var answer = Broker(2, lockWait: TimeSpan.FromMilliseconds(300), directory: directory).Take(1000, A);

        var waited = Stopwatch.GetElapsedTime(started);
        answer.Should().BeOfType<SlotAnswer.Refused>().Which.Sentence.Should().Contain("slots.lock").And.Contain("not free");
        waited.Should().BeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(250)).And.BeLessThan(TimeSpan.FromSeconds(4));
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

    [Fact]
    public async Task D1_ALockThatIsFreedWhileTheTakerWaits_LetsItThrough()
    {
        var directory = OpenDirectory();
        var lockHeld = directory.Take(SlotDirectory.LockName).Should().BeOfType<Hold.Taken>().Subject.Stream;
        var taker = Task.Run(() => Broker(2, lockWait: TimeSpan.FromSeconds(10), directory: directory).Take(1000, A));
        Thread.Sleep(200);
        taker.IsCompleted.Should().BeFalse("the taker waits for the lock");

        lockHeld.Dispose();

        Taken(await taker).Slot.Should().Be("heavy-0");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void D1_OnlyTheFirstSlotsFilesAreUsed(int slots)
    {
        var directory = OpenDirectory();
        var broker = Broker(slots, directory: directory);

        Enumerable.Range(0, slots).ToList().ForEach(index => Taken(broker.Take(1000, $"r2026113012000{index}-aaaaaaaa")));
        broker.Take(1000, C).Should().BeOfType<SlotAnswer.NoSlot>();

        Directory.GetFileSystemEntries(directory.Path).Select(Path.GetFileName).Should().BeEquivalentTo(SlotDirectory.SlotNames.Take(slots).Append("slots.lock").Append("reservations.json"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(-1)]
    public void TheCountOfSlots_IsOneToThree(int slots)
    {
        var act = () => Broker(slots);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    // ---------- d2: the race, and release ----------

    [Fact]
    public async Task S4_TwoTakersAtTheSameInstant_OnOneFreeSlot_100Times_OneWinsEachTime_AndTheLedgerNeverHoldsTwoEntriesForOneSlot()
    {
        var directory = OpenDirectory();
        var first = Broker(1, directory: directory);
        var second = Broker(1, directory: directory);

        for (var round = 0; round < 100; round++)
        {
            using var barrier = new Barrier(2);
            var one = Task.Run(() => { barrier.SignalAndWait(); return first.Take(1000, A); });
            var two = Task.Run(() => { barrier.SignalAndWait(); return second.Take(1000, B); });
            var answers = await Task.WhenAll(one, two);

            answers.OfType<SlotAnswer.Taken>().Should().ContainSingle($"round {round}: exactly one wins (answers: {string.Join(" | ", answers.Select(Describe))})");
            answers.OfType<SlotAnswer.NoSlot>().Should().ContainSingle($"round {round}: the other is told there is no slot, not an error");
            var book = Ledger(directory);
            book.Entries.Should().ContainSingle($"round {round}").Which.Slot.Should().Be("heavy-0");
            book.Entries.Select(entry => entry.Slot).Distinct().Should().HaveCount(book.Entries.Count);
            answers.OfType<SlotAnswer.Taken>().Single().Lease.Release().Should().BeEmpty();
            Ledger(directory).Entries.Should().BeEmpty($"round {round}");
        }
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

    [Fact]
    public void D2_AReleaseThatCannotTakeTheLock_StillClosesTheFile_AndSaysSo()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, lockWait: TimeSpan.FromMilliseconds(100), directory: directory);
        var lease = Taken(broker.Take(1000, A));
        using var lockHeld = directory.Take(SlotDirectory.LockName).Should().BeOfType<Hold.Taken>().Subject.Stream;

        lease.Release().Should().Contain("slots.lock").And.Contain("next take drops the entry");

        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
    }

    [Fact]
    public void D2_ADroppedEntryOfAHolderThatNeverReleased_IsDroppedByTheNextTake_WithNoWait()
    {
        var directory = OpenDirectory();
        new SlotLedger(directory).Write(new SlotBook(7904, [new SlotEntry("heavy-0", 4000, A, Noon)])).Should().BeEmpty();
        var started = Stopwatch.GetTimestamp();

        var lease = Taken(Broker(1, directory: directory).Take(4000, B));

        Stopwatch.GetElapsedTime(started).Should().BeLessThan(TimeSpan.FromSeconds(2));
        lease.Slot.Should().Be("heavy-0");
    }

    [Fact]
    public void D2_NothingIsDecidedFromAProcessNumber_TheLedgerHasNoPid_AndTheBrokerReadsNone()
    {
        var directory = OpenDirectory();
        Taken(Broker(2, directory: directory).Take(1000, A));

        LedgerText(directory).Should().NotContain("pid");
        var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "runners", "Slots", "SlotBroker.cs"));
        source.Should().NotContain("ProcessId").And.NotContain("Process.GetProcessById").And.NotContain("ProcessLiveness").And.NotContain("kill(");
        source.Should().Contain("_directory.Probe(", "the companion: the scan reads the broker, and the broker asks the file");
    }

    private static string Describe(SlotAnswer answer) => answer switch
    {
        SlotAnswer.NoSlot none => "no-slot: " + none.Sentence,
        SlotAnswer.Refused refused => "refused: " + refused.Sentence,
        _ => answer.GetType().Name,
    };

    // ---------- d4: peek, others, meminfo, hosts ----------

    [Fact]
    public void D4_Peek_AnswersWhatTakeWould_AndTakesNothing()
    {
        var directory = OpenDirectory();
        var broker = Broker(2, directory: directory);

        broker.Peek(4000).Should().Be(new SlotAnswer.Room("heavy-0"));
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        File.Exists(Path.Combine(directory.Path, SlotDirectory.LedgerName)).Should().BeFalse("a peek writes no ledger");

        Taken(broker.Take(4000, A));
        Taken(broker.Take(4000, B));
        var before = LedgerText(directory);
        broker.Peek(1000).Should().BeOfType<SlotAnswer.NoSlot>().Which.Holders.Select(holder => holder.Holder).Should().Equal(A, B);
        LedgerText(directory).Should().Be(before);

        _leases.ForEach(lease => lease.Dispose());
        _memory = 5000;
        broker.Peek(4000).Should().BeOfType<SlotAnswer.NoMemory>();
        directory.Probe("heavy-0").Should().Be(LockProbe.Free);
        directory.Probe("heavy-1").Should().Be(LockProbe.Free);
    }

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

    [Fact]
    public void D4_Peek_AndTake_GiveTheSameAnswer_ForRoomNoSlotAndBothNoMemoryLines()
    {
        var (peekRoom, takeRoom) = Asked(slots: 2, held: 0, level: 100_000, estimate: 1000);
        peekRoom.Should().Be(new SlotAnswer.Room("heavy-0"));
        takeRoom.Should().BeOfType<SlotAnswer.Taken>().Which.Lease.Slot.Should().Be("heavy-0");

        var (peekNext, takeNext) = Asked(slots: 2, held: 1, level: 100_000, estimate: 1000);
        peekNext.Should().Be(new SlotAnswer.Room("heavy-1"));
        takeNext.Should().BeOfType<SlotAnswer.Taken>().Which.Lease.Slot.Should().Be("heavy-1");

        var (peekNone, takeNone) = Asked(slots: 2, held: 2, level: 100_000, estimate: 1000);
        peekNone.Should().BeOfType<SlotAnswer.NoSlot>().Which.Holders.Should().HaveCount(2);
        takeNone.Should().BeOfType<SlotAnswer.NoSlot>().Which.Holders.Should().HaveCount(2);

        var (peekCapacity, takeCapacity) = Asked(slots: 2, held: 0, level: 7000, estimate: 4000);
        peekCapacity.Should().BeOfType<SlotAnswer.NoMemory>().Which.Sentence.Should().Contain("capacity");
        takeCapacity.Should().BeOfType<SlotAnswer.NoMemory>().Which.Sentence.Should().Contain("capacity");

        var (peekMoment, takeMoment) = Asked(slots: 2, held: 1, level: 2000, estimate: 1000);
        peekMoment.Should().BeOfType<SlotAnswer.NoMemory>().Which.Sentence.Should().Be(takeMoment.Should().BeOfType<SlotAnswer.NoMemory>().Subject.Sentence);
    }

    [Fact]
    public void D4_Others_CountsTheOtherLiveEntries_NotTheDeadOnesNorTheCaller()
    {
        var directory = OpenDirectory();
        var broker = Broker(3, directory: directory);
        broker.Others(A).Should().Be(0);

        var first = Taken(broker.Take(1000, A));
        broker.Others(A).Should().Be(0, "the caller's own entry is not another's");
        broker.Others(B).Should().Be(1);
        var second = Taken(broker.Take(1000, B));
        var third = Taken(broker.Take(1000, C));
        broker.Others(A).Should().Be(2);
        SlotMath.Jobs(broker.Others(A) + 1).Should().Be(2);

        second.Dispose();
        third.Dispose();
        broker.Others(A).Should().Be(0);
        SlotMath.Jobs(broker.Others(A) + 1).Should().Be(4);
        first.Dispose();
    }

    [Fact]
    public void D4_Others_DoesNotCountAnEntryWhoseFileIsFree_AndWritesNothing()
    {
        var directory = OpenDirectory();
        new SlotLedger(directory).Write(new SlotBook(7904, [new SlotEntry("heavy-1", 4000, B, Noon)])).Should().BeEmpty();
        var before = LedgerText(directory);

        Broker(2, directory: directory).Others(A).Should().Be(0);

        LedgerText(directory).Should().Be(before);
    }

    [Fact]
    public void D4_Others_WhenTheLedgerCannotBeUsed_IsTheConservativeOne()
    {
        var directory = OpenDirectory();
        File.WriteAllText(Path.Combine(directory.Path, SlotDirectory.LedgerName), "garbage");
        File.SetUnixFileMode(Path.Combine(directory.Path, SlotDirectory.LedgerName), (UnixFileMode)0x180);

        Broker(2, directory: directory).Others(A).Should().Be(1, "unknown means another holder may be there: fewer {jobs}, never more");
    }

    [Fact]
    public void D4_Holders_NamesTheLiveOnes()
    {
        var broker = Broker(2);
        broker.Holders().Should().BeEmpty();
        Taken(broker.Take(1000, A));

        broker.Holders().Should().ContainSingle().Which.Holder.Should().Be(A);
    }

    [Theory]
    [InlineData(HostKind.Windows)]
    [InlineData(HostKind.MacOs)]
    [InlineData(HostKind.Other)]
    public void D4_OnAHostWithNoFlockFamily_TheBrokerAnswersUnsupported_AndMakesNothing(HostKind host)
    {
        var directory = OpenDirectory();
        var broker = Broker(2, host, directory: directory);

        broker.Take(1000, A).Should().BeOfType<SlotAnswer.Unsupported>().Which.Sentence.Should().Contain(host.ToString());
        broker.Peek(1000).Should().BeOfType<SlotAnswer.Unsupported>();
        Directory.GetFileSystemEntries(directory.Path).Should().BeEmpty();
    }

    [Theory]
    [InlineData(HostKind.Linux)]
    [InlineData(HostKind.Wsl)]
    public void D4_LinuxAndWsl_HaveSlots(HostKind host)
    {
        Taken(Broker(2, host).Take(1000, A)).Slot.Should().Be("heavy-0");
    }

    [Fact]
    public void D4_MemInfo_ReadsMemAvailableInMiB_OfARealMeminfoText()
    {
        const string text = "MemTotal:       16384000 kB\nMemFree:         1000000 kB\nMemAvailable:   12345678 kB\nBuffers:           10000 kB\n";

        MemInfo.Parse(text).Should().Be(12345678 / 1024);
        new MemInfo(() => text).AvailableMb().Should().Be(12056);
    }

    [Theory]
    [InlineData("")]
    [InlineData("MemTotal: 5 kB\n")]
    [InlineData("MemAvailable: lots kB\n")]
    [InlineData("MemAvailable: 5 MB\n")]
    [InlineData("MemAvailable: 5\n")]
    [InlineData("MemAvailable: -5 kB\n")]
    [InlineData("MemAvailable: 5 kB extra\n")]
    [InlineData("XMemAvailable: 5000000 kB\n")]
    public void D4_MemInfo_AReadingThatCannotBeMade_IsNull_NeverZero(string text)
    {
        MemInfo.Parse(text).Should().BeNull();
        new MemInfo(() => text).AvailableMb().Should().BeNull();
    }

    [Fact]
    public void D4_MemInfo_AFileThatCannotBeRead_IsNull()
    {
        new MemInfo(() => null).AvailableMb().Should().BeNull();
    }

    [Fact]
    public void D4_MemInfo_HasASeam_ForAFakeReading_AndTheRealOneReadsTheHost()
    {
        MemInfo.Fixed(4321).AvailableMb().Should().Be(4321);
        var level = 100L;
        var moving = MemInfo.Of(() => level);
        moving.AvailableMb().Should().Be(100);
        level = 250;
        moving.AvailableMb().Should().Be(250);

        MemInfo.Real.AvailableMb().Should().BeGreaterThan(0, "this host's /proc/meminfo");
    }
}
