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
}
