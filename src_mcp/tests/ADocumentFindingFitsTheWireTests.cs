using CoaiMcp.Core.Findings;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A document reviewer's answer survives the wire — and its summary reaches the caller.
/// </summary>
/// <remarks>
/// <para>This is the defect that would have shipped a green build over a broken feature. The six
/// categories are about CODE, and <see cref="ReviewParser"/> turns anything else into a
/// <see cref="RejectedEntry"/> — so a requirements reviewer answering <c>completeness</c> had every
/// finding dropped, while codex, whose schema the API enforces, would have been refused outright.
/// Nothing about that is visible from the roles page.</para>
/// <para><c>notes</c> is the other half of what the manager asked for. A round returns findings and a
/// verdict; a summary is neither, and there was no channel for one.</para>
/// </remarks>
public sealed class ADocumentFindingFitsTheWireTests
{
    private static string OneFinding(string category) => $$"""
        {"findings": [
          {"severity": "major", "category": "{{category}}", "file": null, "line": null,
           "title": "the acceptance criteria are not testable",
           "why": "nothing says what 'fast' means", "fix": "name a number"}
        ]}
        """;

    private static NormalisedReview Parsed(string json) =>
        ReviewParser.Parse(json, "codex").Should().BeOfType<ParseOutcome.Success>().Subject.Review;

    [Theory]
    [InlineData("clarity", Category.Clarity)]
    [InlineData("completeness", Category.Completeness)]
    [InlineData("consistency", Category.Consistency)]
    [InlineData("feasibility", Category.Feasibility)]
    public void ADocumentCategory_BecomesAFinding(string said, Category expected)
    {
        var review = Parsed(OneFinding(said));

        review.Rejected.Should().BeEmpty("a document reviewer answered a document category");
        review.Findings.Should().ContainSingle().Which.Category.Should().Be(expected);
    }
}
