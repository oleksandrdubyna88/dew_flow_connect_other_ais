using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t2 — <see cref="SlotMath"/>, the pure arithmetic of the host-level heavy slots: the count with the WSL ceiling (S7), the two lines of the memory test (S3, S6), <c>{jobs}</c> (S8) and the estimate of a job.
/// No file, no process and no clock: every number is an argument.
/// </summary>
public sealed class ASlotMathTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static SlotEntry Entry(string slot, long mb, string holder = "r20261130120000-aaaaaaaa") => new(slot, mb, holder, Noon);

    private static SlotBook Book(long capacity, params SlotEntry[] entries) => new(capacity, entries);

    // ---------- d1: the count ----------

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    [InlineData(11, 2)]
    [InlineData(12, 3)]
    [InlineData(14, 3)]
    [InlineData(64, 3)]
    [InlineData(0, 1)]
    public void Auto_IsTheProcessorsOverFour_ClampedFromOneToThree(int processors, int expected)
    {
        SlotMath.Count("auto", processors, onWsl: false).Should().Be((expected, string.Empty));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AUTO")]
    [InlineData(" auto ")]
    public void ASettingThatIsNotSet_IsAuto(string? setting)
    {
        SlotMath.Count(setting, 14, onWsl: false).Should().Be((3, string.Empty));
    }

    [Theory]
    [InlineData(8, 2)]
    [InlineData(12, 2)]
    [InlineData(14, 2)]
    [InlineData(64, 2)]
    [InlineData(4, 1)]
    public void S7_OnWsl_AutoIsTwoAtMost(int processors, int expected)
    {
        SlotMath.Count("auto", processors, onWsl: true).Should().Be((expected, string.Empty));
        SlotMath.Count(null, processors, onWsl: true).Should().Be((expected, string.Empty));
    }

    [Theory]
    [InlineData("1", false, 1)]
    [InlineData("2", false, 2)]
    [InlineData("3", false, 3)]
    [InlineData("1", true, 1)]
    [InlineData("2", true, 2)]
    public void AWholeNumberInRange_IsTheCount(string setting, bool onWsl, int expected)
    {
        SlotMath.Count(setting, 14, onWsl).Should().Be((expected, string.Empty));
    }

    [Fact]
    public void S7_OnWsl_ThreeIsRefused_WithTheCeilingInTheSentence()
    {
        var (slots, refusal) = SlotMath.Count("3", 14, onWsl: true);

        refusal.Should().Contain("COAI_HEAVY_SLOTS").And.Contain("'3'").And.Contain("WSL").And.Contain("ceiling is 2").And.Contain("1 to 2");
        slots.Should().Be(1, "a refused setting carries the safe count, never a guess of the person's intent");
    }

    [Theory]
    [InlineData("0", false, "1 to 3")]
    [InlineData("4", false, "1 to 3")]
    [InlineData("-1", false, "1 to 3")]
    [InlineData("two", false, "1 to 3")]
    [InlineData("1.5", false, "1 to 3")]
    [InlineData("2 slots", false, "1 to 3")]
    [InlineData("+2", false, "1 to 3")]
    [InlineData("99999999999", false, "1 to 3")]
    [InlineData("0", true, "1 to 2")]
    [InlineData("4", true, "1 to 2")]
    [InlineData("two", true, "1 to 2")]
    public void AnyOtherText_IsRefused_NamingTheLegalValues(string setting, bool onWsl, string legal)
    {
        var (_, refusal) = SlotMath.Count(setting, 14, onWsl);

        refusal.Should().Contain("COAI_HEAVY_SLOTS").And.Contain("auto").And.Contain(legal);
        refusal.Should().Contain($"'{setting}'", "the sentence says what was read");
    }

    [Fact]
    public void ALongBadSetting_IsShownCut()
    {
        var (_, refusal) = SlotMath.Count(new string('x', 500), 14, onWsl: false);

        refusal.Length.Should().BeLessThan(200);
    }

    // ---------- d2: the memory test ----------

    [Fact]
    public void S6_TheFirstTake_ReadsTheCapacity_FromMemAvailableLessFourGiB()
    {
        var result = SlotMath.Admit(SlotBook.Empty, Entry("heavy-0", 4000), memAvailableMb: 12_000);

        var admitted = result.Should().BeOfType<SlotAdmission.Admitted>().Subject;
        admitted.Book.CapacityMb.Should().Be(12_000 - 4096);
        admitted.Book.Entries.Should().ContainSingle().Which.Should().Be(Entry("heavy-0", 4000));
    }

    [Fact]
    public void S6_ASecondJob_IsNotRefusedBecauseOfTheMemoryTheFirstOneUses()
    {
        var first = SlotMath.Admit(SlotBook.Empty, Entry("heavy-0", 4000, "r20261130120000-aaaaaaaa"), memAvailableMb: 12_000)
            .Should().BeOfType<SlotAdmission.Admitted>().Subject.Book;

        // The first job now uses its 4,000 MiB: MemAvailable has fallen by that much. A capacity read AGAIN would be 8,000 - 4,096 = 3,904 and refuse the second; the kept capacity is 7,904.
        var second = SlotMath.Admit(first, Entry("heavy-1", 3500, "r20261130120001-bbbbbbbb"), memAvailableMb: 8000);

        var admitted = second.Should().BeOfType<SlotAdmission.Admitted>().Subject;
        admitted.Book.CapacityMb.Should().Be(7904, "the capacity is kept while an entry is live");
        admitted.Book.Entries.Select(entry => entry.Slot).Should().Equal("heavy-0", "heavy-1");
    }

    [Fact]
    public void S6_TheCapacity_IsReadAgain_WhenTheLedgerIsEmptyAgain()
    {
        var kept = Book(7904, Entry("heavy-0", 4000));
        var emptied = SlotBook.Empty;

        var result = SlotMath.Admit(emptied, Entry("heavy-0", 1000), memAvailableMb: 20_000);

        result.Should().BeOfType<SlotAdmission.Admitted>().Which.Book.CapacityMb.Should().Be(20_000 - 4096);
        kept.CapacityMb.Should().Be(7904, "the old ledger is a value; nothing changed it");
    }

    [Fact]
    public void S3_LineOne_HoldsAtItsEdge_AndRefusesOneMiBOver()
    {
        // capacity 6,000; one live entry of 3,000.
        var book = Book(6000, Entry("heavy-0", 3000));

        SlotMath.Admit(book, Entry("heavy-1", 3000), memAvailableMb: 100_000).Should().BeOfType<SlotAdmission.Admitted>("3,000 + 3,000 = the capacity, and equal passes");

        var over = SlotMath.Admit(book, Entry("heavy-1", 3001), memAvailableMb: 100_000);

        over.Should().BeOfType<SlotAdmission.NoMemory>().Which.Sentence.Should().Contain("capacity of 6000 MiB").And.Contain("6001");
    }

    [Fact]
    public void S3_LineOne_CountsEveryLiveReservation()
    {
        var book = Book(9000, Entry("heavy-0", 3000), Entry("heavy-1", 3000));

        SlotMath.Admit(book, Entry("heavy-2", 3000), memAvailableMb: 100_000).Should().BeOfType<SlotAdmission.Admitted>();
        SlotMath.Admit(book, Entry("heavy-2", 3001), memAvailableMb: 100_000).Should().BeOfType<SlotAdmission.NoMemory>();
    }

    [Fact]
    public void S3_LineTwo_HoldsAtItsEdge_AndRefusesOneMiBOver()
    {
        // The ledger is empty, so line one has room (capacity = 10,000 - 4,096 = 5,904); line two is estimate <= MemAvailable now - 2,048.
        SlotMath.Admit(SlotBook.Empty, Entry("heavy-0", 5904), memAvailableMb: 10_000).Should().BeOfType<SlotAdmission.Admitted>("5,904 = capacity and 5,904 <= 7,952");

        // A kept, large capacity makes line one pass while the moment's memory is low: only line two can refuse.
        var book = Book(50_000, Entry("heavy-0", 1000));
        SlotMath.Admit(book, Entry("heavy-1", 2000), memAvailableMb: 4048).Should().BeOfType<SlotAdmission.Admitted>("2,000 = 4,048 - 2,048");

        var refused = SlotMath.Admit(book, Entry("heavy-1", 2001), memAvailableMb: 4048);

        refused.Should().BeOfType<SlotAdmission.NoMemory>().Which.Sentence.Should().Contain("2001").And.Contain("2000").And.Contain("4048");
    }

    [Fact]
    public void S3_AStartThatFitsTheSlotsButNotTheMemory_IsRefused_ByEitherLine()
    {
        SlotMath.Admit(SlotBook.Empty, Entry("heavy-0", 4000), memAvailableMb: 7000).Should().BeOfType<SlotAdmission.NoMemory>("capacity 2,904 is below 4,000");
        SlotMath.Admit(SlotBook.Empty, Entry("heavy-0", 3000), memAvailableMb: 3000).Should().BeOfType<SlotAdmission.NoMemory>("capacity is negative");
    }

    [Fact]
    public void AnAdmission_DoesNotChangeTheLedgerItWasGiven()
    {
        var book = Book(10_000, Entry("heavy-0", 1000));

        _ = SlotMath.Admit(book, Entry("heavy-1", 1000), memAvailableMb: 50_000);

        book.Entries.Should().ContainSingle();
    }

    [Fact]
    public void ARefusedAdmission_ChangesNothing()
    {
        var book = Book(1000, Entry("heavy-0", 900));

        SlotMath.Admit(book, Entry("heavy-1", 900), memAvailableMb: 50_000).Should().BeOfType<SlotAdmission.NoMemory>();

        book.Entries.Should().ContainSingle();
        book.CapacityMb.Should().Be(1000);
    }

    // ---------- d3: {jobs} and the estimate ----------

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 4)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void S8_Jobs_IsFourAlone_AndTwoWithAnotherHolder(int liveEntries, int expected)
    {
        SlotMath.Jobs(liveEntries).Should().Be(expected);
    }

    [Fact]
    public void TheEstimateOfACoderJob_IsTheLargestMemoryMbPlusTheCliShare()
    {
        SlotMath.CoderEstimateMb([3000, 5000, null, 4000]).Should().Be(5000 + 1024);
        SlotMath.CoderEstimateMb([2000]).Should().Be(2000 + 1024, "a project that says less than the default is believed");
    }

    [Fact]
    public void TheEstimateOfARoundOfChecksAlone_IsTheSameWithoutTheCliShare()
    {
        SlotMath.ChecksEstimateMb([3000, 5000, null]).Should().Be(5000);
        SlotMath.ChecksEstimateMb([2000]).Should().Be(2000);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0 })]
    public void WhenNoProjectSaysMemoryMb_TheNamedConstantIsUsed(int[] stated)
    {
        IEnumerable<int?> projects = [.. stated.Select(memory => (int?)memory), null, null];

        SlotMath.ChecksEstimateMb(projects).Should().Be(SlotMath.DefaultProjectMb);
        SlotMath.CoderEstimateMb(projects).Should().Be(SlotMath.DefaultProjectMb + SlotMath.CliReserveMb);
        SlotMath.ChecksEstimateMb([]).Should().Be(SlotMath.DefaultProjectMb);
    }

    [Fact]
    public void TheConstants_AreTheSpecsNumbers()
    {
        SlotMath.CapacityReserveMb.Should().Be(4096);
        SlotMath.MomentReserveMb.Should().Be(2048);
        SlotMath.CliReserveMb.Should().Be(1024);
        SlotMath.DefaultProjectMb.Should().BeGreaterThanOrEqualTo(3000, "the spec: the value of RESULTS_s1_two_parallel.md, 3,000 at least");
        SlotMath.MostSlots.Should().Be(3);
        SlotMath.WslCeiling.Should().Be(2);
    }
}
