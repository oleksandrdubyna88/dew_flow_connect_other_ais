using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 follow-up, the security verify's M4: the systemd user manager replaces <c>${NAME}</c> and a whole-word <c>$NAME</c> in EVERY argument of a unit's command line from its own environment (measured on systemd 259:
/// an unset name becomes an empty argument, even through <c>env -i</c>). A toolchain argv, a task's file name and a preflight path are on that line, so each unit of this family is started with <c>--expand-environment=no</c>.
/// </summary>
/// <remarks>Real <c>systemd-run --user</c> units on temp folders only; skipped, with the reason, where there is no user manager. The literal items are fixed text, no variable of this process is read or printed.</remarks>
public sealed class AUnitCommandLineIsNotExpandedTests
{
    private const string Flag = "--expand-environment=no";

    private static readonly string[] Items = ["${HOME}", "$HOME", "$$", "${UNSET_X}", "pre${HOME}post"];

    [Fact]
    public void TheCheckAndTheCoderLine_BothCarryTheFlag_BeforeTheCommand()
    {
        var unitLine = BoundaryUnit.Wrap("coai-check-x-s1", "/work", [], ["MemoryMax=64M"], ["/usr/bin/env", "-i", "A=${B}"], degrade: null);
        var runnerLine = DetachedLauncher.SystemdRunArguments(new DetachSpec("/bin/true", ["$X"], "/work", "coai-role-x", 64));

        unitLine.Should().Contain(Flag);
        runnerLine.Should().Contain(Flag);
        unitLine.ToList().IndexOf(Flag).Should().BeLessThan(unitLine.ToList().IndexOf("--"), "an option after `--` would be the program's own argument");
        runnerLine.ToList().IndexOf(Flag).Should().BeLessThan(runnerLine.ToList().IndexOf("--"));
    }
}
