using System.Text.Json;
using CoaiMcp.Server.Keys;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t2, the owner's addendum of 2026-11-23 — where keys come from besides <c>--keys add</c>: the <c>COAI_CLAUDE_KEY_&lt;label&gt;</c> variables, a file at a path the person chose (env lines or the creds JSON), and the one-shot
/// creds import; each synced into the pool (new → added, changed → replaced, missing → disabled; only the keys of that source). And <c>--keys scan</c> (d6).
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
[Collection("key-process-environment")]
public sealed class AKeySourcesTests
{

    private static JsonElement Rows(KeysRun run) => run.List().GetProperty("rows");

    private static string StateOf(KeysRun run, string label) =>
        Rows(run).EnumerateArray().Single(row => row.GetProperty("label").GetString() == label).GetProperty("state").GetString()!;

    // ---------- the environment ----------

    [Fact]
    public void TheEnvironment_IsSyncedIntoThePool_NewAdded_ChangedReplaced_MissingDisabled()
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Variables["COAI_CLAUDE_KEY_Alpha"] = KeyWorld.Token("a");
        run.Variables["COAI_CLAUDE_ACCOUNT_alpha"] = "owner@example.com";
        run.Variables["COAI_CLAUDE_KEY_beta"] = KeyWorld.Token("b");
        world.AddKey("by hand", "h");

        var first = run.Do(string.Empty, "sync", "--json");

        first.Code.Should().Be(0, first.Err);
        first.Out.Should().NotContain(KeyWorld.Sentinel);
        var rows = Rows(run).EnumerateArray().ToList();
        rows.Select(row => row.GetProperty("label").GetString()).Should().BeEquivalentTo(["by hand", "alpha", "beta"], "a label is lower-cased");
        rows.Single(row => row.GetProperty("label").GetString() == "alpha").GetProperty("account").GetString().Should().Be("owner@example.com");
        rows.Single(row => row.GetProperty("label").GetString() == "alpha").GetProperty("source").GetString().Should().Be("env");

        run.Variables["COAI_CLAUDE_KEY_Alpha"] = KeyWorld.Token("a2");
        run.Variables.Remove("COAI_CLAUDE_KEY_beta");
        run.Do(string.Empty, "sync");

        StateOf(run, "beta").Should().Be("disabled", "a key the source no longer lists is disabled, not deleted");
        StateOf(run, "by hand").Should().Be("enabled", "the keys of another source are not touched");
        Rows(run).EnumerateArray().Select(row => row.GetProperty("id").GetString()).Should().Contain(KeyWorld.IdOf(KeyWorld.Token("a2"))).And.NotContain(KeyWorld.IdOf(KeyWorld.Token("a")), "a changed text is a replaced key");
        File.Exists(world.KeyFile("a")).Should().BeFalse("the replaced pair is deleted");

        run.Variables["COAI_CLAUDE_KEY_beta"] = KeyWorld.Token("b");
        run.Do(string.Empty, "sync");
        StateOf(run, "beta").Should().Be("enabled", "a key that comes back is enabled again: a sync disabled it");
    }

    [Fact]
    public void ASyncDoesNotEnableAKeyAPersonDisabled()
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Variables["COAI_CLAUDE_KEY_alpha"] = KeyWorld.Token("a");
        run.Do(string.Empty, "sync");
        run.Do(string.Empty, "disable", "--id", KeyWorld.IdOf(KeyWorld.Token("a")));

        run.Do(string.Empty, "sync");

        StateOf(run, "alpha").Should().Be("disabled");
    }

    [Fact]
    public void D6_ATextCutByAChunkEdge_IsStillFound_AndALinkIsNotFollowed()
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        world.AddKey("one", "a");
        using var scanned = TempDir.For("coai-keyscan-");
        using var outside = TempDir.For("coai-keyscan-outside-");
        var text = KeyWorld.Token("a");
        // The text starts 20 bytes before the 64 KiB edge of the first chunk.
        File.WriteAllText(scanned.At("edge.bin"), new string('.', 64 * 1024 - 20) + text + new string('.', 100));
        File.WriteAllText(Path.Combine(outside.Path, "outside.txt"), text);
        Directory.CreateSymbolicLink(scanned.At("link"), outside.Path);

        var hits = JsonDocument.Parse(run.Do(string.Empty, "scan", "--path", scanned.Path, "--json").Out).RootElement.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("path").GetString()).ToList();

        hits.Should().Equal(scanned.At("edge.bin"));
    }
}
