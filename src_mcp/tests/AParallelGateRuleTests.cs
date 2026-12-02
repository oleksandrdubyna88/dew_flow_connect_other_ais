using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s1 t1, DoD d1 (scenario M3, and M2 for the void leg): the decision rule of <c>v2/epoch-3/e5-work-scheduler/SPEC.md</c> section A is ONE pure function, <see cref="ParallelGateRule"/>, and this class names each row of its table and each edge
/// (speed-up 1.15, 1.30 and 1.45; lowest MemAvailable 3,584 and 4,608 MiB; a fall of SwapFree of 256 MiB; a change of oom_kill; a step ended by its memory ceiling). The numbers are the plan's own, written here as numbers, never read from the function.
/// </summary>
public sealed class AParallelGateRuleTests
{
    private const long Mib = 1024;

    /// <summary>A leg that is fine in every line; a test changes the one line it is about.</summary>
    private static LegMeasure Leg(LegKind kind, long wallMs, long lowestMiB = 6000, long startMiB = 12000, long swapFallKiB = 0, long oom = 0, bool ceiling = false, bool green = true, bool other = false) =>
        new(kind, wallMs, startMiB * Mib, lowestMiB * Mib, 4096 * Mib, (4096 * Mib) - swapFallKiB, oom, ceiling, green, other);

    private static LegPair Pair(long serialMs, long parallelMs, long lowestMiB = 6000, long swapFallKiB = 0, long oom = 0, bool ceiling = false) =>
        new(Leg(LegKind.Serial, serialMs), Leg(LegKind.Parallel, parallelMs, lowestMiB, swapFallKiB: swapFallKiB, oom: oom, ceiling: ceiling));

    private static GateDecision One(LegPair pair) => ParallelGateRule.Decide([pair]);

    private static GateDecision Two(LegPair first, LegPair second) => ParallelGateRule.Decide([first, second]);

    // ---- row 1: GO after the first pair ----

    [Fact]
    public void Row1_ASpeedupOf145AndFreeMemoryOf4608_IsGo_AtTheEdge() =>
        One(Pair(145_000, 100_000, lowestMiB: 4608)).Should().Be(new GateDecision(GateAnswer.Go, "row 1", One(Pair(145_000, 100_000, lowestMiB: 4608)).Reason));

    [Fact]
    public void Row1_JustUnder145_IsNotGo_ItAsksForASecondPair() =>
        One(Pair(144_999, 100_000, lowestMiB: 6000)).Answer.Should().Be(GateAnswer.SecondPair);

    [Fact]
    public void Row1_JustUnder4608MiBFree_IsNotGo_ItAsksForASecondPair() =>
        One(Pair(300_000, 100_000, lowestMiB: 4607)).Answer.Should().Be(GateAnswer.SecondPair);

    [Fact]
    public void Row1_AFarBetterSpeedupDoesNotBuyBackALowMemory_4607IsNotGoAndNotStop() =>
        One(Pair(1_000_000, 100_000, lowestMiB: 3584)).Answer.Should().Be(GateAnswer.SecondPair);

    // ---- row 2: STOP after the first pair ----

    [Fact]
    public void Row2_ASpeedupJustUnder115_IsStop_AndTheReasonNamesTheNumberThatMissed()
    {
        var decision = One(Pair(114_999, 100_000));

        decision.Answer.Should().Be(GateAnswer.Stop);
        decision.Row.Should().Be("row 2");
        decision.Reason.Should().Contain("1.149").And.Contain("1.15");
    }

    [Fact]
    public void Row3_ASpeedupOfExactly115_IsNotUnder115_ItAsksForASecondPair() =>
        One(Pair(115_000, 100_000)).Answer.Should().Be(GateAnswer.SecondPair);

    [Fact]
    public void Row2_AParallelLegSlowerThanTheSerialOne_IsStop() =>
        One(Pair(100_000, 130_000)).Answer.Should().Be(GateAnswer.Stop);

    [Theory]
    [InlineData(3583)]
    [InlineData(0)]
    public void Row2_ALowestMemAvailableUnder3584_IsStop_WhateverTheSpeedup(long lowestMiB)
    {
        var decision = One(Pair(1_000_000, 100_000, lowestMiB: lowestMiB));

        decision.Answer.Should().Be(GateAnswer.Stop);
        decision.Reason.Should().Contain("3,584");
    }

    [Fact]
    public void Row3_ALowestMemAvailableOfExactly3584_HoldsTheLine_ItIsNotStop() =>
        One(Pair(145_000, 100_000, lowestMiB: 3584)).Answer.Should().Be(GateAnswer.SecondPair);

    [Fact]
    public void Row2_ASwapFreeFallOf257MiB_IsStop_AndOneOfExactly256MiB_Holds()
    {
        One(Pair(200_000, 100_000, lowestMiB: 6000, swapFallKiB: (256 * Mib) + 1)).Answer.Should().Be(GateAnswer.Stop);
        One(Pair(200_000, 100_000, lowestMiB: 6000, swapFallKiB: 256 * Mib)).Answer.Should().Be(GateAnswer.Go);
    }

