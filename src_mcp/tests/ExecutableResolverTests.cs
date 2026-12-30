using Xunit;
using CoaiMcp.Runners.Processes;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// The npm-shim gap, found by the second real run: `codex` on Windows is `codex.cmd`, and
/// Process.Start does not consult PATHEXT.
/// </summary>
public sealed class ExecutableResolverTests
{
    private const string Path1 = @"C:\Users\ada\AppData\Roaming\npm";

    /// <summary>npm's three shims: the extensionless shell script is the one that cannot be started.</summary>
    private static readonly HashSet<string> NpmDir =
    [
        @$"{Path1}\codex",
        @$"{Path1}\codex.cmd",
        @$"{Path1}\codex.ps1",
    ];

    private static string Resolve(string command, string? path = Path1, HashSet<string>? files = null) =>
        ExecutableResolver.Resolve(command, isWindows: true, path, (files ?? NpmDir).Contains);

    [Fact]
    public void BareName_ResolvesToTheCmdShim_NotTheExtensionlessScript() =>
        Resolve("codex").Should().Be(@$"{Path1}\codex.cmd",
            "the extensionless file is a shell script Process.Start cannot execute");

    [Theory]
    [InlineData(".")]
    [InlineData("C:")]
    public void ARelativeFolderOfPath_IsPassedOver(string relative) =>
        Resolve("codex", $"{relative};\"{Path1}\"", [.. NpmDir, $@"{relative}\codex.cmd"]).Should().Be(@$"{Path1}\codex.cmd",
            "a relative entry is a folder below wherever coai-mcp runs, which can be a project");
}
