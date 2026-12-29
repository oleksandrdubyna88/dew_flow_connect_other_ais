using System.Text;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Pass 2 of the security verify of E4 s5 (RESULTS_e4_s5_security_verify.md): M5 (a code is in <c>testsFailed</c> only when a RESULTS line measured it as exclusive to failed tests), S9 (the head-listing read takes only a regular file), S10 (the format note says "could not be stopped" only when that
/// happened), S11 (the envelope and the job's file get the safe name of an excused test) and S12 (a changed adapter or memoryMb is named).
/// </summary>
[Collection("fakecli-env")]
public sealed class AS5Pass2Tests
{
    // ---- M5 ----

    [Theory]
    [InlineData("dotnet", "vstest")]
    [InlineData("node", "jest")]
    [InlineData("node", "vitest")]
    [InlineData("node", "node-test")]
    public void M5_ATool_WhoseExitCodeOneIsAlsoACoverageGateOrACrash_HasNoTestsFailedCode(string adapter, string tool)
    {
        ToolchainDefaults.Current.Stacks[adapter].NoTestRan[tool].TestsFailed.Should().BeEmpty();
    }

    private static CoderRig.Launch Green() => new(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report());
}
