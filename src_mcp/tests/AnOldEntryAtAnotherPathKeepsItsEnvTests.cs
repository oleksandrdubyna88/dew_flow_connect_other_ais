using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Scenario 4: an old <c>coai</c> entry at another path — one entry after, the new command, the same env and arguments (claude and codex).</summary>
public sealed class AnOldEntryAtAnotherPathKeepsItsEnvTests
{
    [Fact]
    public async Task Claude_TheCommandMoves_TheEnvAndArgsStay()
    {
        using var world = InstallWorld.Create();
        InstallOutput.WithOldEntries(world);

        var (code, output, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        var entry = InstallOutput.ClaudeEntry(world.ClaudeJsonText)!;
        entry["command"]!.GetValue<string>().Should().Be(world.Binary);
        entry["env"]!["COAI_DATA_DIR"]!.GetValue<string>().Should().Be("/data/coai");
        entry["env"]!["COAI_DATA_SIDE"]!.GetValue<string>().Should().Be("wsl");
        entry["args"]![0]!.GetValue<string>().Should().Be("--x");
        entry["type"]!.GetValue<string>().Should().Be("stdio", "every key of the old entry is kept");
        output.Action("claude").Should().Be("update");
        output.Target("claude").GetProperty("after").GetProperty("envKeys").EnumerateArray().Select(one => one.GetString()).Should().BeEquivalentTo(["COAI_DATA_DIR", "COAI_DATA_SIDE"]);
        output.ToString().Should().NotContain("/data/coai", "env names are printed, never values");
    }
}
