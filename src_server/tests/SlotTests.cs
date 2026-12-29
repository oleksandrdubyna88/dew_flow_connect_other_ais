using CoaiMcp.Runners.Processes;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>The pure half of the slot machinery: what to launch with, and which account to pick.</summary>
/// <remarks>
/// <c>CooldownParserTests</c> lived here until story 5.3b of research/PLAN_every_round_is_counted.md moved
/// <c>CooldownParser</c> to the shared runners library; its tests moved with it, to
/// <c>src_mcp/tests/CooldownParserTests.cs</c>.
/// </remarks>
public sealed class SlotEnvironmentTests
{
    [Fact]
    public void HomeAndTheXdgDirectoriesAllPointIntoTheSlot()
    {
        var env = SlotEnvironment.For("antigravity", "/data/accounts/antigravity/a");

        // antigravity has no directory variable of its own, so these ARE its whole isolation. A CLI
        // that reads $XDG_CONFIG_HOME would otherwise share one config directory between accounts,
        // and the second sign-in would overwrite the first. (Plan round, Blocking.)
        env["HOME"].Should().Be("/data/accounts/antigravity/a");
        env["XDG_CONFIG_HOME"].Should().StartWith("/data/accounts/antigravity/a");
        env["XDG_DATA_HOME"].Should().StartWith("/data/accounts/antigravity/a");
        env["XDG_CACHE_HOME"].Should().StartWith("/data/accounts/antigravity/a");
        env["XDG_STATE_HOME"].Should().StartWith("/data/accounts/antigravity/a");
    }
}
