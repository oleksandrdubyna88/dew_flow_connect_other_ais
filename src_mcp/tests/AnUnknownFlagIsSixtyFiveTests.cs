using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Scenario 21: an unknown flag is 65 (never 64) — and no run asks a client's <c>mcp get</c> or <c>list</c>. The only PreToolUse hook any run writes is the ONE AskUserQuestion group, and only when the capability record says <c>measured</c> (epoch 4 E1 s4 t2, server.md section 17.5).<</summary>
public sealed class AnUnknownFlagIsSixtyFiveTests
{
    [Theory]
    [InlineData("--nope")]
    [InlineData("--only", "claudx")]
    [InlineData("--only")]
    [InlineData("--binary", "relative/coai-mcp")]
    [InlineData("--remove", "--restore", "latest")]
    [InlineData("--dry-run", "--dry-run")]
    public async Task AWrongRequest_IsAKnownModeRefusingItsArguments_65(params string[] args)
    {
        using var world = InstallWorld.Create();

        var (code, output, err) = await world.RunAsync(args);

        code.Should().Be(65);
        err.Should().NotBeEmpty();
        output.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Undefined);
        world.Calls.Should().BeEmpty();
        Directory.GetFiles(world.Home, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }
}
