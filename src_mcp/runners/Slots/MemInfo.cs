using System.Globalization;

namespace CoaiMcp.Runners.Slots;

/// <summary>
/// <c>MemAvailable</c> of <c>/proc/meminfo</c>, in MiB, behind a seam (epoch 3 E5 section C): the broker asks it once for each take, and a test hands it a fake text, so the memory test is exercised with numbers a test chooses and never with the host's. A reading that cannot be
/// made is <c>null</c> — never a zero that would read as "no memory", and never a guess.
/// </summary>
public sealed class MemInfo(Func<string?> readText)
{
    private const string Key = "MemAvailable:";

    /// <summary>The host's own <c>/proc/meminfo</c>.</summary>
    public static MemInfo Real { get; } = new(ReadHost);

    /// <summary>The reading the product uses unless it is handed another: the host's own. A test run replaces it once, for the whole run, with a fixed one (<c>TestSlotFolder</c>), so no test depends on the memory the machine has at that moment.</summary>
    public static MemInfo Current { get; set; } = Real;

    /// <summary>A fake that always says <paramref name="availableMb"/> MiB are available.</summary>
    public static MemInfo Fixed(long availableMb) => new(() => $"MemTotal:       99999999 kB\nMemAvailable:   {availableMb * 1024} kB\n");

    /// <summary>A fake whose number a test changes between takes.</summary>
    public static MemInfo Of(Func<long> availableMb) => new(() => $"MemAvailable:   {availableMb() * 1024} kB\n");

    /// <summary><c>MemAvailable</c> in MiB (kB divided by 1024, rounded down), or null when the text has none or says it in a unit that is not kB.</summary>
    public long? AvailableMb() => readText() is { } text ? Parse(text) : null;

    /// <summary>The MiB of the <c>MemAvailable:</c> line of a <c>/proc/meminfo</c> text; null for no such line, a value that is not a whole number of kB, or a unit other than kB.</summary>
    internal static long? Parse(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            if (!line.StartsWith(Key, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line[Key.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return parts is [var number, "kB"] && long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var kilobytes) ? kilobytes / 1024 : null;
        }

        return null;
    }

    private static string? ReadHost()
    {
        try
        {
            return File.ReadAllText("/proc/meminfo");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