    [Fact]
    public void Row2_AChangeOfOomKill_IsStop() =>
        One(Pair(200_000, 100_000, oom: 1)).Answer.Should().Be(GateAnswer.Stop);

    [Fact]
    public void Row2_AStepEndedByItsMemoryCeiling_IsStop() =>
        One(Pair(200_000, 100_000, ceiling: true)).Answer.Should().Be(GateAnswer.Stop);

    [Fact]
    public void Row2_AMemoryLineOfTheSerialLegIsNotAParallelLine_OnlyTheParallelLegIsJudgedForMemory() =>
        One(new LegPair(Leg(LegKind.Serial, 200_000, lowestMiB: 100, swapFallKiB: 4096 * Mib), Leg(LegKind.Parallel, 100_000))).Answer.Should().Be(GateAnswer.Go);

    // ---- row 3: the second pair ----

    [Fact]
    public void SecondPair_GoesOnlyWhenTheBestSerialOverTheWorstParallelIs130_AtTheEdge()
    {
        // min(S) = 130,000 and max(P) = 100,000: exactly 1.30.
        Two(Pair(140_000, 100_000), Pair(130_000, 90_000)).Answer.Should().Be(GateAnswer.Go);
        Two(Pair(140_000, 100_000), Pair(129_999, 90_000)).Answer.Should().Be(GateAnswer.Stop);
        Two(Pair(140_000, 100_001), Pair(130_000, 90_000)).Answer.Should().Be(GateAnswer.Stop);
    }

    [Fact]
    public void SecondPair_UsesTheWorsePairingNotTheAverage()
    {
        // The first pair alone says 1.40 and the second 1.45 (an average of 1.425), the worse pairing is min(S) / max(P) = 138,000 / 100,000 = 1.38, so GO; with max(P) = 107,000 it is 1.29 and the answer is STOP.
        Two(Pair(140_000, 100_000), Pair(138_000, 95_000)).Answer.Should().Be(GateAnswer.Go);
        Two(Pair(140_000, 107_000), Pair(138_000, 95_000)).Answer.Should().Be(GateAnswer.Stop);
    }

    [Fact]
    public void SecondPair_AMemoryLineThatFailsInEitherParallelLeg_IsStop_WhateverTheRatio()
    {
        var good = Pair(145_000, 100_000, lowestMiB: 6000);
        var low = Pair(145_000, 100_000, lowestMiB: 3583);
        var oomPair = Pair(145_000, 100_000, oom: 2);

        Two(Pair(144_000, 100_000), low).Answer.Should().Be(GateAnswer.Stop);
        Two(Pair(144_000, 100_000, swapFallKiB: (256 * Mib) + 1), good).Answer.Should().Be(GateAnswer.Stop);
        Two(Pair(144_000, 100_000), oomPair).Answer.Should().Be(GateAnswer.Stop);
    }

    [Fact]
    public void SecondPair_Needs3584ButNotThe4608OfRow1()
    {
        // The first pair asked for a second one (1.40 is under 1.45); the second pair's lowest MemAvailable of 3,584 holds the line; the worse pairing is 1.30 or more.
        Two(Pair(140_000, 100_000, lowestMiB: 5000), Pair(140_000, 100_000, lowestMiB: 3584)).Answer.Should().Be(GateAnswer.Go);
    }

    [Fact]
    public void ADecisionOfTheFirstPairStands_ASecondPairThatWasNotAskedForChangesNothing()
    {
        Two(Pair(114_999, 100_000), Pair(300_000, 100_000)).Answer.Should().Be(GateAnswer.Stop);
        Two(Pair(145_000, 100_000, lowestMiB: 4608), Pair(100_000, 100_000)).Answer.Should().Be(GateAnswer.Go);
    }

    // ---- M2: a void leg decides nothing ----

    [Fact]
    public void AStartUnder8GiB_IsVoid_AndTheEdgeIs8192MiB()
    {
        ParallelGateRule.VoidReason(Leg(LegKind.Serial, 100_000, startMiB: 8191)).Should().Contain("8 GiB");
        ParallelGateRule.VoidReason(Leg(LegKind.Serial, 100_000, startMiB: 8192)).Should().BeEmpty();
    }

    [Fact]
    public void AJobThatIsNotGreen_IsVoid() =>
        ParallelGateRule.VoidReason(Leg(LegKind.Parallel, 100_000, green: false)).Should().Contain("not succeeded and green");

    [Fact]
    public void AnotherHeavyBuildBesideTheLeg_IsVoid() =>
        ParallelGateRule.VoidReason(Leg(LegKind.Parallel, 100_000, other: true)).Should().Contain("heavy build");

