using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The name a person reads in the three lists of the sidebar (issue #1264): never the owner, never an address, and the same from every worktree.</summary>
public sealed class TheRepositoryNameTests
{
    [Theory]
    [InlineData("git@example.org:someone/shop.git", "shop")]
    [InlineData("https://someone:secret@example.org/someone/shop/", "shop")]
    [InlineData("https://example.org/someone/shop.git?token=made/up", "shop")]
    [InlineData("C:\\work\\shop.git", "shop")]
    [InlineData("", "main-checkout")]
    public void It_is_the_last_part_of_origin_or_else_the_folder_of_the_main_checkout(string origin, string name)
    {
        using var root = TempDir.For("coai-name-");
        var (main, tree) = (root.At("main-checkout"), root.At("wt-some-folder"));
        var inside = Path.Combine(main, ".git", "worktrees", "wt-some-folder");
        Directory.CreateDirectory(inside);
        Directory.CreateDirectory(tree);
        File.WriteAllText(Path.Combine(main, ".git", "HEAD"), "ref: refs/heads/main\n");
        File.WriteAllText(Path.Combine(main, ".git", "config"), origin.Length == 0 ? "[core]\n\tbare = false\n" : $"[remote \"upstream\"]\n\turl = x/other\n[remote \"origin\"]\n\turl = {origin}\n");
        File.WriteAllText(Path.Combine(inside, "commondir"), "../..\n");
        File.WriteAllText(Path.Combine(inside, "HEAD"), "ref: refs/heads/feature\n");
        File.WriteAllText(Path.Combine(tree, ".git"), $"gitdir: {inside}\n");

        RepositoryName.Of(tree).Should().Be(name);
        RepositoryName.Of(main).Should().Be(name);
    }

    [Fact]
    public void A_folder_that_is_no_checkout_is_its_own_name()
    {
        using var root = TempDir.For("coai-name-");
        var folder = root.At("notes");
        Directory.CreateDirectory(folder);

        RepositoryName.Of(folder).Should().Be("notes");
    }
}
