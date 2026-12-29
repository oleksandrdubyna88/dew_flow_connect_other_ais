using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Rounds;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What git's <c>ls-tree -l -z</c> said about a path, and what a PLAN requires of that entry — both pure, the records
/// below are the strings git printed (measured, git 2.55).
/// </summary>
public sealed class ATreeEntryIsReadExactlyTests
{
    private const string PlanOid = "707279fd268816a6390d22d1db277a907635e45f";
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>One record as git prints it: <c>mode type oid SP %7s TAB path NUL</c>.</summary>
    private static string Record(string mode, string type, string oid, string size, string path) =>
        $"{mode} {type} {oid} {size,7}\t{path}\0";

    private static TreeListing Listing(string mode, string type, long size, string path = "plan.md") =>
        new([new TreeEntry(mode, type, PlanOid, size, path)], string.Empty);

    private static string RefusedBy(TreeListing listing, string path = "plan.md") =>
        PlanEntry.Pick(listing, path, Sha).Should().BeOfType<EntryVerdict.Refused>().Subject.Sentence;

    [Fact]
    public void ARecord_IsModeTypeOidPaddedSizeTabPath()
    {
        var output =
            Record("100644", "blob", PlanOid, "11", "plan.md") +
            Record("100755", "blob", PlanOid, "263170", "big.md") +
            Record("100644", "blob", PlanOid, "10000000", "huge.md");

        var listing = TreeEntries.Parse(output);

        listing.Entries.Should().HaveCount(3, "one, two and zero extra spaces of padding are all the same grammar");
        listing.Malformed.Should().BeEmpty();
        listing.Entries.Should().Equal(
            new TreeEntry("100644", "blob", PlanOid, 11, "plan.md"),
            new TreeEntry("100755", "blob", PlanOid, 263170, "big.md"),
            new TreeEntry("100644", "blob", PlanOid, 10000000, "huge.md"));
    }
}
