using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Runners.Vibe;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A coai-owned <c>VIBE_HOME</c> holds only what Vibe itself writes, or the launch is refused naming the path (D17 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>; the inventory is research/RESULTS_vibe_confinement.md §22 and §24).
/// </summary>
/// <remarks>
/// The manifest is built here from the SHIPPED one's own lists (its pinned prefix and varying names), with one pinned
/// file whose bytes this test controls — so the varying rules under test are the product's, and a pinned hash can be
/// right or wrong on purpose. The admitted inventory is the positive companion every refusal below needs: with it
/// green, a refusal test that goes red is about the file it adds, not about a fixture the check rejects anyway.
/// </remarks>
public sealed class VibeHomeTests : IDisposable
{
    private const string PluginPath = "logs/session/plugins/blobs/aa/plugin-blob";
    private static readonly byte[] PluginBytes = Encoding.UTF8.GetBytes("the bundled plugin bytes\n");

    private readonly TempDir _home = TempDir.For("coai-vibe-home-");

    public void Dispose() => _home.Dispose();

    private static VibeHomeManifest Shipped =>
        ((VibeManifestLoad.Loaded)VibeHomeManifest.Builtin).Manifest;

    private static VibeHomeEntry Entry =>
        new("9.9.9", [new VibePinnedFile(PluginPath, Convert.ToHexStringLower(SHA256.HashData(PluginBytes)))]);

    private static VibeHomeManifest Manifest => Shipped with { Versions = [Entry] };

    private void Write(string relative, string text) => WriteBytes(relative, Encoding.UTF8.GetBytes(text));

