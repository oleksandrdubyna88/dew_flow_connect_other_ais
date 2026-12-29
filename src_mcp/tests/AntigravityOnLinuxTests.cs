using CoaiMcp.Runners.Platform;
using Xunit;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;

namespace CoaiMcp.Tests;

/// <summary>
/// A vendor whose CLI is PRESENT is never reported as having none.
/// </summary>
/// <remarks>
/// <para>Observed against the published 0.9.0 binary in WSL: <c>~/.local/bin/agy</c> existed, had
/// answered nine review rounds in the pre-delivery campaign an hour earlier, and <c>providers</c>
/// said <c>cliFound: false</c>, <c>auth: unavailable</c>, "Antigravity has no Linux CLI that Google
/// publishes".</para>
/// <para>The cause was a blanket Linux door in <see cref="VendorDiagnosis.ForRuntime"/>. A door
/// there fires BEFORE the probe — which is right for Gemini, a runtime that is closed whatever its
/// binary says, and wrong for a runtime whose CLI is merely sometimes absent. The two cases had been
/// collapsed into one.</para>
/// <para>Its text was also false: Google publishes <c>antigravity.google/cli/install.sh</c>, which
/// handles Linux and macOS. The product spent a day telling people otherwise.</para>
/// </remarks>
public class AntigravityOnLinuxTests
{
    [Fact]
    public void OnLinux_AntigravityIsNotAClosedRuntime()
    {
        // The platform is stated, never inherited: this assertion's whole point is what happens on
        // Linux, and a test that let the host decide would pass on Windows and mean nothing.
        VendorDiagnosis.ForRuntime("antigravity", linux: true).Should().BeNull(
            "Google publishes an install script for Linux, so the runtime is not closed — a missing "
            + "binary is the probe's business, not a door in front of it");
    }

    // ---------- where the installer put it ----------

    private const string Home = "/home/somebody";

    /// <summary>Where Google's install.sh puts agy — the path the WSL side of every 2026-10-02 measurement ran.</summary>
    private const string InstalledOnLinux = Home + "/.local/bin/agy";

    /// <summary>A PATH without the home bin — a server an editor started, or one started before the installer ran.</summary>
    private const string PathWithout = "/usr/local/bin:/usr/bin:/bin";

    [Theory]
    [InlineData(HostKind.Linux)]
    [InlineData(HostKind.Wsl)]
    public void OnLinux_AnInstalledAgyIsFoundInTheHomeBin_WhenPathHasNone(HostKind host)
    {
        // A server started by an editor or a session that began before the installer ran has a PATH without
        // ~/.local/bin, and bare `agy` then fails to start although the CLI is right there.
        AntigravityStream.InstalledExecutableFor(host, "unused", Home, PathWithout, path => path == InstalledOnLinux)
            .Should().Be(InstalledOnLinux);
    }
}
