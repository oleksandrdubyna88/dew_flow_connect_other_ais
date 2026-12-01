using System.Globalization;

namespace CoaiMcp.Core.Work;

/// <summary>How an attempt of the resolver stands: its job is still running, it ended with a valid answer that is not applied yet, or it ended without one.</summary>
public enum ResolverAttemptState
{
    Live,
    Answered,
    Failed,
}

/// <summary>
/// The two settings of the resolver's clock (epoch 3 E5 s4 t5; spec G and H): the grace before the resolver is first asked, and the one clock that runs from that first ask. A value that is not usable is REFUSED with the legal values, as the role-job settings are — never read as
/// the default.
/// </summary>
public sealed record ResolutionSettings(TimeSpan Grace, TimeSpan Clock)
{
    public const string GraceKey = "COAI_WORK_RESOLVE_GRACE_SECONDS";
    public const string ClockKey = "COAI_WORK_RESOLVER_SECONDS";
    public static readonly int DefaultGraceSeconds = 60;
    public static readonly int MostGraceSeconds = 600;
    public static readonly int DefaultClockSeconds = 600;
    public static readonly int LeastClockSeconds = 1;
    public static readonly int MostClockSeconds = 3600;

    /// <summary>The attempts the resolver has at most: the first and two retries.</summary>
    public static readonly int MaxAttempts = 3;

    public static ResolutionSettings Default { get; } = new(TimeSpan.FromSeconds(DefaultGraceSeconds), TimeSpan.FromSeconds(DefaultClockSeconds));

    /// <summary>The settings of <paramref name="lookup"/> (the layered settings), or the sentence that refuses the first one that is not usable.</summary>
    public static (ResolutionSettings? Settings, string Refusal) Read(Func<string, string?> lookup)
    {
        if (Seconds(lookup, GraceKey, DefaultGraceSeconds, 0, MostGraceSeconds, out var grace) is { Length: > 0 } graceRefusal)
        {
            return (null, graceRefusal);
        }

        return Seconds(lookup, ClockKey, DefaultClockSeconds, LeastClockSeconds, MostClockSeconds, out var clock) is { Length: > 0 } clockRefusal
            ? (null, clockRefusal)
            : (new ResolutionSettings(TimeSpan.FromSeconds(grace), TimeSpan.FromSeconds(clock)), string.Empty);
    }

    private static string Seconds(Func<string, string?> lookup, string key, int defaultValue, int least, int most, out int seconds)
    {
        seconds = defaultValue;
        if (lookup(key) is not { } raw || raw.Trim().Length == 0)
        {
            return string.Empty;
        }

        var text = raw.Trim();
        if (text.Length <= 6 && text.All(char.IsAsciiDigit) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= least && value <= most)
        {
            seconds = value;

            return string.Empty;
        }

        return $"{key} must be a whole number of seconds from {least} to {most} (it is {defaultValue} when it is not set), not '{Printable(text)}'";
    }

    private static string Printable(string text)
    {
        var shown = new string([.. text.Select(c => c < ' ' ? '?' : c)]);

        return shown.Length <= 40 ? shown : shown[..40] + "…";
    }
}

/// <summary>What the clock says to do with a pending resolution now.</summary>
public abstract record ClockAnswer
{
    private ClockAnswer()
    {
    }

    /// <summary>Nothing yet: look again after this long (or when an attempt ends).</summary>
    public sealed record Wait(TimeSpan For) : ClockAnswer;

    /// <summary>Start a resolver job.</summary>
    public sealed record Ask : ClockAnswer;

    /// <summary>An attempt has a valid answer that is not applied: apply it, if the round is still not resolved.</summary>
    public sealed record Apply : ClockAnswer;

    /// <summary>The task is good enough: <see cref="Why"/> is <c>attempts</c> (three failed) or <c>clock</c> (the clock ended with no valid answer).</summary>
    public sealed record GoodEnough(string Why) : ClockAnswer;
}

/// <summary>
/// The clock of a pending resolution (epoch 3 E5 s4 t5; spec G): PURE — the age of the pending resolution, the time since the first ask and the attempts in, one answer out. No clock is read here and nothing is waited for, so a test gives the ages and never waits ten minutes.
/// </summary>
/// <remarks>
/// <para><b>The rule, in order.</b> A valid answer is applied (even past the clock: a valid answer is better than none). Before the grace the answer is to wait. The first ask is at the grace, and it starts the ONE clock — also when the start was refused by the cap: <c>sinceFirstAsk</c> is the time
/// since the run first TRIED. At the end of the clock, or after three failed attempts, the task is good enough. Otherwise a live attempt is waited for, and with none live the next attempt is asked for.</para>
/// <para><b>A start that the cap refused is not an attempt</b> (X9): the caller does not list it, so the answer to a run whose starts are all refused is <c>Ask</c> again, inside the clock, until the clock ends.</para>
/// </remarks>
public static class ResolutionClock
{
    public static ClockAnswer Decide(ResolutionSettings settings, TimeSpan age, TimeSpan? sinceFirstAsk, IReadOnlyList<ResolverAttemptState> attempts)
    {
        if (attempts.Contains(ResolverAttemptState.Answered))
        {
            return new ClockAnswer.Apply();
        }

        if (age < settings.Grace)
        {
            return new ClockAnswer.Wait(settings.Grace - age);
        }

        if (sinceFirstAsk is not { } since)
        {
            return new ClockAnswer.Ask();
        }

        if (since >= settings.Clock)
        {
            return new ClockAnswer.GoodEnough("clock");
        }

        if (attempts.Count(state => state == ResolverAttemptState.Failed) >= ResolutionSettings.MaxAttempts)
        {
            return new ClockAnswer.GoodEnough("attempts");
        }

        return attempts.Contains(ResolverAttemptState.Live) ? new ClockAnswer.Wait(settings.Clock - since) : new ClockAnswer.Ask();
    }
}
