namespace CoaiMcp.Tests;

/// <summary>Which of the two legs of the measure a reading belongs to (E5 s1, <c>SPEC.md</c> section A).</summary>
internal enum LegKind
{
    Serial,
    Parallel,
}

/// <summary>
/// What one leg of the measure read: its wall time <c>T</c> in milliseconds, the memory the sampler saw (all in KiB, as <c>/proc/meminfo</c> spells them, so an edge of 3,584 MiB is exact), the change of <c>oom_kill</c>, whether a step ended by the memory ceiling of its unit,
/// whether every job ended <c>succeeded</c> and green, and whether another heavy build ran beside the leg.
/// </summary>
internal sealed record LegMeasure(
    LegKind Kind,
    long WallMs,
    long StartAvailableKiB,
    long LowestAvailableKiB,
    long StartSwapFreeKiB,
    long LowestSwapFreeKiB,
    long OomKillChange,
    bool StepEndedByMemoryCeiling,
    bool EveryJobGreen,
    bool OtherHeavyBuild);

/// <summary>One pair of legs: the serial one and the parallel one.</summary>
internal sealed record LegPair(LegMeasure Serial, LegMeasure Parallel);

/// <summary>The answers the table of <c>SPEC.md</c> section A can give. <see cref="Void"/> decides nothing: the leg is run again.</summary>
internal enum GateAnswer
{
    Go,
    Stop,
    SecondPair,
    Void,
}

/// <summary>An answer, the row of the table that gave it and the number that gave it (the one that missed, on a STOP).</summary>
internal sealed record GateDecision(GateAnswer Answer, string Row, string Reason);

/// <summary>
/// The decision rule of E5 s1 (<c>SPEC.md</c> section A), as ONE pure function written before the run. No clock, no file, no process. Every comparison of a ratio is a cross-multiplication of whole milliseconds, so an edge such as 1.45 is exact.
/// </summary>
internal static class ParallelGateRule
{
    private const long KibPerMib = 1024;

    /// <summary>The start condition of a leg: MemAvailable of 8 GiB or more.</summary>
    internal const long StartMemoryKiB = 8L * 1024 * KibPerMib;

    /// <summary>The first line of "inside the WSL limit": the lowest MemAvailable of a parallel leg, 3,584 MiB or more.</summary>
    internal const long LowestMemoryKiB = 3584 * KibPerMib;

    /// <summary>The room that makes a first pair a GO: the lowest MemAvailable of the parallel leg, 4,608 MiB or more.</summary>
    internal const long GoMemoryKiB = 4608 * KibPerMib;

    /// <summary>The second line: SwapFree falls by 256 MiB at most.</summary>
    internal const long MostSwapFallKiB = 256 * KibPerMib;

    private const string Row1 = "row 1";

    private const string Row2 = "row 2";

    private const string Row3 = "row 3";

    private const string VoidRow = "void";

    /// <summary>The answer of the table, from the pairs measured so far (one, or two when the first asked for it). A void leg anywhere decides nothing.</summary>
    internal static GateDecision Decide(IReadOnlyList<LegPair> pairs)
    {
        if (pairs.Count == 0)
        {
            return new GateDecision(GateAnswer.Void, VoidRow, "no leg was measured");
        }

        if (VoidIn(pairs[0]) is { Length: > 0 } voidFirst)
        {
            return new GateDecision(GateAnswer.Void, VoidRow, voidFirst + ": the leg decides nothing and is run again");
        }

        var first = AfterTheFirstPair(pairs[0]);
        if (pairs.Count == 1 || first.Answer != GateAnswer.SecondPair)
        {
            return first;
        }

        return VoidIn(pairs[1]) is { Length: > 0 } voidSecond
            ? new GateDecision(GateAnswer.Void, VoidRow, voidSecond + ": the leg decides nothing and is run again")
            : AfterTheSecondPair(pairs[0], pairs[1]);
    }

