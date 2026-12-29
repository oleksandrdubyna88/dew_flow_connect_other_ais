using CoaiMcp.Core.Catalog;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A row's <c>fast</c> crosses from the settings file to every launch of the row (research/PLAN_fast_mode.md, Story A):
/// parsed by the reviewer row's parser, absent or unknown read as Off (the owner's default), carried by the reviewer
/// roster, the consultation and the question row alike — and listed in <c>--features</c> as <c>fastMode</c>, so the
/// extension sends it only to a binary that reads it.
/// </summary>
public sealed class ARowsFastModeReachesItsLaunchesTests
{
    private static FastMode Parsed(string field) =>
        PanelSettings.ParseVendors("[{\"id\":\"codex\",\"runtime\":\"codex\"" + field + "}]")[0].Fast;

    [Theory]
    [InlineData(",\"fast\":\"on\"", FastMode.On)]
    [InlineData(",\"fast\":\"cli\"", FastMode.Cli)]
    [InlineData(",\"fast\":\"off\"", FastMode.Off)]
    [InlineData(",\"fast\":\" On \"", FastMode.On)]
    [InlineData("", FastMode.Off)]
    [InlineData(",\"fast\":\"turbo\"", FastMode.Off)]
    public void TheRowsFast_IsParsed_AbsentOrUnknownIsOff(string field, FastMode expected)
    {
        Parsed(field).Should().Be(expected);
    }
}
