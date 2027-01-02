using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>What <c>coai-mcp --help</c> prints names every mode the program knows: fifteen were missing, and nobody was told (issue #1281).</summary>
public sealed class TheHelpNamesEveryModeTests
{
    [Fact]
    public void EveryModeTheProgramKnowsIsInItsHelp()
    {
        // The whole word, so that `--findings-many` does not stand in for `--findings`.
        var missing = Program.Modes.Keys.Where(mode => !Regex.IsMatch(Program.HelpText, $"`{Regex.Escape(mode)}[`\\s]"));

        missing.Should().BeEmpty("a person finds a mode only in the help");
    }
}
