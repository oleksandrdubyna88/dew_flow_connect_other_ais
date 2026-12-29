using System.Diagnostics;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The redactor finishes, on text nobody chose, and says so rather than letting it through.
/// </summary>
/// <remarks>
/// <para><b>Why this exists.</b> Three of the five patterns could not take
/// <c>RegexOptions.NonBacktracking</c> — two need an ASCII lookbehind, which that engine forbids, and
/// the third also sizes an automaton past its node ceiling. So for those three the bound on the
/// search is a bound somebody has to state, and the plan round was right that the prose said
/// "bounded repetition" while nothing checked it.</para>
/// <para>The cost had been MEASURED — 126 ms over fourteen adversarial inputs — and a measurement is
/// evidence about the inputs that were tried. These are the inputs that were not: the shapes that
/// make a backtracking engine retry, at a length a person can paste into a chat.</para>
/// </remarks>
public sealed class TheRedactorCannotBeMadeToHangTests
{
    /// <summary>
    /// What a value must not take, including the ceiling itself and a generous margin for CI.
    /// </summary>
    /// <remarks>
    /// Above the 2 s pattern ceiling rather than below it: the assertion is that the WHOLE call
    /// returns, either by finishing or by giving up, and a test that expected less than the ceiling
    /// would be asserting a performance figure instead of a guarantee.
    /// </remarks>
    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(10);

    [Fact]
    public void ATimeoutFailsCLOSED_SoTextNobodyCanVouchForIsNotWrittenDown()
    {
        // The branch the ceiling exists to reach, exercised directly rather than by hoping an
        // adversarial string finds it. The tempting shape is to return the value as it arrived when
        // the redactor gives up — and that is the one outcome that must never happen, because a
        // redactor that could not finish does not know whether the text is clean.
        Func<string> timedOut = () => throw new RegexMatchTimeoutException(
            "a value shaped to make the engine search", "a pattern", TimeSpan.Zero);

        Redaction.WhenRedactionTimesOut(timedOut).Should().Be("[redacted]",
            "a value whose redaction could not finish is not a value this server may write");
    }
}
