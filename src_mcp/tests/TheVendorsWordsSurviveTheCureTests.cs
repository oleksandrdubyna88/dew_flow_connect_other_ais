using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A diagnosed failure keeps the vendor's own sentence AFTER the cure — redacted first, cut second.
/// </summary>
/// <remarks>
/// <para>Story 2 of todo/PLAN_a_spent_kimi_quota_is_not_a_lost_sign_in.md (D4; S6, S6b). <c>Because</c> used to return the cure and
/// nothing else, so the ledger and the log lost the one line the capture step needs: what the vendor actually said.</para>
/// <para>Every id below is made up. No real account data is in this file.</para>
/// </remarks>
public sealed class TheVendorsWordsSurviveTheCureTests
{

    private const string FakeOrg = "org-0a1b2c3d4e5f6a7b";

    private const string FakeKey = "ak-9z8y7x6w5v4u3t2s";

    [Fact]
    public void AnIdAtTheCut_IsRedactedBeforeTheCut_NotLeftAsItsHead()
    {
        // The id starts a few characters before the summary's 160-character cut: cut first and its head
        // (`org-0a1b2`, too short for the pattern's eight-character body once cut) would survive.
        var line = "balance_spent: " + new string('w', 135) + " " + FakeOrg + " is suspended";

        var said = ReviewerSummaryFactory.Describe(new ReviewerOutcome.RateLimited(line));

        said.Should().NotContain("org-0", "the id is redacted whole, and only then is the line cut");
    }
}
