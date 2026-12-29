using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s4 t5 d1 and d4 — the clock of a pending resolution (spec G): PURE. From the age of the pending resolution, the attempts and the time since the first ask it answers wait, ask, apply or good-enough: the first ask at the grace (60 s; 0 to 600), three attempts
/// at most, one clock of 600 s from the first ask; X9: a start that the cap refused is not an attempt and is waited for inside the clock. The two settings are refused with the legal values. No test waits: the ages are given.
/// </summary>
public sealed class AResolutionClockTests
{
    private static readonly ResolutionSettings Default = ResolutionSettings.Default;

    private static TimeSpan S(int seconds) => TimeSpan.FromSeconds(seconds);

    private static ClockAnswer Decide(int age, int? sinceFirstAsk, params ResolverAttemptState[] attempts) =>
        ResolutionClock.Decide(Default, S(age), sinceFirstAsk is { } since ? S(since) : null, attempts);

    [Fact]
    public void D1_ALiveAttempt_IsWaitedFor_UntilTheClockEnds()
    {
        Decide(100, 40, ResolverAttemptState.Live).Should().Be(new ClockAnswer.Wait(S(560)));
        Decide(100, 599, ResolverAttemptState.Live).Should().Be(new ClockAnswer.Wait(S(1)));
    }

    [Fact]
    public void X2_ThreeFailedAttempts_AreGoodEnough_AtOnce_InsideTheClock()
    {
        Decide(300, 210, ResolverAttemptState.Failed, ResolverAttemptState.Failed, ResolverAttemptState.Failed).Should().Be(new ClockAnswer.GoodEnough("attempts"));
    }

    [Fact]
    public void X3_TheEndOfTheClock_IsGoodEnough_WithAResolverThatSaysNothing_AndAlsoWithALiveAttempt()
    {
        Decide(700, 600, ResolverAttemptState.Live).Should().Be(new ClockAnswer.GoodEnough("clock"));
        Decide(700, 650).Should().Be(new ClockAnswer.GoodEnough("clock"));
        Decide(700, 601, ResolverAttemptState.Failed).Should().Be(new ClockAnswer.GoodEnough("clock"));
        Decide(659, 599, ResolverAttemptState.Live).Should().BeOfType<ClockAnswer.Wait>("one second before the end, the live attempt is still waited for");
    }

    [Fact]
    public void D1_AValidAnswer_IsAppliedFirst_AtAnyAge_EvenPastTheClock()
    {
        Decide(5, null, ResolverAttemptState.Answered).Should().BeOfType<ClockAnswer.Apply>();
        Decide(900, 800, ResolverAttemptState.Failed, ResolverAttemptState.Answered).Should().BeOfType<ClockAnswer.Apply>("a valid answer is better than none, whenever it came");
    }

    // ---------- d4: the two settings ----------

    private static (ResolutionSettings? Settings, string Refusal) Read(params (string Key, string Value)[] values) =>
        ResolutionSettings.Read(name => values.FirstOrDefault(pair => pair.Key == name).Value);
}