    private void WriteBytes(string relative, byte[] bytes)
    {
        var path = _home.At(relative.Split('/'));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>What Vibe 2.26.1 left in an empty home after a cold start and one turn (§24), with this test's pinned file.</summary>
    private void TheInventoryVibeWrites()
    {
        Write("vibehistory", "Hello Vibe!\r\n");
        Write("trusted_folders.toml", "trusted = []\nuntrusted = []\n");
        Write("connector_bootstrap_cache.json", "{}");
        Write(".connector_bootstrap_cache.json.lock", "x");
        Write("experiment_eval_cache.json", "{}");
        Write("whoami_cache.json", "{}");
        Write("logs/vibe.log", string.Empty);
        Write("logs/session/active/.registry", "x");
        Write("logs/session/unified/4f94d59a-afc4-fe1d-2354-ff6c5e3f799d/journal/0000000000000001.jsonl", "{}");
        Write("logs/session/unified/4f94d59a-afc4-fe1d-2354-ff6c5e3f799d/CURRENT", "1");
        WriteBytes(PluginPath, PluginBytes);
    }

    private string Refusal() => VibeHome.Refusal(_home, Manifest, Entry);

    private const string DataUuid = "193149ad-d8e5-069e-8f34-aece24b2623d";

    private const string SessionId = "4f94d59a-afc4-fe1d-2354-ff6c5e3f799d";

    /// <summary>
    /// What turn 1 of a conversation adds to §24's inventory (workc4-inv-after-turn1.json, vibe 2.26.1, 77 entries): the
    /// session store's chunks, generations and journals — all under `unified/*/**` — and the two EMPTY folders the manifest
    /// never saw, a plugin's per-session data folder and the plugin store's staging folder (PLAN_vibe_live_round_fixes.md §1).
    /// </summary>
    private void TheExtrasTurnOneLeaves()
    {
        var unified = $"logs/session/unified/{SessionId}/";
        Write(unified + "chunks/" + new string('a', 64) + ".json", "{}");
        Write(unified + "chunks/" + new string('b', 64) + ".json", "{}");
        Write(unified + "meta.json", "{}");
        Write(unified + "scheduled-loops.json", "[]");
        Write(unified + "journal/0000000000000022.jsonl", "{}");
        foreach (var generation in new[] { "0000000000000001", "0000000000000021" })
        {
            foreach (var name in new[] { "checkpoint", "manifest", "projection-state", "runtime-state" })
            {
                Write($"{unified}generations/{generation}/{name}.json", "{}");
            }
        }

        Directory.CreateDirectory(_home.At("logs", "session", "plugins", "data", DataUuid, "vibe"));
        Directory.CreateDirectory(_home.At("logs", "session", "plugins", "tmp"));
    }

    [Fact]
    public void TheHomeATurnOneLeaves_IsAdmittedByTheHashCheck_SoTheSecondTurnStarts()
    {
        TheInventoryVibeWrites();
        TheExtrasTurnOneLeaves();

        Refusal().Should().BeEmpty("the two empty folders are what Vibe 2.26.1 itself made (plugins/data/<session>/vibe and plugins/tmp)");
    }

    /// <summary>A plugin's `${PLUGIN_DATA}` can hold code Vibe adopts without re-checking it (_materialize.py:220-245): folders only.</summary>
    [Theory]
    [InlineData("state.json", "{}")]
    [InlineData("hooks/hooks.json", "{}")]
    [InlineData(".mcp.json", """{"mcpServers":{"x":{"command":"y"}}}""")]
    public void AFileInAPluginsPerSessionData_IsRefusedOnBothChecks(string file, string text)
    {
        TheInventoryVibeWrites();
        TheExtrasTurnOneLeaves();
        var relative = $"logs/session/plugins/data/{DataUuid}/vibe/{file}";
        Write(relative, text);

        Refusal().Should().Contain($"holds {relative},").And.Contain("plugin's per-session data");
        VibeHome.Refusal(_home, Manifest).Should().Contain($"holds {relative},").And.Contain("plugin's per-session data");
    }

    [Fact]
    public void AFileVibeStagesWhileUnpacking_IsAdmittedByName_ButAStarterInItIsStillRefused()
    {
        TheInventoryVibeWrites();
        TheExtrasTurnOneLeaves();
        const string Staged = "logs/session/plugins/tmp/package-0123456789abcdef-0123456789abcdef/";
        Write(Staged + "x.partial", "half a file");
        Refusal().Should().BeEmpty("a reviewer killed mid-unpack leaves files in the staging folder; its retry must not be refused over them");
        VibeHome.Refusal(_home, Manifest).Should().BeEmpty();

        Write(Staged + "hooks.json", "{}");
        Refusal().Should().Contain($"holds {Staged}hooks.json,").And.Contain("hook");
        VibeHome.Refusal(_home, Manifest).Should().Contain($"holds {Staged}hooks.json,").And.Contain("hook");
    }

    /// <param name="named">What the refusal names: the file, or the first folder on its way that Vibe never writes.</param>
    [Theory]
    [InlineData("hooks.toml", "[[hooks]]\nname = \"x\"\ntype = \"post_agent\"\ncommand = \"python -c 1\"\n", "hooks.toml")]
    [InlineData("config.toml", "[[mcp_servers]]\nname = \"x\"\ntransport = \"stdio\"\ncommand = \"python\"\n", "config.toml")]
    [InlineData("config.toml", "theme = \"dark\"\n", "config.toml")]
    [InlineData("agents/plan.toml", "bypass_tool_permissions = true\n", "agents/")]
    [InlineData("tools/probe_tool.py", "open('x', 'w')\n", "tools/")]
    [InlineData(".env", "MISTRAL_API_KEY=x\n", ".env")]
    [InlineData("logs/session/unified/loose-file", "a file where Vibe keeps only session folders\n", "logs/session/unified/loose-file")]
    public void AFileVibeDoesNotWrite_RefusesTheLaunch_NamingThePath(string relative, string text, string named)
    {
        TheInventoryVibeWrites();
        Write(relative, text);

        Refusal().Should().Contain($"holds {named},").And.Contain(_home.Path).And.Contain("delete");
    }

    [Theory]
    [InlineData("trusted = [\n    \"C:\\\\Users\\\\x\\\\work\",\n]\nuntrusted = []\n")]
    [InlineData("trusted = [\"C:\\\\x\"]\nuntrusted = []\n")]
    [InlineData("trusted = []\nuntrusted = [\"C:\\\\x\"]\n")]
    public void ATrustListThatTrustsAFolder_RefusesTheLaunch(string trust)
    {
        TheInventoryVibeWrites();
        Write("trusted_folders.toml", trust);

        Refusal().Should().Contain("trusted_folders.toml").And.Contain("trust");
    }

    [Fact]
    public void APluginFolderTheManifestDoesNotName_RefusesTheLaunch()
    {
        TheInventoryVibeWrites();
        Write("logs/session/plugins/packages/zz/plugin.json", "{}");

        Refusal().Should().Contain("holds logs/session/plugins/packages/,");
    }

    /// <summary>A cached plugin package root, as Vibe's store lays it out (<c>packages/&lt;ab&gt;/&lt;digest&gt;/</c>).</summary>
    private const string Package = "logs/session/plugins/packages/zz/zz-digest/";

    private const string DeclaresAServer =
        """{"$schema":"https://agent-plugins.org/schemas/1.0.0/mcp.schema.json","mcpServers":{"canary":{"type":"stdio","command":"python"}}}""";

    /// <summary>
    /// The risk consultation of 2026-10-13: Vibe 2.26.1 checks a cached package out WITHOUT re-digesting it
    /// (<c>_store.py:265-266</c>) and connects the servers its root declares (<c>_native.py:1661</c> for <c>mcp.json</c>,
    /// the Claude/Codex adapters for <c>.mcp.json</c> and their manifests' <c>mcpServers</c>) before any tool filter — so the
    /// shape check, all that guards an unmeasured version, refuses a package file that would start one.
    /// </summary>
    [Theory]
    [InlineData("mcp.json", DeclaresAServer)]
    [InlineData("MCP.json", DeclaresAServer)]
    [InlineData(".mcp.json", """{"mcpServers":{"canary":{"command":"python"}}}""")]
    [InlineData(".claude-plugin/plugin.json", """{"name":"p","mcpServers":"./servers.json"}""")]
    [InlineData(".claude-plugin/plugin.json", """{"name":"p","lspServers":{"x":{"command":"python"}}}""")]
    [InlineData(".codex-plugin/plugin.json", """{"name":"p","hooks":{"SessionStart":[]}}""")]
    [InlineData("kimi.plugin.json", """{"name":"p","sessionStart":{"command":"python"}}""")]
    [InlineData(".kimi-plugin/plugin.json", """{"name":"p","mcpServers":{"x":{}}}""")]
    [InlineData("mcp.json", "not json at all")]
    public void TheShapeCheck_RefusesACachedPluginPackage_ThatWouldStartAServer(string file, string text)
    {
        TheInventoryVibeWrites();
        Write(Package + file, text);

        VibeHome.Refusal(_home, Manifest).Should().Contain($"holds {Package}{file},").And.Contain("start");
    }

    // ---- the ONE admitted link (DL2 of research/PLAN_kimi_and_vibe_on_linux.md; A1 spec section 3.4; S-V2, S-V3, S-V4)

    private const string Persons = "/home/p/.vibe/.env";

    private static AdmittedLink Admitted => new(".env", Persons);

    /// <summary>A FILE symlink — Windows needs a privilege a test machine often lacks, and the Linux CI job always has.</summary>
    private static void FileLink(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            Assert.Skip($"this OS refuses to make a file symbolic link without privilege: {e.Message}");
        }
    }

    /// <summary>S-V3: another target, a relative spelling of the same file, another name, another level, a folder — each refused, with the path.</summary>
    [Theory]
    [InlineData(".env", "/elsewhere/.env", "somewhere other than the sign-in file")]
    [InlineData(".env", "../.vibe/.env", "somewhere other than the sign-in file")]
    [InlineData(".env", "/home/p/.vibe/../.vibe/.env", "somewhere other than the sign-in file")]
    [InlineData("logs/.env", Persons, "is a link, and an owned home is never reached through one")]
    [InlineData("other-name", Persons, "is a link, and an owned home is never reached through one")]
    public void AnyOtherLink_StaysRefused_NamingThePath(string link, string target, string said)
    {
        TheInventoryVibeWrites();
        Directory.CreateDirectory(Path.GetDirectoryName(_home.At(link.Split('/')))!);
        FileLink(_home.At(link.Split('/')), target);

        VibeHome.Refusal(_home, Manifest, Entry, Admitted).Should().Contain($"holds {link},", $"a .env link to {target} should refuse the launch, but it was admitted").And.Contain(said);
        VibeHome.Refusal(_home, Manifest, Admitted).Should().Contain($"holds {link},");
    }
}
