using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The Vibe launch control on a WSL2 host (DL1, DL2, DL3 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; S-V1, S-V2, S-V8, S-V9, S-V15,
/// S-V16, S-V17): the sign-in is LINKED into the owned home — after the shape check, before <c>--version</c> — the manifest entry is the
/// host's platform's, and a link that cannot be made costs the launch its sign-in and nothing more.
/// </summary>
/// <remarks>
/// A scripted launcher stands in for Vibe (<see cref="FakeVibe"/>). Every arm that needs only the launch control's DECISIONS runs on every
/// host, with the disk steps stood in (<see cref="FakeSignInDisk"/>); the arms that need a real symbolic link and a real descriptor judge run on
/// Linux and skip elsewhere. What this does NOT prove: a real Vibe, a real WSL kernel, the person's real <c>~/.vibe/.env</c>.
/// </remarks>
public sealed class AVibeLaunchOnWslLinksTheSignInTests : IDisposable
{
    private const string Persons = "/home/p/.vibe/.env";

    private readonly TempDir _scratch = TempDir.For("vlw-");
    private readonly TempDir _work = TempDir.For("vlw-work-");

    public void Dispose()
    {
        _scratch.Dispose();
        _work.Dispose();
    }

    private ReviewerInvocation Invocation(VibeHost host) =>
        new VibeRuntime("vibe", host, VibePathBudget.None).Build(RoleCatalog.ArchitectureRole, "review this", _work, "/s.json", _scratch,
            new ReviewerSettings("vibe") { Model = "glm-5-3", OwnedScratch = _scratch, Timeout = TimeSpan.FromMinutes(1) });

    private static string HomeOf(ReviewerInvocation invocation) => invocation.Request.Environment[VibeLaunch.HomeVariable]!;

    private static VibeHost Wsl2(VibeSignIn signIn) => new(HostKind.Wsl, WslGeneration.Wsl2, signIn);

    private static Task<LaunchTurn> TakeAsync(VibeHost host, ReviewerInvocation invocation, FakeVibe vibe) =>
        VibeLaunch.TakeAsync(host, invocation.Request, FakeVibe.ExportOf(invocation.Request), vibe, VibePathBudget.None, TestContext.Current.CancellationToken);

    // ----------------------------------------------------------------------------- DL3: the manifest entry is the platform's

    private static VibeHomeManifest Shipped => ((VibeManifestLoad.Loaded)VibeHomeManifest.Builtin).Manifest;

    /// <summary>S-V9: a version measured on ANOTHER platform only is unmeasured here — warn and run, and say where it was measured.</summary>
    [Fact]
    public void AVersionMeasuredOnWin32Only_IsRunOnLinux_WithTheSharedWarningNamingWin32()
    {
        var onlyWindows = Shipped with { Versions = [.. Shipped.Versions.Where(entry => entry.Platform == "win32")] };

        var verdict = VibeLaunch.Verdict(onlyWindows, _scratch, "2.26.1", "linux", AdmittedLink.None);

        verdict.Refusal.Should().BeEmpty();
        verdict.Warning.Should().Contain("2.26.1 (win32)").And.Contain("is not a version coai has measured");
        VibeLaunch.VersionWarning(onlyWindows, "2.26.1", "linux").Should().Be(verdict.Warning, "the card and the launch say the same sentence");
        VibeLaunch.VersionWarning(onlyWindows, "2.26.1", "win32").Should().BeEmpty();
    }

    // ----------------------------------------------------------------------------- the real link, on Linux

    private static void OwnerOnly(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    private static void OnLinux() => Assert.SkipUnless(OperatingSystem.IsLinux(), "a real symbolic link and a real descriptor judge: runs on the Linux legs");
}
