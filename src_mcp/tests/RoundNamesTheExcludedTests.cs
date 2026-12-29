using System.Collections.Immutable;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A round that leaves out a reviewer somebody enabled says so, and says why.
/// </summary>
/// <remarks>
/// <para><b>The defect this is for, and it is the one that made three others invisible.</b> On
/// 2026-09-07 a Team-server reviewer was enabled, ticked for both stages, and never called. The log
/// held both halves of the contradiction eleven seconds apart:</para>
/// <code>
/// [11:03:41 INF] starting: codex,gemini,local,remsoftdev-claude enabled
/// [11:06:00 INF] round 1 PlanReview opening: 3 reviewer(s) — codex/…, gemini/…, local/…
/// </code>
/// <para>Four enabled, three asked, and nothing anywhere named the fourth. The round summary then
/// said <i>"all 3 reviewers answered"</i> — true about what it asked, and silent about what it did
/// not. A reviewer that IS asked and fails has always been reported honestly ("9 of 12 answered;
/// failed: …"), which is exactly why the silence about one never asked was so hard to see.</para>
/// </remarks>
public class RoundNamesTheExcludedTests
{
    private static ReviewerSummary Answered(int asked) => ReviewerSummary.AllAnswered(asked);

    private static PanelService With(params ProviderSettings[] providers) =>
        new(
            new PanelSettings
            {
                DataDir = Path.Combine(TempDir.Root, $"coai-excl-{Guid.NewGuid():N}"),
                Providers = [.. providers],
            },
            VaultKeys.None("no vault"),
            default,
            new Runners.Processes.ProcessLauncher(),
            Serilog.Core.Logger.None, Noticing.None);

    /// <summary>A Team-server row on a machine that has not signed in: enabled, and unrunnable.</summary>
    private static ProviderSettings Remote(bool plan = true, bool code = true) =>
        new("remsoftdev-claude")
        {
            Enabled = true,
            Runtime = "remote",
            RemoteVendor = "claude",
            Model = "haiku",
            BaseUrl = "https://coai.example.com",
            Plan = plan,
            Code = code,
        };

    private static ProviderSettings Local() =>
        new("local") { Enabled = true, Runtime = "local", Model = "m" };

    /// <summary>
    /// The reason a MODEL reads is written on this side, never by the vendor.
    /// </summary>
    /// <remarks>
    /// A remote vendor's note can carry the SERVER's own text — <c>UnexpectedMessage</c> interpolates
    /// a response body — and this string travels into the round summary that reaches the calling AI.
    /// A remote service being able to put instruction-shaped text into an AI's instruction stream is
    /// a channel worth closing, and a review gate is precisely where somebody would want it. The full
    /// note is still what <c>providers</c> answers and what the panel shows: the surfaces a PERSON
    /// reads. Raised on epic 3's code round.
    /// </remarks>
    [Fact]
    public void TheReasonIsOursEvenWhenTheVendorsNoteIsNot()
    {
        var reason = With(Local(), Remote()).ExcludedFrom(Stage.PlanReview).Single();

        // The note for this state names the server's ADDRESS and tells the person where to sign in.
        // None of that belongs in a sentence a model is handed as round status.
        reason.Should().NotContain("https://", "a URL out of a vendor's note is text this side did not write");
        reason.Should().NotContain("sign in from", "the cure is for the panel, not for the model");
        reason.Should().Be("remsoftdev-claude: this machine is not signed in to its Team server");
    }
}
