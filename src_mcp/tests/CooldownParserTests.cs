using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The vendor's own rate-limit sentence, read into an instant — by the one parser both halves use.
/// </summary>
/// <remarks>
/// Moved here from <c>src_server/tests/SlotTests.cs</c> with the type itself (story 5.3b of
/// the "every round is counted" plan): <see cref="CooldownParser"/> lives in the shared runners library now, and its
/// tests live beside its other readers' — the ladder's and the ledger's. The Team server's own use of it (a slot parked
/// until the stated instant) stays tested where the server is, in <c>AStatedResetParksTheSlotTests</c>.
/// </remarks>
public sealed class CooldownParserTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 6, 12, 0, 0, TimeSpan.Zero);

    // ── a stated DURATION ───────────────────────────────────────
    // agy states how long, not when. Until this was read, the server parked an exhausted Gemini slot on its doubling
    // 30-minute guess and asked again into the refusal for the whole ~110 h of a stated reset.

    [Fact]
    public void CooldownParser_ReadsResetsIn88h49m9s()
    {
        // Captured verbatim 2026-10-10, the error id redacted there.
        const string Said = """AGY_ERROR: {"short_error":"RESOURCE_EXHAUSTED (code 429): Individual quota reached. Please upgrade your subscription to increase your limits. Resets in 88h49m9s.","status":"RESOURCE_EXHAUSTED","error_code":429,"code_kind":"http","retryable":true,"error_id":"<redacted>"}""";

        CooldownParser.Until(Said, Now).Should().Be(Now + new TimeSpan(88, 49, 9),
            "the vendor said how long; the 30-minute guess re-asks an exhausted account into the refusal");
    }
}
