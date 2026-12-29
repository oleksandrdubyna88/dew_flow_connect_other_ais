using System.Text.Json;
using CoaiMcp.Acp;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A spent MONTHLY Kimi quota is a spent quota too (story 5 of <c>todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md</c>, D8–D10): the table row, the
/// observed phrase and the reset clause's second opening. The line is the release session's own capture on Kimi 2.3.0 in PROMPT mode (three of three
/// launches, 2026-10-21); the ACP envelope around it is the plan's hypothesis, still unmeasured.
/// </summary>
public sealed class KimiMonthlyQuotaTests
{
    /// <summary>The measured line, verbatim — the URL is Kimi's public membership page, no account data.</summary>
    internal const string MonthlyLine =
        "provider.api_error: 429 You've reached your monthly usage limit for this billing cycle. Your quota will be refreshed in the next cycle. "
        + "To continue now, purchase extra usage or upgrade your plan: https://www.kimi.com/membership/subscription?tab=quota";

    private static string Envelope(string inner) => $"the agent answered with an error (-32000): {inner}";

    // ---------- F1: the matched line, when the sentence reaches the shim on stderr only ----------

    private static KimiRuntime Kimi() => new("kimi", HostKind.Windows, new KimiSeams(
        root => new KimiPlaces(root, "persons", "persons-bin", [], string.Empty, "kimi.exe"), () => ("coai-mcp.exe", [])));

    private static ReviewerInvocation Built() =>
        new("kimi", RoleCatalog.ArchitectureRole, new ProcessRequest("coai-mcp.exe", ["--ask-acp"], TempDir.Root) { Timeout = TimeSpan.FromSeconds(30) }, string.Empty, Kimi(), Model: "kimi-code/k3");

    private const string NamesNoRow = "the agent answered with an error (-32603): Internal error";

    private static AcpOutcome Outcome(string reason, string stderr) =>
        new(AcpEnd.AgentFailed, string.Empty, reason, string.Empty, "s", AcpUsage.Unknown, [], [], [], stderr, 0);

    // ---------- code gate: G1 (redacted), G2 (cut at its own line end), G3 (every Spent phrase is hopeless) ----------

    private const string Phrase = "reached your monthly usage limit";

    // ---------- feature gate round 1, F1: the WHOLE line is redacted, then the window is cut from the redacted text ----------

    private const string Label = " Authorization: Bearer ";

    /// <summary>The measured sentence from its phrase on, so the phrase is the first thing after a test line's own prefix.</summary>
    private static readonly string FromThePhrase = MonthlyLine[MonthlyLine.IndexOf(Phrase, StringComparison.Ordinal)..];

    /// <summary>An opaque token of the given length: letters and digits only, no vendor prefix, nothing but the Bearer label makes Redaction recognise it.</summary>
    private static string Opaque(int length) => string.Concat(Enumerable.Range(0, length).Select(i => "Zq8Lm3XvK7pRt2WbN5HcY9dFg4Js6AeU1oIx0Q"[(i * 7 + 3) % 38]));

    [Fact]
    public void ACredentialWhoseLabelTheOldWindowWouldCut_IsRedactedBeforeTheWindow_AndTheTokenNeverSurvives()
    {
        // The OLD order cut the window first: it starts WindowLeadIn characters before the phrase. A token of WindowLeadIn - 1 characters, one space, then the phrase
        // puts the window's first character exactly ON the token's first character, so the label (Authorization: Bearer ) is cut away and the bare token reached SafeText.
        var token = Opaque(AcpDiagnosis.WindowLeadIn - 1);
        var head = new string('p', 500) + Label;
        var line = head + token + " " + FromThePhrase;
        var oldWindowStart = line.IndexOf(Phrase, StringComparison.OrdinalIgnoreCase) - AcpDiagnosis.WindowLeadIn;

        oldWindowStart.Should().Be(head.Length, "the arithmetic that gives this test its teeth: the old window starts at the token's first character, so a window-then-redact order leaks it");
        line.Length.Should().BeGreaterThan(AcpDiagnosis.LineCap, "a line that fits is not windowed at all");

        var kept = AcpDiagnosis.Of(NamesNoRow, line, KimiAcpProfile.Failures).Line;

        kept.Should().NotContain(token).And.NotContain(token[..8], "the token's first characters are the leak the old order let through");
        kept.Should().Contain(Phrase).And.Contain("Your quota will be refreshed in the next cycle");
        kept.Length.Should().BeLessThanOrEqualTo(AcpDiagnosis.LineCap);
    }

    [Fact]
    public void WhenRedactionFailsClosed_NothingIsQuoted_NeverTheRawLine()
    {
        // A redaction that timed out answers Redaction.Redacted (Redaction.WhenRedactionTimesOut) for the WHOLE text: the marker holds no phrase, so nothing is quoted — and never the raw text.
        var line = AcpDiagnosis.LineWith("noise Authorization: Bearer abcdefghijkl " + MonthlyLine, Phrase, _ => Redaction.WhenRedactionTimesOut(() => throw new System.Text.RegularExpressions.RegexMatchTimeoutException()));

        line.Should().BeEmpty("the phrase is not in the marker: nothing of the raw text may be quoted in its place");
    }
}
