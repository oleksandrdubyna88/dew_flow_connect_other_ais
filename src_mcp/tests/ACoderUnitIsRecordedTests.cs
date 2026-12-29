using System.Text.Json;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s6, the recorded change: the properties of the coder's unit are written into the job's record, one file for each launch (<c>attempts/&lt;n&gt;/unit-&lt;part&gt;.json</c>) — the unit lives for seconds and an observer that looks for it afterwards finds nothing
/// (the pool-key proof, t5, could not read them). The file holds property NAMES and non-secret values, the network state with its reason, the preflight rows and the submodule mounts; it never holds an Environment value, whatever is in the list it is made from.
/// </summary>
public sealed class ACoderUnitIsRecordedTests
{
    private const string Secret = "sk-ant-oat01-this-text-must-never-be-in-a-record";

    private static BoundaryRecord Record(params string[] properties) =>
        new(BoundaryRecord.UnitBoundary, properties, "host", "the CLI talks to its vendor", [new PreflightRow("worktree-write", true, "a file was written in the worktree")]);

    [Theory]
    [InlineData("Environment")]
    [InlineData("EnvironmentFile")]
    [InlineData("SetCredential")]
    [InlineData("LoadCredential")]
    [InlineData("PassEnvironment")]
    public void AnEnvironmentLikeProperty_IsRecordedByNameOnly_NeverItsValue(string name)
    {
        using var folder = TempDir.For("cur-");

        CoderUnitRecord.Write(folder.Path, "c1", "coai-coder-j1-c1", Record($"{name}=CLAUDE_CODE_OAUTH_TOKEN={Secret}", "Nice=10"), CoderMounts.None);

        var text = File.ReadAllText(Path.Combine(folder.Path, "unit-c1.json"));
        text.Should().NotContain(Secret).And.NotContain("sk-ant");
        using var json = JsonDocument.Parse(text);
        var entry = json.RootElement.GetProperty("properties").EnumerateArray().First();
        entry.GetProperty("name").GetString().Should().Be(name);
        entry.GetProperty("value").GetString().Should().Be("(withheld)");
    }
}
