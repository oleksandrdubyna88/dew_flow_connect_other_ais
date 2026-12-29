using Xunit;
using CoaiMcp.Core.Context;
using FluentAssertions;

namespace CoaiMcp.Tests;

public sealed class DiffShaperTests
{

    [Fact]
    public void OverCapDiff_NamesEveryElidedFileWithItsSize()
    {
        var big = new string('x', 300);
        var shaped = DiffShaper.Shape(
            [
                new FileDiff("src/Small.cs", "tiny\n"),
                new FileDiff("src/Big.cs", big),
                new FileDiff("src/AlsoBig.cs", big),
            ],
            maxBytes: 100);

        shaped.Text.Should().Contain("tiny", "the files inside the budget still ride whole");
        shaped.Elided.Should().HaveCount(2);
        shaped.Text.Should().Contain("src/Big.cs (300 bytes").And.Contain("src/AlsoBig.cs (300 bytes");
        shaped.Text.Should().Contain("your view is partial");
    }
}
