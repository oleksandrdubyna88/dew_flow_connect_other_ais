using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The owner's decision of 2026-10-13: "Vibe must WARN, not refuse — set it up once and it must work if it can." A Vibe
/// version with no entry in <c>shared/vibe-home-manifest.json</c> is still run, and the person is told — on the row's card
/// before a round (<c>providers</c>: the health's <c>Warning</c>, the wire's <c>warning</c>) as well as on the reviewer
/// the round ran (<c>VibeLaunchControlTests</c>, <c>AVibeReviewerRunsThroughAFakeVibeTests</c>).
/// </summary>
public sealed class AnUnmeasuredVibeIsWarnedAboutNotRefusedTests
{
    private static Task<VendorHealth> ProbeAsync(string printed) =>
        VendorProbe.RunAsync(new RecordingLauncher(stdOut: printed), new VendorIdentity("vibe", "vibe", string.Empty), enabled: true,
            executablePath: "vibe", model: "glm-5-3", hasVaultKey: false, TestContext.Current.CancellationToken);

    [Fact]
    public async Task AnUnmeasuredVersion_IsHealthyAndWarnedAbout_NamingBothVersionsAndWhatToRerun()
    {
        var health = await ProbeAsync("python.exe C:\\Users\\p\\.local\\bin\\vibe 3.0.0\r\n");

        health.Auth.Should().NotBe("unavailable", "an unmeasured version is still run");
        health.Warning.Should().Contain("3.0.0").And.Contain("2.26.1").And.Contain("vibe-home-manifest.mjs").And.Contain("probe-vibe-confinement.mjs");
    }
}
