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

    // ---------- d1: the answers ----------

    [Fact]
    public void D1_TheDefaults_AreSixtySecondsOfGrace_AndAClockOfTenMinutes_AndThreeAttempts()
    {
        Default.Grace.Should().Be(S(60));
        Default.Clock.Should().Be(S(600));
        ResolutionSettings.MaxAttempts.Should().Be(3);
        ResolutionSettings.GraceKey.Should().Be("COAI_WORK_RESOLVE_GRACE_SECONDS");
        ResolutionSettings.ClockKey.Should().Be("COAI_WORK_RESOLVER_SECONDS");
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(1, 59)]
    [InlineData(59, 1)]
    public void D1_BeforeTheGrace_TheAnswerIsToWait_ForWhatIsLeftOfIt(int age, int left)
    {
        Decide(age, null).Should().Be(new ClockAnswer.Wait(S(left)));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(3000)]
    public void D1_AtTheGrace_TheFirstAskIsMade(int age)
    {
        Decide(age, null).Should().BeOfType<ClockAnswer.Ask>();
    }

    [Fact]
    public void D1_AGraceOfZero_AsksAtOnce()
    {
        ResolutionClock.Decide(new ResolutionSettings(TimeSpan.Zero, S(600)), TimeSpan.Zero, null, []).Should().BeOfType<ClockAnswer.Ask>();
    }

    [Fact]
    public void D1_ALiveAttempt_IsWaitedFor_UntilTheClockEnds()
    {
        Decide(100, 40, ResolverAttemptState.Live).Should().Be(new ClockAnswer.Wait(S(560)));
        Decide(100, 599, ResolverAttemptState.Live).Should().Be(new ClockAnswer.Wait(S(1)));
    }

    [Fact]
    public void D1_AnAttemptThatFailed_IsFollowedByTheNextAsk_InsideTheClock_UpToThreeAttempts()
    {
        Decide(100, 10, ResolverAttemptState.Failed).Should().BeOfType<ClockAnswer.Ask>();
        Decide(200, 110, ResolverAttemptState.Failed, ResolverAttemptState.Failed).Should().BeOfType<ClockAnswer.Ask>();
        Decide(300, 210, ResolverAttemptState.Failed, ResolverAttemptState.Failed, ResolverAttemptState.Live).Should().BeOfType<ClockAnswer.Wait>("the third attempt is live: it is waited for");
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
    public void D1_ThereIsOneClock_FromTheFirstAsk_NotFromEachAttempt()
    {
        // the third attempt began at 590 s after the first ask: it has ten seconds, not ten minutes
        Decide(900, 590, ResolverAttemptState.Failed, ResolverAttemptState.Failed, ResolverAttemptState.Live).Should().Be(new ClockAnswer.Wait(S(10)));
        Decide(900, 600, ResolverAttemptState.Failed, ResolverAttemptState.Failed, ResolverAttemptState.Live).Should().Be(new ClockAnswer.GoodEnough("clock"));
    }

    [Fact]
    public void X9_AStartTheCapRefused_IsNotAnAttempt_AndIsWaitedForInsideTheClock()
    {
        // the run tried at the grace, the cap refused, and it is not listed as an attempt: the answer is to ask again, for as long as the clock runs
        Decide(61, 0).Should().BeOfType<ClockAnswer.Ask>();
        Decide(200, 140).Should().BeOfType<ClockAnswer.Ask>("a refusal by the cap is not one of the three attempts");
        Decide(500, 440).Should().BeOfType<ClockAnswer.Ask>();
        Decide(660, 599).Should().BeOfType<ClockAnswer.Ask>();
        Decide(661, 600).Should().Be(new ClockAnswer.GoodEnough("clock"), "and at the end of the clock the task is good enough, with no attempt made");
    }

    [Fact]
    public void D1_AValidAnswer_IsAppliedFirst_AtAnyAge_EvenPastTheClock()
    {
        Decide(5, null, ResolverAttemptState.Answered).Should().BeOfType<ClockAnswer.Apply>();
        Decide(900, 800, ResolverAttemptState.Failed, ResolverAttemptState.Answered).Should().BeOfType<ClockAnswer.Apply>("a valid answer is better than none, whenever it came");
    }

    [Fact]
    public void D1_ThePureRule_GivesTheSameAnswerForTheSameInputs_AndTouchesNoClock()
    {
        var first = Decide(120, 60, ResolverAttemptState.Failed, ResolverAttemptState.Live);
        var again = Decide(120, 60, ResolverAttemptState.Failed, ResolverAttemptState.Live);

        first.Should().Be(again);
        typeof(ResolutionClock).GetMethods().Where(method => method.DeclaringType == typeof(ResolutionClock)).Select(method => method.Name).Should().Equal("Decide");
    }

    // ---------- d4: the two settings ----------

    private static (ResolutionSettings? Settings, string Refusal) Read(params (string Key, string Value)[] values) =>
        ResolutionSettings.Read(name => values.FirstOrDefault(pair => pair.Key == name).Value);

    [Fact]
    public void D4_NoSetting_IsTheDefaults()
    {
        var (settings, refusal) = Read();

        refusal.Should().BeEmpty();
        settings.Should().Be(ResolutionSettings.Default);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    [InlineData("60", 60)]
    [InlineData(" 600 ", 600)]
    public void D4_TheLegalGraceValues_AreRead(string value, int seconds)
    {
        var (settings, refusal) = Read((ResolutionSettings.GraceKey, value));

        refusal.Should().BeEmpty();
        settings!.Grace.Should().Be(S(seconds));
        settings.Clock.Should().Be(S(600));
    }

    [Theory]
    [InlineData("601")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("ten")]
    [InlineData("1e2")]
    [InlineData("0x10")]
    [InlineData("99999999999")]
    [InlineData("6 0")]
    public void D4_AGraceThatIsNotUsable_IsRefused_WithTheLegalValues_AndIsNeverReadAsTheDefault(string value)
    {
        var (settings, refusal) = Read((ResolutionSettings.GraceKey, value));

        settings.Should().BeNull();
        refusal.Should().Contain("COAI_WORK_RESOLVE_GRACE_SECONDS").And.Contain("from 0 to 600").And.Contain("60");
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("30", 30)]
    [InlineData("3600", 3600)]
    public void D4_TheLegalClockValues_AreRead(string value, int seconds)
    {
        var (settings, refusal) = Read((ResolutionSettings.ClockKey, value));

        refusal.Should().BeEmpty();
        settings!.Clock.Should().Be(S(seconds));
        settings.Grace.Should().Be(S(60));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("3601")]
    [InlineData("-5")]
    [InlineData("a while")]
    public void D4_AClockThatIsNotUsable_IsRefused_WithTheLegalValues(string value)
    {
        var (settings, refusal) = Read((ResolutionSettings.ClockKey, value));

        settings.Should().BeNull();
        refusal.Should().Contain("COAI_WORK_RESOLVER_SECONDS").And.Contain("from 1 to 3600").And.Contain("600");
    }

    [Fact]
    public void D4_ABlankValue_IsNotSet_AndTheFirstBadOneIsTheOneRefused()
    {
        Read((ResolutionSettings.GraceKey, "  "), (ResolutionSettings.ClockKey, string.Empty)).Settings.Should().Be(ResolutionSettings.Default);
        Read((ResolutionSettings.GraceKey, "x"), (ResolutionSettings.ClockKey, "y")).Refusal.Should().Contain("COAI_WORK_RESOLVE_GRACE_SECONDS");
    }
}
