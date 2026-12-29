using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The part of the hardening tests (the security judgement of s7 part 1) that covers: Should.</summary>
public sealed partial class AKeyHardeningTests
{

    [Fact]
    public void S_AStartOrSyncWithNoVariableAtAll_DoesNotDisableTheKeysOfTheEnvironmentSource()
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Variables["COAI_CLAUDE_KEY_one"] = KeyWorld.Token("a");
        run.Do(string.Empty, "sync").Code.Should().Be(0);
        world.Admin.List(false).Value!.Rows.Should().ContainSingle().Which.State.Should().Be(KeyStates.Enabled);

        run.Variables.Clear();
        run.Do(string.Empty, "sync").Code.Should().Be(0);

        world.Admin.List(false).Value!.Rows.Should().ContainSingle().Which.State.Should().Be(KeyStates.Enabled, "an environment with none of the variables is a process started without them, not a rotation that removed the key");
    }

    // ---------- the mutations the judge found green ----------

    [Fact]
    public void S_ALimitReasonThatHoldsTheExactText_GluedToALetter_IsScrubbedFromTheNote()
    {
        using var world = new KeyWorld();
        var row = world.AddKey("A", "a");
        var pool = new KeyPool(world.Access());
        var token = KeyWorld.Token("a");

        // Glued to a letter, the redactor's own pattern (a word boundary before `sk-`) does not match: only the exact-text scrub removes it.
        var recorded = pool.Record(row.Id, new KeyLaunchReport(KeyLaunchEnd.Limit, "usage limit reached for x" + token + " resets in 1h"));

        recorded.Ok.Should().BeTrue();
        recorded.Value!.Note.Should().NotContain(KeyWorld.Sentinel);
        File.ReadAllText(world.MetaFile("a")).Should().NotContain(KeyWorld.Sentinel);
    }
}