    private static string VoidIn(LegPair pair) => VoidReason(pair.Serial) is { Length: > 0 } serial ? "serial leg: " + serial : VoidReason(pair.Parallel) is { Length: > 0 } parallel ? "parallel leg: " + parallel : string.Empty;

    private static GateDecision AfterTheFirstPair(LegPair pair)
    {
        if (MemoryFailures(pair.Parallel) is { Count: > 0 } failed)
        {
            return new GateDecision(GateAnswer.Stop, Row2, "a memory line failed in the parallel leg: " + string.Join("; ", failed));
        }

        if (Under(pair.Serial.WallMs, pair.Parallel.WallMs, 1150))
        {
            return new GateDecision(GateAnswer.Stop, Row2, $"the speed-up {Shown(Speedup(pair.Serial.WallMs, pair.Parallel.WallMs))} is under 1.15");
        }

        if (!Under(pair.Serial.WallMs, pair.Parallel.WallMs, 1450) && pair.Parallel.LowestAvailableKiB >= GoMemoryKiB)
        {
            return new GateDecision(GateAnswer.Go, Row1, $"the speed-up {Shown(Speedup(pair.Serial.WallMs, pair.Parallel.WallMs))} is 1.45 or more and the lowest MemAvailable {pair.Parallel.LowestAvailableKiB / KibPerMib} MiB is 4,608 MiB or more");
        }

        return new GateDecision(GateAnswer.SecondPair, Row3, $"the speed-up {Shown(Speedup(pair.Serial.WallMs, pair.Parallel.WallMs))} is 1.15 or more, but the first pair is not a GO (speed-up 1.45 and 4,608 MiB are both needed)");
    }

    private static GateDecision AfterTheSecondPair(LegPair first, LegPair second)
    {
        var failed = MemoryFailures(first.Parallel).Concat(MemoryFailures(second.Parallel)).ToArray();
        if (failed.Length > 0)
        {
            return new GateDecision(GateAnswer.Stop, Row3, "a memory line failed in a parallel leg: " + string.Join("; ", failed));
        }

        var bestSerial = Math.Min(first.Serial.WallMs, second.Serial.WallMs);
        var worstParallel = Math.Max(first.Parallel.WallMs, second.Parallel.WallMs);
        var ratio = Speedup(bestSerial, worstParallel);

        return Under(bestSerial, worstParallel, 1300)
            ? new GateDecision(GateAnswer.Stop, Row3, $"min(T(S)) / max(T(P)) = {bestSerial} / {worstParallel} = {Shown(ratio)} is under 1.30")
            : new GateDecision(GateAnswer.Go, Row3, $"min(T(S)) / max(T(P)) = {bestSerial} / {worstParallel} = {Shown(ratio)} is 1.30 or more and the memory lines hold in both parallel legs");
    }

    /// <summary>A speed-up as it is written beside a verdict: cut, never rounded, to three decimals, so that 1.14999 is not written as the 1.15 it is under.</summary>
    internal static string Shown(decimal speedup) => (Math.Truncate(speedup * 1000m) / 1000m).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Whether <c>serialMs / parallelMs</c> is under <c>thousandths / 1000</c>, exactly.</summary>
    private static bool Under(long serialMs, long parallelMs, long thousandths) => serialMs * 1000 < parallelMs * thousandths;

    /// <summary>Why the leg decides nothing, or empty when it counts: MemAvailable under 8 GiB at its start, a job that is not succeeded and green, or another heavy build beside it.</summary>
    internal static string VoidReason(LegMeasure leg)
    {
        var reasons = new List<string>();
        if (leg.StartAvailableKiB < StartMemoryKiB)
        {
            reasons.Add($"MemAvailable was {leg.StartAvailableKiB / KibPerMib} MiB at the start, under 8 GiB");
        }

        if (!leg.EveryJobGreen)
        {
            reasons.Add("a job was not succeeded and green");
        }

        if (leg.OtherHeavyBuild)
        {
            reasons.Add("another heavy build ran beside the leg");
        }

        return string.Join("; ", reasons);
    }

