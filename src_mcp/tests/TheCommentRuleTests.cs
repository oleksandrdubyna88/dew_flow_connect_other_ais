using CoaiMcp.Core.Collecting;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The comment rule itself, on the side that will be the FIRST to apply it.
/// </summary>
/// <remarks>
/// <para><b>Why here as well as in the server's suite.</b> <see cref="CommentRule"/> lives in the
/// core both halves compile against, and until now only <c>src_bugs</c> exercised it — through the
/// ingest path, which reaches the rule after the alphabet and only ever with whole pairs. That is a
/// test of the SERVER's use of it. `coai-mcp`'s `--pairs-decide` (story 4.2a) is the other caller and
/// the one a person meets first: it refuses a comment locally, before anything is sent, so the box
/// can say what is wrong while the words are still on screen. A rule tested only through the server
/// is a rule whose boundaries nobody checked on the side that reports them. (Code round, CodeRabbit.)
/// </para>
/// <para><b>The exact boundary, which the server's suite does not have.</b> Those tests refuse 1 004
/// characters — comfortably over. The interesting values are <see cref="CommentRule.MostChars"/> and
/// one more, because an off-by-one here is a person told their comment is too long when it is not.
/// </para>
/// <para>Code points are built from their NUMBERS and never written as characters; the rule's own
/// docblock says why, and <c>NoSourceFileCarriesAnInvisibleCharacterTests</c> enforces it.</para>
/// </remarks>
public sealed class TheCommentRuleTests
{

    /// <summary>Every bidirectional control, not a sample of them.</summary>
    /// <remarks>
    /// Three literals and two ranges, and a test that checked one would stay green with either range
    /// emptied — which is exactly what nearly happened: the rule was first written in these
    /// characters themselves, where any tool that strips them would have removed a range in silence.
    /// </remarks>
    [Theory]
    [InlineData(0x061c)]
    [InlineData(0x200e)]
    [InlineData(0x200f)]
    [InlineData(0x202a)]
    [InlineData(0x202b)]
    [InlineData(0x202c)]
    [InlineData(0x202d)]
    [InlineData(0x202e)]
    [InlineData(0x2066)]
    [InlineData(0x2067)]
    [InlineData(0x2068)]
    [InlineData(0x2069)]
    public void EveryBidirectionalControlIsRefused(int code) =>
        CommentRule.Refuse($"looks{(char)code}harmless").Should().Contain($"U+{code:X4}");
}
