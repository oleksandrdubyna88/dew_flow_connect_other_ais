using System.Globalization;
using System.Text.RegularExpressions;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S4 tests 36–42, 48 and 51: a message belongs to the window of its FIRST line, the gate skips on raw bytes before it decodes,
/// and the budget is charged on what the gate kept.
/// </summary>
/// <remarks>
/// <para>The fixtures span 88 seconds at most, so a bound taken from their own stamps sits INSIDE the 3-hour guard and the gate yields every
/// line. Where a test needs the gate to skip, it uses <see cref="CallerTranscriptFixture.BeyondTheGuard"/>, or moves one line 4 hours later
/// with <c>SetStamp</c> (which re-applies the file's last-write time, so the file is not skipped whole).</para>
/// </remarks>
public sealed partial class TheCallerTranscriptReadsFromTheBoundTests
{
    private const string Prefix = "bound-";
    private const string C02Agent = "303b2866f0b3022b2";
    private const string C14Agent = "2edf3ddec8861a853";

    [GeneratedRegex("\"timestamp\":\"(?<at>[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2})")]
    private static partial Regex StampText();

    /// <summary>The gate's decision for one line: in the head, carrying no stamp key, or stamped at or after the bound.</summary>
    private static bool Kept(string line, bool inHead, bool hasKey, string boundText) =>
        inHead || !hasKey || StampText().Matches(line).Any(m => string.CompareOrdinal(m.Groups["at"].Value, boundText) >= 0);
}
