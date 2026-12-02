using System.Globalization;

namespace CoaiMcp.Core.Work;

/// <summary>One live reservation of the host-level slot ledger (epoch 3 E5 section C): which heavy slot, how many MiB, which holder (a job id) and since when (UTC).</summary>
public sealed record SlotEntry(string Slot, long Mb, string Holder, DateTimeOffset At);

/// <summary>
/// The ledger as the memory test reads it: the live reservations and the <see cref="CapacityMb"/> taken when the ledger had no live entry. An empty ledger carries no capacity (0 means "none taken"): the
/// next <see cref="SlotMath.Admit"/> reads it fresh.
/// </summary>
public sealed record SlotBook(long CapacityMb, IReadOnlyList<SlotEntry> Entries)
{
    /// <summary>No live entry, no capacity.</summary>
    public static SlotBook Empty { get; } = new(0, []);
}

/// <summary>What <see cref="SlotMath.Admit"/> answered: admitted with the new ledger, or no memory with the line that failed. A closed union.</summary>
public abstract record SlotAdmission
{
    private SlotAdmission()
    {
    }

    /// <summary>The estimate fits both lines; <paramref name="Book"/> is the ledger with the new entry (and the capacity, kept from the first reading).</summary>
    public sealed record Admitted(SlotBook Book) : SlotAdmission;

    /// <summary>The estimate fits neither line one nor line two; <paramref name="Sentence"/> says which and the numbers.</summary>
    public sealed record NoMemory(string Sentence) : SlotAdmission;
}

/// <summary>
/// The arithmetic of the host-level heavy slots (epoch 3 E5 section C), pure: how many slots, whether an estimate fits in the memory, what a job is estimated at and what <c>{jobs}</c> is. Nothing here reads a file, a
/// process or the clock; <c>MemAvailable</c> and the processor count are arguments.
/// </summary>
public static class SlotMath
{
    /// <summary>The setting that picks the count of heavy slots.</summary>
    public const string SettingKey = "COAI_HEAVY_SLOTS";

    /// <summary>The most heavy slots there are (the files <c>heavy-0</c> to <c>heavy-2</c>).</summary>
    public const int MostSlots = 3;

    /// <summary>The ceiling on WSL: the distro's memory is shared with Windows.</summary>
    public const int WslCeiling = 2;

    /// <summary>What line one keeps back from the first reading of <c>MemAvailable</c>.</summary>
    public const long CapacityReserveMb = 4096;

    /// <summary>What line two keeps back from <c>MemAvailable</c> now: the pressure from outside coai.</summary>
    public const long MomentReserveMb = 2048;

    /// <summary>What a coder job adds to its project's memory: the model CLI and its runner.</summary>
    public const long CliReserveMb = 1024;

    /// <summary>
    /// The memory of a project that says no <c>memoryMb</c>. s1 of E5 measures it (<c>RESULTS_s1_two_parallel.md</c>: the fall of <c>MemAvailable</c> in a serial leg, rounded up to 500 and never under 3,000); until that file
    /// sets it higher, this is the floor the spec names.
    /// </summary>
    public const long DefaultProjectMb = 3000;

    /// <summary>The count of heavy slots: the setting <c>auto</c> or a whole number from 1 to 3, and on WSL at most 2. The sentence names the legal values when the setting is not usable (and the count is then 1).</summary>
    public static (int Slots, string Refusal) Count(string? setting, int processors, bool onWsl)
    {
        var ceiling = onWsl ? WslCeiling : MostSlots;
        var text = setting?.Trim() ?? string.Empty;
        if (text.Length == 0 || text.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return (Math.Clamp(processors / 4, 1, ceiling), string.Empty);
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1 || number > MostSlots)
        {
            return (1, $"{SettingKey} is '{Shown(text)}'; it must be auto or a whole number from 1 to {ceiling}{WslNote(onWsl)}");
        }

        return number > ceiling
            ? (1, $"{SettingKey} is '{number}'; on WSL the ceiling is {WslCeiling}, so it must be auto or a whole number from 1 to {WslCeiling}")
            : (number, string.Empty);
    }

    /// <summary>
    /// The memory test of one take, both lines, pure. Line one: the sum of the live reservations plus the estimate is not above the capacity — <c>MemAvailable</c> minus 4,096 MiB read when the ledger had no live entry, and kept
    /// until it is empty again, so the memory a running job already uses is not counted twice. Line two: the estimate is not above <c>MemAvailable</c> now minus 2,048 MiB. Each line holds at its edge (equal passes).
    /// </summary>
    /// <param name="ledger">The live reservations only: the caller dropped the entries of dead holders first.</param>
    /// <param name="entry">The reservation to add; its <see cref="SlotEntry.Mb"/> is the estimate.</param>
    /// <param name="memAvailableMb"><c>MemAvailable</c> now, in MiB.</param>
    public static SlotAdmission Admit(SlotBook ledger, SlotEntry entry, long memAvailableMb)
    {
        var capacity = ledger.Entries.Count == 0 ? memAvailableMb - CapacityReserveMb : ledger.CapacityMb;
        var total = ledger.Entries.Sum(live => live.Mb) + entry.Mb;
        if (total > capacity)
        {
            return new SlotAdmission.NoMemory($"the live reservations ({total - entry.Mb} MiB) and this one ({entry.Mb} MiB) are {total} MiB, above the capacity of {capacity} MiB");
        }

        var room = memAvailableMb - MomentReserveMb;
        if (entry.Mb > room)
        {
            return new SlotAdmission.NoMemory($"this reservation ({entry.Mb} MiB) is above the {room} MiB that is left of the {memAvailableMb} MiB available now after {MomentReserveMb} MiB are kept back");
        }

        return new SlotAdmission.Admitted(new SlotBook(capacity, [.. ledger.Entries, entry]));
    }

    /// <summary><c>{jobs}</c> of a round of checks: 4 when the holder's entry is the only live one (or none is), 2 with another holder.</summary>
    public static int Jobs(int liveEntries) => liveEntries <= 1 ? 4 : 2;

    /// <summary>The estimate of a coder job: the largest <c>memoryMb</c> the projects say (<see cref="DefaultProjectMb"/> when none does) plus <see cref="CliReserveMb"/>.</summary>
    public static long CoderEstimateMb(IEnumerable<int?> projectMemoryMb) => ChecksEstimateMb(projectMemoryMb) + CliReserveMb;

    /// <summary>The estimate of a round of checks alone: the same without the CLI's share.</summary>
    public static long ChecksEstimateMb(IEnumerable<int?> projectMemoryMb) =>
        projectMemoryMb.Where(memory => memory is > 0).Select(memory => (long)memory!.Value).DefaultIfEmpty(DefaultProjectMb).Max();

    private static string WslNote(bool onWsl) => onWsl ? $" (the ceiling on WSL is {WslCeiling})" : string.Empty;

    private static string Shown(string text) => text.Length <= 40 ? text : text[..40] + "…";
}
