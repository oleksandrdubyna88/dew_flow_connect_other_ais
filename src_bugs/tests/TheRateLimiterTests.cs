using System.Globalization;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The sliding window: per key, exactly the limit inside a minute, and safe under a real race.
/// </summary>
/// <remarks>
/// <para>A frozen clock, so "a minute later" is an assignment and not a wait. The two racing tests
/// use THREADS released by a barrier, not tasks — a race a scheduler may serialise proves
/// nothing, and the finding this answers was eleven simultaneous requests all reading one window
/// and all passing a limit of ten.</para>
/// <para>Their teeth are proved by replacing the limiter's compare-and-swap with a plain write:
/// with the lost update back in, the first race over-admits and goes red.</para>
/// </remarks>
public sealed class TheRateLimiterTests
{
    private static readonly DateTimeOffset T0 = new(2026, 9, 17, 10, 0, 0, TimeSpan.Zero);

    private static readonly LimiterSubject Key = LimiterSubject.Contributor(new KeyId("key-1"));

    private static RatePerMinute Rate(int perMinute) =>
        ((RatePerMinute.Parsed.Rate)RatePerMinute.Parse(perMinute.ToString(CultureInfo.InvariantCulture))).Value;

    private static (RateLimiter Limiter, FrozenClock Clock) At(int limit)
    {
        var clock = new FrozenClock(T0);

        return (new RateLimiter(Rate(limit), clock), clock);
    }

    [Fact]
    public void ASlotOpensWhenTheOldestStampLeavesTheWindow()
    {
        var (limiter, clock) = At(2);
        limiter.Admit(Key).Admitted.Should().BeTrue();
        clock.Advance(TimeSpan.FromSeconds(30));
        limiter.Admit(Key).Admitted.Should().BeTrue();

        clock.Set(T0 + TimeSpan.FromSeconds(59));
        var still = limiter.Admit(Key);
        still.Admitted.Should().BeFalse("both stamps are inside the window");
        still.RetryAfterSeconds.Should().Be(1, "the first stamp leaves in one second, rounded up");

        clock.Set(T0 + TimeSpan.FromSeconds(60) + TimeSpan.FromMilliseconds(1));
        limiter.Admit(Key).Admitted.Should().BeTrue("the first stamp has left the window");

        var again = limiter.Admit(Key);
        again.Admitted.Should().BeFalse("the T0+30 stamp and the new one fill it");
        again.RetryAfterSeconds.Should().Be(30, "the T0+30 stamp leaves at T0+90, thirty seconds on");
    }

    /// <summary>
    /// N requests racing for L slots: exactly L are admitted, every time.
    /// </summary>
    /// <remarks>
    /// Sixty-four threads released together against a limit of ten, twenty-five rounds. A lost
    /// update — two requests reading one window and both installing their own — would admit more
    /// than ten on some round, which is the defect the compare-and-swap exists to prevent.
    /// </remarks>
    [Fact]
    public void NRequestsRacingForLSlots_ExactlyLAreAdmitted()
    {
        const int Limit = 10;
        const int Racers = 64;
        const int Rounds = 25;
        var (limiter, clock) = At(Limit);

        for (var round = 0; round < Rounds; round++)
        {
            var admitted = Race(Racers, () => limiter.Admit(Key).Admitted);

            admitted.Should().Be(
                Limit, $"round {round}: {Racers} simultaneous requests against a limit of {Limit}");
            limiter.StampsOf(Key).Should().Be(Limit, "and the window holds exactly the stamps it granted");

            clock.Advance(TimeSpan.FromSeconds(61));
            limiter.Sweep().Should().Be(1);
        }
    }

    /// <summary>Runs <paramref name="attempt"/> on that many threads released at once; answers how many said yes.</summary>
    private static int Race(int threads, Func<bool> attempt, Action? alongside = null)
    {
        var admitted = 0;
        using var gate = new Barrier(threads + (alongside is null ? 0 : 1));
        var racers = Enumerable.Range(0, threads).Select(_ => new Thread(() =>
        {
            gate.SignalAndWait();
            if (attempt())
            {
                Interlocked.Increment(ref admitted);
            }
        })).ToList();
        if (alongside is not null)
        {
            racers.Add(new Thread(() =>
            {
                gate.SignalAndWait();
                alongside();
            }));
        }

        racers.ForEach(thread => thread.Start());
        racers.ForEach(thread => thread.Join());

        return admitted;
    }
}
