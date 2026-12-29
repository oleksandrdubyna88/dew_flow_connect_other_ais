using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A document session is identified by the DOCUMENT, and a code session is identified exactly as it
/// always was.
/// </summary>
/// <remarks>
/// <para>The plan's first draft keyed a document session by the content HASH of the document, and
/// six findings across all three vendors killed it in one round: edit the document between rounds
/// and the key changes, so the previous round is orphaned UNRESOLVED and the
/// <c>resolve</c>-then-repeat loop the tool's own contract promises cannot work at all. What is
/// keyed is the document's IDENTITY — a path, or the name a caller gave raw text — which survives
/// every edit. The content hash survives as the per-round snapshot, which is a different job.</para>
/// <para>The load-bearing test here is the dull one: a two-argument key is byte-identical to what it
/// has always been. Every session file on this machine and on every other one is named by a hash of
/// that string.</para>
/// </remarks>
public sealed class ADocumentSessionIsKeptApartTests
{
    private static SessionState Fresh(Stage stage = Stage.PlanReview) =>
        new("s1", "/repo", "main", PanelConfig.Uniform(3, 5)) { Stage = stage };

    /// <summary>A document session: the same state carrying the document it is about.</summary>
    private static SessionState Doc(Stage stage = Stage.DocumentReview) =>
        Fresh(stage) with { Document = "docs/spec.md" };

    /// <summary>
    /// A sibling directory differing only in CASE is not inside, where the disk says it is not.
    /// </summary>
    /// <remarks>
    /// Both sides were lower-cased, so on Linux <c>/tmp/Repo/secrets.md</c> passed containment
    /// against <c>/tmp/repo</c> as <c>repo/secrets.md</c> — read, and sent to three vendors. codex
    /// called it Blocking; gemini found the same root cause from the identity end.
    /// </remarks>
    [Fact]
    public void ACaseDifferentSibling_IsNotInsideWhereTheDiskSaysItIsNot()
    {
        var inside = DocumentId.Of("/fake/repo", "/fake/Repo/secrets.md");

        if (OperatingSystem.IsWindows())
        {
            inside.Should().Be("secrets.md", "Windows really does treat those as one directory");
        }
        else
        {
            inside.Should().BeEmpty("/fake/Repo and /fake/repo are two directories on this filesystem");
        }
    }
}
