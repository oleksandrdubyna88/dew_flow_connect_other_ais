using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One bad field in one reviewer row costs THAT row only (research/PLAN_one_bad_field_keeps_the_rows.md).
/// </summary>
/// <remarks>
/// Before this, a member of the wrong JSON type (<c>"timeoutMinutes":"30"</c>) made the whole `COAI_VENDORS` list
/// unreadable: zero rows, and the caller then ran the shipped pair — reviewers the person never chose — with nothing said.
/// A null row did worse: it threw out of <c>FromEnvironment</c>.
/// </remarks>
public sealed class OneBadFieldCostsItsRowOnlyTests : IDisposable
{
    private readonly TempDir _data = TempDir.For("coai-bad-field-");

    public void Dispose() => _data.Dispose();

    private const string Gemini = """{"id":"gemini","runtime":"gemini"}""";

    private static PanelSettings From(string vendors) =>
        PanelSettings.FromEnvironment(name => name == "COAI_VENDORS" ? vendors : null);

    [Theory]
    [InlineData("\"timeoutMinutes\":\"30\"")]
    [InlineData("\"timeoutMinutes\":30.5")]
    [InlineData("\"timeoutMinutes\":30.0")]
    [InlineData("\"timeoutMinutes\":99999999999")]
    [InlineData("\"plan\":\"false\"")]
    [InlineData("\"model\":5")]
    [InlineData("\"price\":{\"in\":\"3\"}")]
    [InlineData("\"stream\":1")]
    [InlineData("\"document\":\"no\"")]
    public void AWrongTypeInOneRow_CostsOnlyThatRow(string badMember)
    {
        var rows = PanelSettings.ParseVendors($$"""[{"id":"claude","runtime":"claude",{{badMember}}},{{Gemini}}]""");

        rows.Select(row => row.Provider).Should().Equal("gemini");
    }

    [Theory]
    [InlineData("[null]", "it is null, not a row")]
    [InlineData("[5]", "it is a number, not a row")]
    [InlineData("""[{"id":5}]""", "its member id has a value of the wrong JSON type")]
    [InlineData("""[{"runtime":"claude","timeoutMinutes":"30"}]""", "its member timeoutMinutes has a value of the wrong JSON type")]
    public void ARefusedRowWithNoId_StillRunsNoReviewerThePersonDidNotChoose(string vendors, string why)
    {
        var settings = From(vendors);

        settings.Providers.Should().BeEmpty("a row the person wrote must never be replaced by codex and antigravity");
        settings.UnrecognisedSettings.Should().ContainSingle()
            .Which.Should().Match<UnrecognisedSetting>(one =>
                one.Key == "COAI_VENDORS[row 1 of 1]" && one.Sentence.Contains(why, StringComparison.Ordinal));
    }
}
