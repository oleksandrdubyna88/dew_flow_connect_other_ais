using CoaiMcp.Runners.Git;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>.gitmodules</c> is a file inside the repository under review, so everything it says is input
/// rather than fact — and one of the two things read out of it (the submodule NAME) decides whether
/// a round stays offline or quietly goes to the network.
/// </summary>
public sealed class GitModulesTests
{

    /// <summary>
    /// The name lands in a git CONFIG KEY (<c>-c submodule.&lt;name&gt;.url=…</c>), so it is the half
    /// that can set something nobody asked for.
    /// </summary>
    [Theory]
    [InlineData("foo.url=https://evil.example/x")]
    [InlineData("foo\n[core]\nsshCommand")]
    [InlineData("foo bar")]
    [InlineData("")]
    public void ANameThatCouldSpellAnotherConfigKey_IsNotAMount(string name)
    {
        GitModules.IsSafeMountName(name).Should().BeFalse();
        GitModules.Parse($"[submodule \"{name}\"]\n\tpath = ok/here\n").Should().BeEmpty();
    }
}
