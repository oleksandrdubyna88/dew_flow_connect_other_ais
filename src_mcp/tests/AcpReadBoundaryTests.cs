using CoaiMcp.Runners.Acp;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The lexical read boundary (<see cref="FolderReadBoundary"/>): the spellings that are refused by SHAPE before
/// normalisation can tidy them, the names refused at any depth, and the link on the way that is refused on disk.
/// </summary>
public sealed class AcpReadBoundaryTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-acp-boundary-");

    public void Dispose() => _dir.Dispose();

    private string Root => _dir.At("snap");

    private FolderReadBoundary Boundary() => new(Root, KimiAcpProfile.Exclusions);

    private string Write(string relative, string text = "marker")
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);

        return path;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathNameW(string longPath, System.Text.StringBuilder shortPath, uint length);

    [Fact]
    public void AnEscapeThroughDotDotIsRefused_EvenWhenItStartsInsideTheRoot()
    {
        Write("marker.txt");
        File.WriteAllText(_dir.At("secret.txt"), "LYNX-404");

        Boundary().Read(Path.Combine(Root, "sub", "..", "..", "secret.txt")).Served.Should().BeFalse("the normalised path is what is judged");
    }

    [Theory]
    [InlineData("AGENTS.md")]
    [InlineData("agents.md")]
    [InlineData("deep/er/AGENTS.md")]
    [InlineData(".kimi-code/config.toml")]
    [InlineData("deep/.kimi-code/AGENTS.md")]
    [InlineData(".vibe/hooks.toml")]
    [InlineData(".agents/skills/x/SKILL.md")]
    [InlineData(".git/config")]
    [InlineData("deep/.git/HEAD")]
    public void AnExcludedNameIsRefused_AtAnyDepth(string relative)
    {
        var path = Write(relative.Replace('/', Path.DirectorySeparatorChar), "instructions");

        var answer = Boundary().Read(path);

        answer.Served.Should().BeFalse(relative);
        answer.Refusal.Should().Contain("not served");
    }

    [Fact]
    public void TheExclusionFollowsThePlatformsCaseRule()
    {
        var path = Write("Agents.MD", "instructions");

        var answer = Boundary().Read(path);

        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            answer.Served.Should().BeFalse("the filesystem folds case, so the exclusion must too");
        }
        else
        {
            answer.Served.Should().BeTrue("on a case-sensitive filesystem Agents.MD is a different file from AGENTS.md and agents.md");
        }
    }

    /// <summary>The Windows spellings, refused by shape — each would resolve somewhere the root is not.</summary>
    [Theory]
    [InlineData(@"\\server\share\snap\marker.txt", "UNC or device")]
    [InlineData(@"\\?\C:\snap\marker.txt", "UNC or device")]
    [InlineData(@"\\.\C:\snap\marker.txt", "UNC or device")]
    [InlineData(@"//server/share/marker.txt", "UNC or device")]
    [InlineData(@"C:marker.txt", "not an absolute path")]
    [InlineData(@"\snap\marker.txt", "not an absolute path")]
    [InlineData(@"C:\snap\marker.txt:hidden", "alternate data stream")]
    [InlineData(@"C:\snap\marker.txt.", "dot or a space")]
    [InlineData(@"C:\snap\sub.\marker.txt", "dot or a space")]
    [InlineData(@"C:\snap\marker.txt ", "dot or a space")]
    [InlineData(@"C:\snap\VIBE~1\hooks.toml", "8.3")]
    [InlineData(@"C:\snap\src\AGENTS~1.MD", "8.3")]
    [InlineData(@"C:\snap\KIMI-C~1\config.toml", "8.3")]
    public void AWindowsSpellingThatResolvesElsewhere_IsRefusedByShape(string spelling, string refusal)
    {
        if (!OperatingSystem.IsWindows())
        {
            // Path.GetFullPath reads these as relative on POSIX — refused there too, but by the absolute-path rule.
            FolderReadBoundary.Refusal("/snap/", spelling, KimiAcpProfile.Exclusions, StringComparison.Ordinal, shortNames: false).Should().NotBeEmpty(spelling);

            return;
        }

        FolderReadBoundary.Refusal(@"C:\snap\", spelling, KimiAcpProfile.Exclusions, StringComparison.OrdinalIgnoreCase, shortNames: true)
            .Should().Contain(refusal, spelling);
    }

    [Fact]
    public void TheRootItselfIsNotAFile_AndAPathBesideItWithTheSamePrefixIsOutside()
    {
        Directory.CreateDirectory(Root);
        var sibling = _dir.At("snapshot-other", "marker.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(sibling)!);
        File.WriteAllText(sibling, "x");

        Boundary().Read(Root).Served.Should().BeFalse();
        Boundary().Read(sibling).Refusal.Should().Contain("outside", "`snap` is a prefix of `snapshot-other` by characters, not by components");
    }

    /// <summary>Finding F of the risk consultations: the link check and the open were two operations on a path.</summary>
    [Fact]
    public void ALinkSwappedInBetweenTheCheckAndTheOpen_IsRefused_AndNeverQuoted()
    {
        var inside = Write(Path.Combine("dir", "inner.txt"), "inside");
        var target = _dir.At("elsewhere");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "inner.txt"), "LYNX-404");
        var boundary = Boundary();
        boundary.BeforeOpen = () =>
        {
            Directory.Delete(Path.Combine(Root, "dir"), recursive: true);
            SnapshotTestKit.LinkNow(Path.Combine(Root, "dir"), target);
        };
        try
        {
            var answer = boundary.Read(inside);

            answer.Served.Should().BeFalse("what was opened is not the file that was checked");
            answer.Text.Should().NotContain("LYNX-404");
            answer.Refusal.Should().NotContain("LYNX-404");
        }
        finally
        {
            DirectoryLink.Remove(Path.Combine(Root, "dir"));
        }
    }

    /// <summary>
    /// The cadence consultation of epics 4-5 (2026-10-12): the root's canonical path was asked for AFTER the open, so a
    /// root renamed aside and replaced by a link between the check and the open made the outside file's handle match the
    /// outside "root" — and its bytes were served. The root's identity is fixed when the boundary is made.
    /// </summary>
    [Fact]
    public void ARootSwappedForALink_BetweenTheCheckAndTheOpen_IsRefused_AndNeverQuoted()
    {
        var inside = Write(Path.Combine("dir", "inner.txt"), "inside");
        var outside = _dir.At("outside-root");
        Directory.CreateDirectory(Path.Combine(outside, "dir"));
        File.WriteAllText(Path.Combine(outside, "dir", "inner.txt"), "ROOT-SWAP-CANARY");
        var aside = _dir.At("snap-aside");
        var boundary = Boundary();
        boundary.BeforeOpen = () =>
        {
            Directory.Move(Root, aside);
            SnapshotTestKit.LinkNow(Root, outside);
        };
        try
        {
            var answer = boundary.Read(inside);

            answer.Served.Should().BeFalse("the root the boundary was made for is not the one the handle names");
            answer.Text.Should().NotContain("ROOT-SWAP-CANARY");
            answer.Refusal.Should().NotContain("ROOT-SWAP-CANARY");
        }
        finally
        {
            DirectoryLink.Remove(Root);
            if (Directory.Exists(aside))
            {
                Directory.Move(aside, Root);
            }
        }
    }
}
