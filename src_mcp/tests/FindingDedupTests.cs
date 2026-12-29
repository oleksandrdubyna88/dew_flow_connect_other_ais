using System.Collections.Immutable;
using Xunit;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using FluentAssertions;

namespace CoaiMcp.Tests;

public sealed class FindingDedupTests
{
    private static Finding F(
        string provider,
        string file = "src/Auth.cs",
        int line = 40,
        Category category = Category.Security,
        Severity severity = Severity.Major,
        string title = "token compared with ==") =>
        new(severity, category, file, line, title, "why", "fix", [provider]);

    [Fact]
    public void TheSameDefectInDifferentWords_Merges_WhenFileAndLineAnchorIt()
    {
        // Verbatim from the real run of 2026-08-31: two reviewers, one path-traversal defect at
        // Store.cs:10, 0.43 similar by title — counted twice under a single strict threshold.
        var merged = FindingDedup.Merge([
            F("codex", file: "src/Store.cs", line: 10,
              title: "Unvalidated paste IDs can escape the configured storage root"),
            F("gemini", file: "src/Store.cs", line: 10,
              title: "Unvalidated paste IDs allow writes and reads outside the configured root"),
        ]);

        merged.Should().ContainSingle("a gate whose count grows with the number of reviewers is the bug dedup exists to prevent")
            .Which.Providers.Should().BeEquivalentTo("codex", "gemini");
    }

    [Fact]
    public void DifferentRemarks_OnTheSameLine_StayTwoFindings() =>
        FindingDedup.Merge([
            F("codex", title: "token compared with =="),
            F("gemini", title: "missing cancellation token on the request path"),
        ]).Should().HaveCount(2);

    [Fact]
    public void SeverityDisagreement_ResolvesTowardCaution()
    {
        var merged = FindingDedup.Merge([
            F("codex", severity: Severity.Major),
            F("gemini", severity: Severity.Blocking),
        ]);

        merged.Should().ContainSingle().Which.Severity.Should().Be(Severity.Blocking);
    }
}
