using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests.Leftovers;

/// <summary>The helper through which every test here makes a scratch folder (rule §1, §2): the name from one
/// constant behind the caller's owner token, the claim written FIRST beside it, the folder made exclusively, and
/// exact teardown that never throws. Every scenario that counts what a call left behind passes a PRIVATE parent —
/// an <see cref="OwnedDir"/> of its own — and builds its names at run time from <see cref="Owned.NameBase"/>.</summary>
public sealed class OwnedTests : IDisposable
{
    private readonly OwnedScope _owned = new();

    public void Dispose() => _owned.Dispose();

    private static string Other => OwnerFixtures.Other;

    private sealed class Throwing(string why) : IDisposable
    {
        public void Dispose() => throw new IOException(why);
    }

    [Fact]
    public void A_link_inside_is_unlinked_and_never_followed()
    {
        var sentinel = _owned.Dir("sentinel");
        File.WriteAllText(Path.Combine(sentinel, "keep.txt"), "must survive");
        var parent = _owned.Dir("parent");
        var dir = OwnedDir.Create("links", parent);
        Directory.CreateDirectory(Path.Combine(dir.Path, "sub"));
        DirectoryLinks.CreateOrSkip(Path.Combine(dir.Path, "top"), sentinel);
        DirectoryLinks.CreateOrSkip(Path.Combine(dir.Path, "sub", "deep"), sentinel);

        dir.Dispose();

        Directory.Exists(dir.Path).Should().BeFalse();
        File.Exists(dir.Path + ".owner").Should().BeFalse();
        File.ReadAllText(Path.Combine(sentinel, "keep.txt")).Should().Be("must survive", "a link is removed as a link, never through");
    }

    private static Func<string> Names(params string[] names)
    {
        var queue = new Queue<string>(names);
        return () => queue.Dequeue();
    }
}
