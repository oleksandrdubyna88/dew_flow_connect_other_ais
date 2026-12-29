using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The release's publish-output check, RUN, against directories built to be wrong on purpose.
/// </summary>
/// <remarks>
/// <para><b>Release-only shell is shell nothing executes until the day it matters.</b> This check
/// was four lines inside `release.yml`, three times over, and the copies had already drifted:</para>
/// <code>NATIVE=$(ls out/*e_sqlite3* 2>/dev/null | head -1); if [ -z "$NATIVE" ]; then …</code>
/// <para>`ls … | head -1` answers the same empty string whether the glob matched nothing or the
/// directory could not be read, and it TRUNCATES a name containing a newline — measured: with a file
/// called `a\nb_e_sqlite3.so` it set NATIVE to `out/a`, and the release would have shipped without
/// the library the step had just said it verified.</para>
/// <para>So the condition is a file, and this suite executes it. The reviewer asked for exactly
/// this: "Add hermetic tests that run on ordinary pushes and cover these failure paths before
/// merging." (CodeRabbit, #370 — the same move `archive-carries.sh` made after #328.)</para>
/// </remarks>
public sealed class ThePublishOutputCheckTests
{
    /// <summary>What the mcp job asks of its publish output, spelled the way it spells it.</summary>
    private static readonly string[] WhatTheMcpJobWants = ["*e_sqlite3*", "*tree-sitter*"];

    /// <summary>The omission that shipped: `mcp-v0.18.1` had no `e_sqlite3` beside the binary.</summary>
    [Fact]
    public void AMissingNativeLibraryIsRefused()
    {
        var dir = Output("coai-mcp", "libtree-sitter-c-sharp.so");

        var (code, error) = Check(dir, WhatTheMcpJobWants);

        code.Should().Be(1, "the server would ship unable to open its own database");
        error.Should().Contain("does not carry *e_sqlite3*");
    }

    /// <summary>A directory of empty files, the way `dotnet publish` leaves one.</summary>
    private static string Output(params string[] names)
    {
        var work = TempDir.For("publish-output-check-");
        var output = Directory.CreateDirectory(Path.Combine(work.Path, "out"));
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(output.FullName, name), string.Empty);
        }

        return output.FullName;
    }

    /// <summary>Run the real script the real way: from the workspace, naming the directory relatively.</summary>
    private static (int Code, string Error) Check(string directory, params string[] wanted)
    {
        var parent = Path.GetDirectoryName(directory)!;
        var arguments = new List<string> { Path.GetFileName(directory) };
        arguments.AddRange(wanted);

        return ShellScript.Run("publish-output-carries.sh", parent, [.. arguments]);
    }
}
