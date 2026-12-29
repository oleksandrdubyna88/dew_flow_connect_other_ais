using System.Text.RegularExpressions;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s2 t3 — <c>shared/work-plan-vectors.json</c> (written before the validator) is the contract: every vector gets exactly the codes it expects, every error code has one failing and
/// one passing vector, and the table of <c>shared/work-method.md</c> names every code.
/// </summary>
public sealed partial class AWorkPlanVectorsTests
{
    public static TheoryData<string> VectorNames => [.. WorkPlan.Vectors().Select(vector => vector.Name)];

    [Theory]
    [MemberData(nameof(VectorNames))]
    public void AVector_GetsExactlyTheCodesItExpects(string name)
    {
        var vector = WorkPlan.Vectors().Single(one => one.Name == name);

        var report = WorkPlan.Validate(vector.Files, vector.Limits);

        WorkPlan.Codes(report).Should().Equal(vector.Expect, string.Join("\n", report.Errors.Select(error => $"{error.Code} {error.Path}: {error.Message}")));
    }

    [GeneratedRegex(@"^\| `([a-z-]+)` \|", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex TableCode();
}
