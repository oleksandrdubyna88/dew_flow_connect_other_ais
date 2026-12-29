using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Scenario 20: <c>CLAUDE_CONFIG_DIR</c> and <c>CODEX_HOME</c> decide where the files are — those are written, the <c>$HOME</c> ones are not — and <c>--shared</c> is epoch 2.</summary>
public sealed class TheConfigDirsAreHonouredTests
{
    [Fact]
    public async Task TheNamedFoldersAreWritten_TheHomeOnesAreNot_AndTheChildSawTheSameFolders()
    {
        using var world = InstallWorld.Create(claudeConfigDir: true, codexHome: true);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        File.Exists(Path.Combine(world.ClaudeConfigDir, ".claude.json")).Should().BeTrue();
        File.Exists(Path.Combine(world.CodexHome, "config.toml")).Should().BeTrue();
        File.Exists(Path.Combine(world.Home, ".claude.json")).Should().BeFalse();
        Directory.Exists(Path.Combine(world.Home, ".codex")).Should().BeFalse();
        world.Calls.Should().OnlyContain(line => line.Contains($"CLAUDE_CONFIG_DIR={world.ClaudeConfigDir}") && line.Contains($"CODEX_HOME={world.CodexHome}") && line.Contains($"HOME={world.Home}"));
    }
}
