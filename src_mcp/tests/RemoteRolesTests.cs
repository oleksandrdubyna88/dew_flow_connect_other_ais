using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a Team server told this machine it will run, and what a round does with each answer.
/// </summary>
/// <remarks>
/// <para><b>Three states, not two.</b> A server that ANSWERED and a server that could not be REACHED
/// both leave a client without a list, and reading them alike is how a network blip becomes a
/// silently smaller round. The fallback — the five this product ships — is right for a server that
/// answered without the field, and it is a fabrication for one that never answered at all: the round
/// still runs the same reviewers either way, but only one of the two can honestly say why.</para>
/// <para><b>The absent-field rule this family has paid for twice.</b> `remoteVendor` was dropped by
/// every component written before it existed and the signature was a 400 nobody could read. Absent
/// means what was true before the field: never "none", which would silently empty every round, and
/// never "any", which would send custom roles to a server certain to refuse them.</para>
/// </remarks>
public sealed class RemoteRolesTests
{
    private static RemoteRoles Answered(bool allowAny, params string[] names) =>
        new(names, allowAny, RemoteRolesSource.Answered);

    [Fact]
    public void TheListIsMatchedWithoutCase()
    {
        // The server matches without case and canonicalises what it stores. A client refusing
        // `requirements` against a catalog naming `Requirements` would never reach that.
        // (gemini, plan 3's plan round.)
        Answered(false, "Requirements").WhyNot("requirements", "requirements", builtIn: false).Should().BeNull();
        Answered(false, "Requirements").WhyNot("REQUIREMENTS", "REQUIREMENTS", builtIn: false).Should().BeNull();
    }

    /// <summary>The regression guard: the five are still carried by all three of those states.</summary>
    [Theory]
    [InlineData(RemoteRolesSource.Shipped)]
    [InlineData(RemoteRolesSource.Unreachable)]
    [InlineData(RemoteRolesSource.NotAsked)]
    public void ACodeBuiltInIsStillCarriedByAServerThatHasNotSaid(RemoteRolesSource source)
    {
        foreach (var role in RemoteRoles.BeforeTheCatalog)
        {
            new RemoteRoles([], false, source).WhyNot(role, role, builtIn: true)
                .Should().BeNull($"{role} has been on every Team server since before it could say so");
        }
    }
}
