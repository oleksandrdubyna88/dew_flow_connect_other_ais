using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A reviewer is told what it actually has — and never told a repository is there when it is not.
/// </summary>
/// <remarks>
/// <para>Measured 2026-09-06: of 71 antigravity reviewer runs, 15 — 21 % — returned nothing at all,
/// every one of them at the same wall. The CLI's own log said it wanted permission to run a command
/// and, running headless, had nobody to ask; so it refused itself and produced no answer, which the
/// panel could only report as an empty reviewer.</para>
/// <para>It went looking because the prompt told it to. Eighteen of the twenty-five shipped prompts
/// opened with "You have the checkout read-only and the diff below" — while the DEFAULT code mode
/// launches a reviewer in an empty temp directory with no checkout in it. The claim was false for
/// most runs of the product, and it was false in a file that cannot know which mode is running.</para>
/// <para>So the sentence moved to the one place that does know. These tests hold both halves: the
/// prompt files stay silent about what is on disk, and the composer says the true thing for the mode
/// it is composing for.</para>
/// </remarks>
public sealed class ThePromptSaysWhatTheReviewerHasTests
{

    /// <summary>
    /// With the turn loop on (S3.2, the default), the same truth says a request IS answered — in a
    /// follow-up turn, up to the cap — and that only the last answer counts.
    /// </summary>
    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public void AFeatureReviewer_WithFollowUpTurns_IsToldARequestIsAnsweredAndOnlyItsLastAnswerCounts(int followUps)
    {
        var said = ReviewerPrompt.WhatYouHave(ReaderMaterial.Outline, followUps);

        said.Should().Contain("ANSWERED").And.Contain($"up to {followUps} follow-up turn");
        said.Should().Contain("Only your LAST answer counts").And.Contain("answer again in full when the source arrives");
        said.Should().Contain($"{Core.Feature.SourceBudget.RequestsPerTurn} requests a turn", "the caps the reviewer will meet are the resolver's own");
        said.Should().NotContain("NOT answered inside this review", "the two sentences contradict, and a reviewer must never read both");
        said.Should().StartWith(ReviewerPrompt.WhatYouHave(ReaderMaterial.Outline, followUps: 0)[..200], "the outline half is the same text under either switch");
    }
}
