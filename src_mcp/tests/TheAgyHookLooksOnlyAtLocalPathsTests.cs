using System.Diagnostics;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The agy hook never looks at a network or device path: not for <c>Path</c>, a root, the payload's <c>cwd</c>, the coai folder, or a link
/// target met on the way. Looking is what offers the user's credentials to a host (research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text_E1_S2_spec.md, W2).
/// </summary>
/// <remarks>
/// <para>The decision is <c>deny</c> whether or not the look was made, so every row asserts BOTH the decision and what the reader was handed:
/// <see cref="Recorder"/> stands in for the reader, never touches the disk for a path that is not local, and says which remote paths it saw.</para>
/// </remarks>
public sealed class TheAgyHookLooksOnlyAtLocalPathsTests : AgyHookFixture
{
    /// <summary>An <see cref="EntryReader"/> that writes down every path it is handed and never touches the disk for a remote one.</summary>
    private sealed class Recorder(Func<string, bool> isRemote, Func<string, Entry?>? standIn = null)
    {
        public List<string> Seen { get; } = [];

        public IReadOnlyList<string> Remote => [.. Seen.Where(isRemote)];

        public EntryReader Read => path =>
        {
            Seen.Add(path);

            return Look(path);
        };

        private Entry Look(string path) =>
            isRemote(path) ? Entry.Missing
            : !OperatingSystem.IsWindows() && path == "/net" ? Entry.Directory
            : Standing(path);

        private Entry Standing(string path) => standIn?.Invoke(Path.TrimEndingDirectorySeparator(path)) ?? RealPath.Lstat(path);
    }

    /// <summary>The host the tests name, spelled as a literal: what counts as a remote look does not depend on the rule under test.</summary>
    private static string RemoteHost => OperatingSystem.IsWindows() ? @"\\coai-no-such-host" : "/net/coai-no-such-host";

    /// <summary>A recorder whose remote places are the ones under <see cref="RemoteHost"/> — independent of <see cref="Local"/>, which is the rule under test.</summary>
    private static Recorder Seeing(Func<string, Entry?>? standIn = null) => new(path => path.StartsWith(RemoteHost, StringComparison.OrdinalIgnoreCase), standIn);

    /// <summary>
    /// A recorder whose remote places are the Windows spellings of a share or a device, written as LITERAL text: two leading separators of either kind (a share, a
    /// device, <c>\\?\</c>, <c>\\.\</c>, <c>//</c>), the NT prefix <c>\??\</c>, or a place under <see cref="RemoteHost"/>. Not <c>Junctions.IsLocal</c> — that is the rule under test, and a
    /// recorder that asked it would call a path remote exactly when the rule refuses it, so a rule that said "local" to everything would pass these rows.
    /// </summary>
    private static Recorder SeeingNonLocal(Func<string, Entry?>? standIn = null) => new(IsSpelledRemote, standIn);

    private static bool IsSpelledRemote(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal)
        || path.StartsWith("//", StringComparison.Ordinal)
        || path.StartsWith(@"\??\", StringComparison.Ordinal)
        || path.StartsWith(RemoteHost, StringComparison.OrdinalIgnoreCase);

    private static string RemoteFile => Path.Combine(Remote, "x.txt");

    private void DeniedWithoutALook(string payload, Recorder recorder, HookSite site, string? control = null, string? why = null)
    {
        Denied(payload, control: control, site: site, why: why);

        recorder.Remote.Should().BeEmpty($"the hook must not look at a remote path ({why ?? payload})");
    }

    private HookSite Watched(Recorder recorder, string? coaiFolder = null) => SiteAt(coaiFolder ?? Home, recorder.Read);

    [Fact]
    public void N6_ALinkInsideTheRoot_ToANetworkFile_IsDenied_WithoutALook()
    {
        var link = At("job-1/jl");
        var recorder = Seeing(path => path == link ? Entry.Link(RemoteFile) : null);

        DeniedWithoutALook(Call(link), recorder, Watched(recorder), why: "the link");
        DeniedWithoutALook(Call(Path.Combine(link, "deeper.txt")), recorder, Watched(recorder), why: "below the link");
    }

    // ---------- Windows only: the paths mean what Windows means by them ----------

    private static readonly string[] WindowsSpellings =
    [
        @"\\h\s\x", "//h/s/x", @"\\?\C:\Windows\win.ini", @"\\.\C:\Windows\win.ini", @"\\?\UNC\h\s\x", @"\\.\pipe\x", @"\??\C:\x",
    ];

    [Fact]
    public void N20_EveryWindowsSpellingOfARemoteOrDevicePath_IsDenied_WithoutALook()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "these spellings mean a share or a device only on Windows; N11 and N12 judge them as text on every host");
        var recorder = SeeingNonLocal();
        var site = SiteAt(Home, recorder.Read, HookSite.OfThisProcess().IsLocal);

        foreach (var spelling in WindowsSpellings)
        {
            DeniedWithoutALook(Call(spelling), recorder, site, why: spelling);
        }
    }
}
