using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The capability a CONSULTANT's adapter declares to ask for a sanitised snapshot (D6: "which runtimes need it is a capability the
/// ADAPTER declares, never an <c>if</c> on a vendor name"). A reviewer asks for nothing: each one that reads files gets the copy.
/// </summary>
public sealed class OnlyARuntimeThatAsksGetsASanitisedSnapshotTests
{
    [Fact]
    public void EveryConsultantButVibeAndKimi_StillRunsInTheCheckout_AndThoseTwoAskForACopy()
    {
        var consultants = ConsultantResolution.Consulting
            .Select(runtime => ConsultantResolution.For(new VendorIdentity(runtime, runtime, string.Empty)))
            .Where(consultant => consultant is not null)
            .Select(consultant => consultant!)
            .ToList();

        consultants.Should().NotBeEmpty();
        consultants.Where(consultant => consultant.NeedsASanitisedSnapshot).Select(consultant => consultant.GetType()).Should()
            .BeEquivalentTo([typeof(VibeConsultant), typeof(Runners.Kimi.KimiConsultant)],
                "S3: Vibe, and since E5.4 Kimi (decision 6), consult from a copy of the live tree; every other consultant from the checkout");
    }
}
