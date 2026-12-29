using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The Kimi profile: how the CLI is found, what it is launched with, what it refuses, and which sentences it names.</summary>
public sealed class KimiAcpProfileTests
{
    private readonly KimiAcpProfile _profile = new();

    [Fact]
    public void TheBoundaryRefusesExactlyWhatTheSnapshotLeavesOut()
    {
        CoaiMcp.Runners.Snapshots.SnapshotExclusions.Default.Names.Should().BeEquivalentTo(_profile.ExcludedNames,
            "the boundary refuses what the snapshot leaves out, no more and no less (D6)");
    }

    private static AcpAsk AskOn(string root, string bin) => new("kimi.exe", TempDir.Root, "kimi-code/k3-256k", "x", TimeSpan.FromSeconds(2), root, bin);

    [Fact]
    public void TheAgentIsStartedInTheBuiltEnvironment_AndTheLaunchControlsOwnCheckAdmitsIt()
    {
        var root = Path.Combine(TempDir.Root, "profile-owned");
        var bin = Path.Combine(TempDir.Root, "profile-bin");
        var ask = AskOn(root, bin);

        var request = _profile.AgentRequest(ask);

        request.Arguments.Should().Equal("acp");
        request.InheritsEnvironment.Should().BeFalse("nothing is inherited — the minimal names and the built seven");
        request.Environment[KimiEnvironment.HomeVariable].Should().Be(Path.Combine(root, "home"));
        request.Environment[KimiEnvironment.NoUpdateVariable].Should().Be("1");
        request.Environment["PATH"].Should().StartWith(bin, "the person's tool folder comes first");
        _profile.AgentRefusal(request, ask).Should().BeEmpty("the same check the launch control applies admits what the profile built");
    }
}
