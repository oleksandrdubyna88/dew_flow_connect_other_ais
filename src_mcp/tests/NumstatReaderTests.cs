using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The numstat shapes, exhaustively, without a repository.
/// </summary>
/// <remarks>
/// <see cref="ContextAssemblerRenameTests"/> proves the parser against real git, which is what
/// settles whether the SHAPE below is git's. These prove the parser against every shape at once,
/// including the ones a fixture repository is awkward to produce — a path with a newline in it is
/// legal on Linux and cannot be created on Windows at all.
/// <para>Every fixture here was copied from the output of a real <c>git diff --numstat -z</c> on
/// 2026-09-10, with the NUL bytes written as <c>\0</c>. A shape invented from the manual would prove
/// only that the parser reads what its author imagined.</para>
/// </remarks>
public sealed class NumstatReaderTests
{

    [Fact]
    public void APathWithATabOrANewlineSurvivesWholeBecauseTheSeparatorIsNeither()
    {
        // Legal names on Linux, and the reason the field separator has to be NUL rather than
        // anything a filesystem allows. Neither can be created on Windows, so this is the only place
        // either is exercised — and a fixture rather than a repository for that reason.
        //
        // The FIRST version of this test asserted `src/od`, the truncated value, as though it were
        // right: the parser split on every tab, and the test was written from the parser instead of
        // from the guarantee. Six reviewers across two vendors caught it in one round. A path with a
        // tab in it that arrives shortened matches nothing, so the file reaches the reviewer named
        // with an empty diff — this class's own defect, one line below the fix for it, and a way for
        // a contributor to hide a file from review by naming it.
        var changes = NumstatReader.Read("1\t0\tsrc/od\td.cs\0" + "1\t0\tsrc/two\nlines.cs\0").ToList();

        changes.Select(c => c.Path).Should().Equal(
            ["src/od\td.cs", "src/two\nlines.cs"],
            "the path is everything after the SECOND tab — a tab inside a name is part of the name, "
            + "and NUL is what separates one record from the next");
    }
}
