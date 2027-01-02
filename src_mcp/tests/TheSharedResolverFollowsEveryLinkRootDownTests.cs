using System.Diagnostics;
using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <see cref="RealPath"/> is <c>realpath(3)</c>: root-down, a stack of pending segments, a link's RAW text pushed in front of
/// the rest, one budget of 40 link expansions, and a failure — never a guess — for everything it cannot follow to the end.
/// </summary>
/// <remarks>
/// The behaviour at the three sites that use it is pinned in <c>ALinkCannotCarryTheReaderOutsideTests</c>,
/// <c>AWorktreeIsOursOnlyByItsRealPathTests</c> and <c>AWorktreePathIsComparedByItsRealPathTests</c>; this file is the resolver
/// itself, on real links and — for the Windows shapes no Linux disk can make — on a stood-in entry reader.
/// </remarks>
public sealed class TheSharedResolverFollowsEveryLinkRootDownTests : IDisposable
{
    private readonly TempDir _work = TempDir.For("realpath-unit-");
    private readonly string _real;

    public TheSharedResolverFollowsEveryLinkRootDownTests()
    {
        _real = RealPath.Resolve(_work.Path) is { Ok: true } real ? real.Path : _work.Path;
        Directory.CreateDirectory(Path.Combine(_real, "a", "b"));
        File.WriteAllText(Path.Combine(_real, "a", "b", "f.txt"), "f");
    }

    public void Dispose() => _work.Dispose();

    private string At(params string[] parts) => Path.Combine([_real, .. parts]);

    private static void Link(string link, string text)
    {
        try
        {
            File.CreateSymbolicLink(link, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Assert.Skip($"this machine cannot create a symbolic link: {e.Message}");
        }
    }

    [Fact]
    public void ADanglingLink_IsALinkNotAMissingEntry()
    {
        Link(At("dangling"), At("a", "nowhere"));

        RealPath.Lstat(At("dangling")).Kind.Should().Be(EntryKind.Link);
        RealPath.Lstat(At("a", "nowhere")).Kind.Should().Be(EntryKind.Missing);
        RealPath.Resolve(At("dangling", "x")).Path.Should().Be(At("a", "nowhere", "x"), "its target is walked like any other");
    }

    [Fact]
    public void ALoop_FailsPromptly()
    {
        Link(At("x"), At("y"));
        Link(At("y"), At("x"));
        var clock = Stopwatch.StartNew();

        var result = RealPath.Resolve(At("x"));

        result.Ok.Should().BeFalse();
        result.Why.Should().Contain("40");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30), "a loop that is not seen never ends");
    }

    [Fact]
    public void AnIoErrorIsAFailure_NotTheSpelling()
    {
        var result = RealPath.Resolve(At("a", "b"), read: _ => throw new IOException("the disk would not say"));

        result.Ok.Should().BeFalse();
        result.Why.Should().Contain("the disk would not say");
    }

    [Fact]
    public void ResolveParent_DoesNotFollowTheLastName()
    {
        Link(At("a", "leaf"), At("a", "b"));

        RealPath.ResolveParent(At("a", "leaf")).Path.Should().Be(At("a", "leaf"));
        RealPath.Resolve(At("a", "leaf")).Path.Should().Be(At("a", "b"));
    }
}
