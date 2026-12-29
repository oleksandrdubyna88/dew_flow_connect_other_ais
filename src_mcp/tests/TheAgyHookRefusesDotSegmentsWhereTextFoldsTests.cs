using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Where the OS folds <c>.</c> and <c>..</c> as text before it follows any link (Windows), a <c>Path</c> with such a segment is denied: the
/// spelling the hook judges is then the spelling the OS opens (research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text_E1_S3_spec.md, W1).
/// </summary>
/// <remarks>
/// <para><c>RealPath</c> applies <c>..</c> to the path resolved so far, which is what a Unix kernel does. With a junction <c>R\nm</c> to
/// <c>R\deep\a\b</c>, <c>R\nm\..\..\outside\secret.txt</c> is judged as inside <c>R</c> and opened by Windows outside it. The flag is an input
/// of <see cref="HookSite"/>, so both arms run on every machine.</para>
/// </remarks>
public sealed class TheAgyHookRefusesDotSegmentsWhereTextFoldsTests : AgyHookFixture
{

    [Fact]
    public void T8_OnWindows_ARealJunctionAndADotDot_LeaveTheRoot_AndAreDenied()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Win32 folds .. as text only on Windows; T1 and T2 pin both arms on every host");
        Junctions.Shell.MakeLink(At("job-1/nm"), At("job-1/sub/a/b")).Should().BeEmpty("a junction needs no privilege");
        var outside = Path.Combine(Job1, "nm", "..", "..", "outside", "secret.txt");
        var site = SiteAt(Home, RealPath.Lstat, HookSite.OfThisProcess().IsLocal, HookSite.OfThisProcess().FoldsDotsAsText);

        File.ReadAllText(outside).Should().Be("text of outside/secret.txt", "the premise: Windows reads the file outside the root");
        Denied(Call(outside), control: Call(Path.Combine(Job1, "nm", "x.txt")), site: site, controlSite: site);
    }
}