    [Fact]
    public void AVoidLegDecidesNothing_NotEvenAStopThatItsOwnNumbersWouldGive()
    {
        var voidParallel = new LegPair(Leg(LegKind.Serial, 100_000), Leg(LegKind.Parallel, 100_000, lowestMiB: 100, green: false));
        var voidSerial = new LegPair(Leg(LegKind.Serial, 100_000, startMiB: 4000), Leg(LegKind.Parallel, 100_000));

        One(voidParallel).Answer.Should().Be(GateAnswer.Void);
        One(voidSerial).Answer.Should().Be(GateAnswer.Void);
        One(voidParallel).Row.Should().Be("void");
        Two(Pair(145_000, 100_000, lowestMiB: 4608), voidParallel).Answer.Should().Be(GateAnswer.Go, "the first pair decided alone, so the second was never asked for");
    }

    [Fact]
    public void NoLegAtAll_IsVoid_NotAGo() =>
        ParallelGateRule.Decide([]).Answer.Should().Be(GateAnswer.Void);

    [Fact]
    public void AVoidLegInTheSecondPair_DecidesNothing() =>
        Two(Pair(140_000, 100_000), new LegPair(Leg(LegKind.Serial, 140_000), Leg(LegKind.Parallel, 100_000, other: true))).Answer.Should().Be(GateAnswer.Void);

    // ---- the numbers that are stated beside the verdict ----

    [Fact]
    public void TheSpeedupIsTheSerialTimeOverTheParallelTime_ToTwoDecimals()
    {
        ParallelGateRule.Speedup(145_000, 100_000).Should().Be(1.45m);
        ParallelGateRule.Speedup(100_000, 100_000).Should().Be(1.00m);
        Math.Round(ParallelGateRule.Speedup(1_620_000, 1_000_000), 2).Should().Be(1.62m);
    }

    [Fact]
    public void TheEndToEndNumber_IsTheSerialTimeOverTheParallelTimePlusOneRoundOfChecksAlone()
    {
        ParallelGateRule.EndToEndSpeedup(1_500_000, 1_000_000, 500_000).Should().Be(1.00m);
        ParallelGateRule.EndToEndSpeedup(2_000_000, 1_000_000, 1_000_000).Should().Be(1.00m);
        ParallelGateRule.EndToEndSpeedup(1_800_000, 1_000_000, 200_000).Should().Be(1.50m);
    }

    [Theory]
    [InlineData(0L, 3000)]
    [InlineData(2999L, 3000)]
    [InlineData(3000L, 3000)]
    [InlineData(3001L, 3500)]
    [InlineData(3500L, 3500)]
    [InlineData(3501L, 4000)]
    [InlineData(6700L, 7000)]
    public void TheMemoryEstimate_IsTheFallOfMemAvailableInTheSerialLeg_RoundedUpTo500_AndNeverUnder3000(long fallMiB, int expected)
    {
        var serial = Leg(LegKind.Serial, 100_000, lowestMiB: 12000 - fallMiB, startMiB: 12000);

        ParallelGateRule.MemoryEstimateMiB(serial).Should().Be(expected);
    }

    [Fact]
    public void AFallOfAFractionOfAMiB_RoundsUp()
    {
        var serial = new LegMeasure(LegKind.Serial, 1, 12000 * Mib, (12000 * Mib) - (3000 * Mib) - 1, 0, 0, 0, false, true, false);

        ParallelGateRule.MemoryEstimateMiB(serial).Should().Be(3500);
    }

    [Theory]
    [InlineData(137, true)]
    [InlineData(-9, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(143, false)]
    public void AStepKilledByTheKernelIsOneThatEndedByItsMemoryCeiling(int exitCode, bool ceiling) =>
        ParallelGateRule.EndedByMemoryCeiling(exitCode).Should().Be(ceiling);

    // ---- the readings of /proc ----

    [Fact]
    public void TheReadingsOfProc_AreFoundByTheirNames_AndAMissingNameIsNotZero()
    {
        const string meminfo = "MemTotal:       16377000 kB\nMemFree:         2000000 kB\nMemAvailable:   11868644 kB\nSwapTotal:       4194304 kB\nSwapFree:        4190000 kB\n";
        const string vmstat = "nr_free_pages 1\noom_kill 7\npgfault 99\n";

        ParallelGateRule.TryMemAvailableKiB(meminfo, out var available).Should().BeTrue();
        available.Should().Be(11_868_644);
        ParallelGateRule.TrySwapFreeKiB(meminfo, out var swap).Should().BeTrue();
        swap.Should().Be(4_190_000);
        ParallelGateRule.TryOomKill(vmstat, out var oom).Should().BeTrue();
        oom.Should().Be(7);
        ParallelGateRule.TryMemAvailableKiB("MemTotal: 1 kB\n", out _).Should().BeFalse();
        ParallelGateRule.TrySwapFreeKiB(string.Empty, out _).Should().BeFalse();
        ParallelGateRule.TryOomKill("oom_kill_x 3\n", out _).Should().BeFalse("a name that only starts like the one asked for is another counter");
        ParallelGateRule.TryOomKill("oom_kill abc\n", out _).Should().BeFalse();
    }
}