    /// <summary>The lines of "inside the WSL limit" that a PARALLEL leg broke: the lowest MemAvailable, the fall of SwapFree, a change of oom_kill, a step ended by its memory ceiling. Empty when every line holds.</summary>
    internal static IReadOnlyList<string> MemoryFailures(LegMeasure parallel)
    {
        var failed = new List<string>();
        if (parallel.LowestAvailableKiB < LowestMemoryKiB)
        {
            failed.Add($"the lowest MemAvailable {parallel.LowestAvailableKiB / KibPerMib} MiB is under 3,584 MiB");
        }

        if (parallel.StartSwapFreeKiB - parallel.LowestSwapFreeKiB > MostSwapFallKiB)
        {
            failed.Add($"SwapFree fell by {(parallel.StartSwapFreeKiB - parallel.LowestSwapFreeKiB) / KibPerMib} MiB, more than 256 MiB");
        }

        if (parallel.OomKillChange != 0)
        {
            failed.Add($"oom_kill changed by {parallel.OomKillChange}");
        }

        if (parallel.StepEndedByMemoryCeiling)
        {
            failed.Add("a step ended by the memory ceiling of its unit");
        }

        return failed;
    }

    /// <summary>The speed-up <c>T(S) / T(P)</c> (a parallel time of zero is not a measurement: the answer is zero, and a leg that took no time is void in any case).</summary>
    internal static decimal Speedup(long serialMs, long parallelMs) => parallelMs <= 0 ? 0m : (decimal)serialMs / parallelMs;

    /// <summary>The number the plan asks for beside the gate and that is NOT a gate: <c>T(S) / (T(P) + one round of checks alone)</c>, the second task's candidate round being one more round of checks run alone.</summary>
    internal static decimal EndToEndSpeedup(long serialMs, long parallelMs, long oneRoundMs) => Speedup(serialMs, parallelMs + oneRoundMs);

    /// <summary>The memory estimate of a job with no <c>memoryMb</c>: the fall of MemAvailable in a serial leg (its start minus its lowest value), rounded up to 500 MiB, and never under 3,000.</summary>
    internal static int MemoryEstimateMiB(LegMeasure serial)
    {
        var fallKiB = Math.Max(0, serial.StartAvailableKiB - serial.LowestAvailableKiB);
        var fallMiB = (fallKiB + KibPerMib - 1) / KibPerMib;

        return (int)Math.Max(3000, (fallMiB + 499) / 500 * 500);
    }

    /// <summary>Whether a step's exit code is the kernel's kill (SIGKILL: 137 as a shell says it, -9 as a runtime does), which is how a unit's <c>MemoryMax</c> with <c>MemorySwapMax=0</c> ends a process.</summary>
    internal static bool EndedByMemoryCeiling(int exitCode) => exitCode is 137 or -9;

    /// <summary><c>MemAvailable</c> of <c>/proc/meminfo</c>, in KiB; false when the name is not there or has no number.</summary>
    internal static bool TryMemAvailableKiB(string meminfo, out long kib) => TryNamed(meminfo, "MemAvailable:", out kib);

    /// <summary><c>SwapFree</c> of <c>/proc/meminfo</c>, in KiB; false when the name is not there or has no number.</summary>
    internal static bool TrySwapFreeKiB(string meminfo, out long kib) => TryNamed(meminfo, "SwapFree:", out kib);

    /// <summary><c>oom_kill</c> of <c>/proc/vmstat</c>; false when the counter is not there (an older kernel) or has no number.</summary>
    internal static bool TryOomKill(string vmstat, out long count) => TryNamed(vmstat, "oom_kill", out count);

    private static bool TryNamed(string text, string name, out long value)
    {
        value = 0;
        foreach (var line in text.Split('\n'))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[0] == name)
            {
                return long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value);
            }
        }

        return false;
    }
}
