using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The walk that finds the Git repositories beneath a granted parent folder (E1.1 of
/// <c>research/PLAN_vibe_reads_a_folder_of_repositories.md</c>; D2, D3's folder bound, D7): pure over a listing seam, so no test
/// here touches the disk except the one over <see cref="FolderListings.Read"/>.
/// </summary>
public sealed class RepositoryWalkTests
{
    private static readonly string Root = Path.GetFullPath("walk-root");

    private static FolderEntry Dir(string name) => new(name, EntryKind.Folder);

    private static FolderEntry GitDir => new(".git", EntryKind.Folder);

    private static string At(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>A fake disk: what each path lists as, and the paths the walk asked for — an unknown path lists as empty.</summary>
    private sealed class Disk
    {
        private readonly Dictionary<string, FolderListing> _listings = [];

        public List<string> Asked { get; } = [];

        public Disk Has(string path, params FolderEntry[] entries)
        {
            _listings[path] = new FolderListing.Listed(entries);

            return this;
        }

        public Disk TooMany(string path)
        {
            _listings[path] = new FolderListing.TooMany();

            return this;
        }

        /// <summary>The paths the walk only looked for a <c>.git</c> in — the folders of the deepest level, never listed.</summary>
        public List<string> Probed { get; } = [];

        public FolderListing List(string path)
        {
            Asked.Add(path);

            return Listing(path);
        }

        /// <summary>What <see cref="FolderListings.GitEntryOf"/> answers: the folder's <c>.git</c> entry, none, or why not.</summary>
        public FolderListing Probe(string path)
        {
            Probed.Add(path);

            return Listing(path) is FolderListing.Listed listed
                ? new FolderListing.Listed([.. listed.Entries.Where(entry => entry.Name == ".git")])
                : Listing(path);
        }

        private FolderListing Listing(string path) =>
            _listings.TryGetValue(path, out var listing) ? listing : new FolderListing.Listed([]);
    }

    private static WalkOutcome Walk(Disk disk, CancellationToken ct = default) => RepositoryWalk.Find(Root, disk.List, disk.Probe, ct);

    private static WalkOutcome.Found Found(WalkOutcome outcome) =>
        outcome.Should().BeOfType<WalkOutcome.Found>("the walk found what it was asked for, not a refusal").Subject;

    private static string[] Relative(WalkOutcome.Found found) => [.. found.Repositories.Select(one => string.Join('/', one.Segments))];

    [Fact]
    public void AHiddenFolder_NodeModules_AndALink_AreNeverEntered()
    {
        var disk = new Disk()
            .Has(Root, Dir(".hidden"), Dir("node_modules"), Dir("Bin"), Dir("obj"), new FolderEntry("link-repo", EntryKind.Link), Dir("plain"))
            .Has(At(".hidden"), GitDir)
            .Has(At("node_modules"), GitDir)
            .Has(At("Bin"), GitDir)
            .Has(At("obj"), GitDir)
            .Has(At("link-repo"), GitDir)
            .Has(At("plain"), GitDir);

        var found = Found(Walk(disk));

        found.Repositories.Should().HaveCount(1);
        Relative(found).Should().Equal("plain");
        disk.Asked.Should().Equal([Root, At("plain")], "none of the skipped entries is listed, and none of them says a word");
        found.Notes.Should().BeEmpty();
    }

    private static IReadOnlyList<FolderEntry> Entries(FolderListing listing) =>
        listing.Should().BeOfType<FolderListing.Listed>().Subject.Entries;
}
