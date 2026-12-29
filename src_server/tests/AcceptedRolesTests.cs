using CoaiMcp.Core.Rounds;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// Which review roles this server will run, and the one place that decides.
/// </summary>
/// <remarks>
/// <para><b>Why it is a type rather than two checks.</b> <c>RoleCatalog.Builtin.Roles</c> was
/// enumerated in TWO places already — <see cref="ReviewEndpoints"/>' unknown-role refusal and
/// <see cref="JobKinds"/>' missing-role refusal — both answering the same question in their own
/// words. Adding a configured list would have written the third. Plan 2 shipped with three
/// independent counts of "which code roles will run" and the one nobody updated promised four
/// reviewers under a page drawing five boxes; this is that shape, refused before it is built.</para>
/// <para>Every rule lives here and is reachable without a host: the shape of an id, its length, what
/// an operator may add, what "any" means, and what a refusal says.</para>
/// </remarks>
public sealed class AcceptedRolesTests
{

    /// <summary>A server nobody reconfigured. Everything below is measured against this.</summary>
    private static AcceptedRoles Default => AcceptedRoles.From([], allowAny: false);

    /// <summary>`AllowAny` bypasses the CATALOG, never the stage: any well-formed id nobody knows, not a role this server knows it cannot run.</summary>
    [Fact]
    public void AllowAnyRole_StillRefusesTheFeatureRole()
    {
        var any = AcceptedRoles.From([], allowAny: true);

        any.Knows(RoleCatalog.FeatureRole).Should().BeFalse();
        any.Knows(RoleCatalog.FeatureRole.ToLowerInvariant()).Should().BeFalse("in any spelling");
        any.Refusal(RoleCatalog.FeatureRole).Should().Contain("does not run");
        any.Knows("Requirements").Should().BeTrue("the premise: anything else well-formed is accepted");
    }
}
