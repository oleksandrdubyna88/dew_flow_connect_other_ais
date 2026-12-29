using System.Text;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Feature;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The two <c>git cat-file</c> answers the feature outline reads: sizes before content, and content cut
/// by the size git declared — with a non-UTF-8 blob reported, not allowed to mis-slice the ones after it.
/// </summary>
public sealed class CatFileTests
{
    private const string OidA = "1111111111111111111111111111111111111111";
    private const string OidB = "2222222222222222222222222222222222222222";

    /// <summary>
    /// A submodule — a gitlink — EXISTS: git answers it with two fields, <c>&lt;oid&gt; submodule</c>, and no
    /// size, because the commit it names is not in this repository (§9.31).
    /// </summary>
    /// <remarks>
    /// The shape is git's, read off a real repository (git 2.55, <c>printf 'HEAD:mod\n' | git cat-file
    /// --batch-check</c>), not guessed: the fixture above guessed <c>&lt;oid&gt; commit 0</c> for a submodule,
    /// which git never prints, and the parser that accepted only three fields read the real answer as
    /// missing — so the D26 live run's pack named <c>.agents/conventions</c> "deleted at head".
    /// </remarks>
    [Fact]
    public void BatchCheck_ReadsASubmodulesTwoFieldAnswer_AsACommitThatExists()
    {
        var objects = CatFile.ParseCheck($"{OidA} submodule\n{OidB} blob 3\n", 2);

        objects[0].Exists.Should().BeTrue("a submodule at head is not a deletion");
        objects[0].Should().Be(new GitObject(OidA, "commit", -1), "the gitlink names a commit, of no size this repository knows");
        objects[0].IsBlob.Should().BeFalse("and it is never read as a file");
        objects[1].Should().Be(new GitObject(OidB, "blob", 3), "the line after it is still read in its place");
    }

    [Fact]
    public void Batch_CutsEachBlobAtItsDeclaredByteSize_MultiByteCharactersIncluded()
    {
        var first = "class Café {}\n";
        var second = "x\ny";
        var output = $"{OidA} blob {Encoding.UTF8.GetByteCount(first)}\n{first}\n{OidB} blob {Encoding.UTF8.GetByteCount(second)}\n{second}\n";

        var blobs = CatFile.ParseBatch(output, [new GitObject(OidA, "blob", Encoding.UTF8.GetByteCount(first)), new GitObject(OidB, "blob", Encoding.UTF8.GetByteCount(second))]);

        blobs.Should().Equal(new BlobText(first, true), new BlobText(second, true));
    }
}
