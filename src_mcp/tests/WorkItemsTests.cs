using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The <c>workItem</c> argument is a relative path inside the repository, in one spelling, or nothing (coai v2 E3.S8, task t1, dod d1 and d2).
/// </summary>
public sealed class WorkItemsTests
{

    [Theory]
    [InlineData("../outside")]
    [InlineData("v2/../../outside")]
    [InlineData("v2/epoch-1/..")]
    [InlineData("..\\outside")]
    [InlineData("/etc/passwd")]
    [InlineData("\\\\server\\share\\x")]
    [InlineData("C:\\work\\repo")]
    [InlineData("C:/work/repo")]
    [InlineData(".")]
    [InlineData("./")]
    [InlineData("//")]
    [InlineData("v2/epoch-1\u0000/x")]
    [InlineData("v2/epoch-1\n/x")]
    public void APathThatCouldLeaveTheRepository_OrNamesNoItem_IsRefused_WithTheCure(string given)
    {
        var (item, refusal) = WorkItems.Check(given);

        item.Should().BeEmpty();
        refusal.Should().StartWith("workItem ").And.Contain("leave `workItem` out", "the sentence says what to do");
    }
}
