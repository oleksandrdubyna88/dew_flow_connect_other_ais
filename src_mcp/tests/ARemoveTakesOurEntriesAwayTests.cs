using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Scenario 17: <c>--remove</c> — our entries are gone, all else equal; a second <c>--remove</c> is <c>none</c>; an entry that is not ours is left alone.</summary>
public sealed class ARemoveTakesOurEntriesAwayTests
{

    [Fact]
    public async Task AnEntryNamedCoaiThatIsNotOurs_IsLeftAlone()
    {
        using var world = InstallWorld.Create(codex: false);
        var wrapped = """{ "mcpServers": { "coai": { "type": "stdio", "command": "wsl.exe" } } }""";
        world.Put(world.ClaudeJson, wrapped);

        var (code, output, _) = await world.RunAsync("--remove");

        code.Should().Be(0);
        output.Action("claude").Should().Be("none");
        world.ClaudeJsonText.Should().Be(wrapped);
    }
}
