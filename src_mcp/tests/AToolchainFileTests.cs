using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The toolchain file of a repository (epoch 3 E2 s1 t1): <c>.coai/toolchain.yaml</c> read through the strict YAML reader. A right file gives the projects with their commands as lists; a wrong one is
/// refused with a sentence that names the key; no file is <c>not_configured</c> — never an error and never an empty list of projects.
/// </summary>
public sealed class AToolchainFileTests
{
    /// <summary>The shape this repository's own file has (t4): block lists, because the strict subset has no flow list but <c>[]</c>.</summary>
    internal const string RightFile = """
        version: 1
        projects:
          - path: src_mcp
            adapter: dotnet
            build:
              - dotnet
              - build
              - dew_flow_connect_other_ais.slnx
              - -c
              - Debug
              - "-m:{jobs}"
            test:
              - ./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests
            memoryMb: 3000
          - path: src_vs_code
            adapter: node
        skip:
          - audit
          - coverage
        timeouts:
          build: 15m
          test: 90s
        """;

    private static ToolchainRead Read(string text) => ToolchainFile.Read(new WorkFile.Text(text.ReplaceLineEndings("\n") + "\n"));

    private static string RefusedBy(string text) => Read(text).Should().BeOfType<ToolchainRead.Refused>($"the file is wrong: {text}").Subject.Sentence;

    private static RepoToolchain Right(string text) => Read(text).Should().BeOfType<ToolchainRead.Configured>().Subject.Toolchain;

    /// <summary>One project with these lines after <c>path</c> and <c>adapter</c>.</summary>
    private static string OneProject(string lines) => $"version: 1\nprojects:\n  - path: src_mcp\n    adapter: dotnet\n{lines}";

    [Fact]
    public void AValidFile_GivesTheProjectsWithTheirBuildAndTestArgvAsLists()
    {
        var toolchain = Right(RightFile);

        toolchain.Projects.Should().HaveCount(2);
        var mcp = toolchain.Projects[0];
        mcp.Path.Should().Be("src_mcp");
        mcp.Adapter.Should().Be("dotnet");
        mcp.Build.Argv.Should().Equal("dotnet", "build", "dew_flow_connect_other_ais.slnx", "-c", "Debug", "-m:{jobs}");
        mcp.Test.Argv.Should().Equal("./src_mcp/tests/bin/Debug/net10.0/CoaiMcp.Tests");
        mcp.MemoryMb.Should().Be(3000);
        toolchain.Projects[1].Should().BeEquivalentTo(new ToolchainProject("src_vs_code", "node", ToolchainCommand.NotStated, ToolchainCommand.NotStated, null));
        toolchain.Skip.Should().Equal("audit", "coverage");
        toolchain.Timeouts.Should().Be(new ToolchainTimeouts(TimeSpan.FromMinutes(15), TimeSpan.FromSeconds(90)));
    }

    public static TheoryData<string, string> ArgvsThatAreNotListsOfStrings => new()
    {
        { "build", "    build: dotnet build\n" },
        { "build", "    build:\n      - dotnet\n      - 4\n" },
        { "build", "    build:\n      - dotnet\n      - true\n" },
        { "build", "    build:\n      - dotnet\n      - key: value\n" },
        { "build", "    build:\n      - dotnet\n      -\n" },
        { "test", "    test: ./run-tests\n" },
        { "test", "    test:\n      - ./run-tests\n      - 7\n" },
    };

    private static string Quoted(string value) => $"\"{value.Replace("\\", "\\\\", StringComparison.Ordinal)}\"";

    [Theory]
    [InlineData("--token=ghp_0123456789abcdef0123456789abcdef0123")]
    [InlineData("password=hunter2hunter2")]
    public void ASecretInAnArgv_IsRefused_NamingTheKey(string argument)
    {
        var sentence = RefusedBy(OneProject($"    build:\n      - tool\n      - \"{argument}\"\n"));

        sentence.Should().Contain("'build'").And.NotContain(argument, "the refusal must not repeat the secret it refuses");
    }
}
