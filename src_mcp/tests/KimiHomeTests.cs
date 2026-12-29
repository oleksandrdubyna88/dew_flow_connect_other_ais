using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The coai-owned Kimi home (E4.2 brief sections 8 and 14, S2.15–S2.21, S2.36–S2.38, S2.40 and S2.44 of
/// <c>todo/PLAN_vibe_and_kimi_runtimes_E4.md</c>): made as the junction to the person's <c>credentials</c> plus ONE coai-written
/// <c>config.toml</c> beside an empty <c>os/</c>; checked as an ALLOWLIST before every launch; disposed junction-first, with the
/// person's folder verified, and never under a live tree.
/// </summary>
/// <remarks>Every fake person's home and every junction is inside this test's own <c>kimi-</c> folder — never the real <c>~/.kimi-code</c>.</remarks>
public sealed class KimiHomeTests : IDisposable
{
    private readonly KimiFixture _person = new();

    private KimiPlaces Places => _person.Places();

    public void Dispose() => _person.Dispose();

    private byte[] Expected()
    {
        var slot = ((SlotRead.Found)KimiPersonsConfig.ReadFile(_person.PersonsConfig)).Slot;
        var text = File.ReadAllText(_person.PersonsConfig);
        var block = ((BlockRead.Found)KimiModelBlocks.For(KimiModels.Default, text, ((BlocksLoad.Loaded)KimiModelBlocks.Builtin).Blocks)).Block;

        return KimiConfig.Bytes(KimiConfig.Render(slot, block));
    }

    private KimiPlaces Made(string rootName = "kh-x")
    {
        var places = _person.Places(rootName);
        KimiHome.Made(HostKind.Windows, places, Expected()).Should().BeEmpty();

        return places;
    }

    private static void Write(string path, string text = "x")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private void ThePersonsFolderIsWhole(IReadOnlyList<string> before) =>
        _person.Hash().Should().Equal(before, "the person's folder: the same names, bytes and attributes as before");

    [Fact]
    public void AnOwnedRootThatIsALink_IsRefused_NothingMade()
    {
        using var standIn = WindowsStandIn.Begin();
        var places = _person.Places("kh-linked");
        var elsewhere = Path.Combine(_person.Folder, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        Directory.CreateDirectory(Path.GetDirectoryName(places.OwnedRoot)!);
        Junctions.Make(HostKind.Windows, places.OwnedRoot, elsewhere).Should().BeEmpty();

        KimiHome.Made(HostKind.Windows, places, Expected()).Should().Contain("is a link").And.Contain(places.OwnedRoot);
        Directory.EnumerateFileSystemEntries(elsewhere).Should().BeEmpty("nothing was made through the link");
    }

    // ---------- S2.16 ----------

    private static readonly string[] Inventory =
    [
        "cache/query-store/cluster.meta.json", "logs/kimi-code.log", "session_index.jsonl", "sessions/.index-dirty/a.b",
        "sessions/wd_x_y/session_z/agents/main/wire.jsonl", "workspaces.json", "user-history/h", "file-history/f", "telemetry/t", "updates/latest.json",
        "device_id", // Kimi writes it when a launch's token refresh rotates the sign-in (M-K15, RESULTS section 27)
    ];

    // ---------- S2.17 ----------

    public static TheoryData<string> Forbidden => new()
    {
        "mcp.json", "tui.toml", "skills/s/SKILL.md", "agents/a.md", "AGENTS.md", "agents.md", "hooks.toml", "hooks/h", "plugins/p", "themes/t",
        "local.toml", "region", "migrations-effort.json", "statusline.json", "workspace-trust/wd_x", "notes.txt", "cache/x/link",
    };

    [Theory]
    [MemberData(nameof(Forbidden))]
    public async Task EveryForbiddenName_RefusesNamingThePath(string row)
    {
        using var standIn = WindowsStandIn.Begin();
        var places = Made();
        var path = Path.Combine(places.Home, row.Replace('/', Path.DirectorySeparatorChar));
        if (row == "cache/x/link")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await DirectoryLink.MakeAsync(new ProcessLauncher(), path, Path.Combine(_person.Folder, "persons"));
        }
        else
        {
            Write(path);
        }

        var refusal = KimiHome.Refusal(places, Expected());

        var named = row.Split('/')[0] == "workspace-trust" || row == "cache/x/link" ? row : row.Split('/')[0];
        refusal.Should().Contain(named, "the sentence names the path").And.Contain("delete " + places.OwnedRoot).And.Contain("D19");
        if (row == "cache/x/link")
        {
            refusal.Should().Contain("is a link");
        }
    }

    // ---------- S2.20 ----------

    [Theory]
    [InlineData("one byte")]
    [InlineData("crlf")]
    [InlineData("a re-login")]
    public void AConfigWhoseBytesDiffer_RefusesWithTheReLoginCure(string row)
    {
        using var standIn = WindowsStandIn.Begin();
        var places = Made();
        var expected = Expected();
        switch (row)
        {
            case "one byte":
                File.WriteAllBytes(places.Config, [.. expected.Skip(1)]);
                break;
            case "crlf":
                File.WriteAllText(places.Config, System.Text.Encoding.UTF8.GetString(expected).Replace("\n", "\r\n"));
                break;
            default:
                expected = KimiConfig.Bytes(System.Text.Encoding.UTF8.GetString(expected).Replace("oauth/kimi-code-env-x", "oauth/kimi-code-env-y"));
                break;
        }

        KimiHome.Refusal(places, expected).Should().Contain("config.toml is not what coai writes").And.Contain("re-login");
    }

    // ---------- S2.36 – S2.38 ----------

    [Fact]
    public void TheDisposal_RemovesTheJunctionFirst_VerifiesTheTarget_ThenTheRest()
    {
        using var standIn = WindowsStandIn.Begin();
        var before = _person.Hash();
        var places = Made();
        Write(Path.Combine(places.Home, "sessions", "x"));
        var gitScratchMetALink = false;
        GitScratch.AfterUnlink = _ => gitScratchMetALink = true;
        try
        {
            var disposal = KimiHome.Dispose(places.OwnedRoot, _ => { });

            disposal.Should().Be(new Disposal.Clean(true));
        }
        finally
        {
            GitScratch.AfterUnlink = null;
        }

        Directory.Exists(places.OwnedRoot).Should().BeFalse();
        gitScratchMetALink.Should().BeFalse("the deleter met no link — the junction went first, by KimiHome's own explicit step");
        ThePersonsFolderIsWhole(before);
    }

    // ---------- M2: never unlink THROUGH a link ----------

    /// <summary>An outside folder shaped like a home — <c>home/credentials</c> a junction to the fake person's — that a link under the swept folder points at.</summary>
    private async Task<KimiPlaces> OutsideHomeAsync()
    {
        var outside = new KimiPlaces(Path.Combine(_person.Folder, "outside-root"), _person.PersonsHome, _person.Bin, [], string.Empty, "kimi");
        KimiHome.Made(HostKind.Windows, outside, Expected()).Should().BeEmpty();
        await Task.CompletedTask;

        return outside;
    }

    [Fact]
    public async Task AKhChildThatIsALink_IsNeverUnlinkedThrough()
    {
        using var standIn = WindowsStandIn.Begin();
        var outside = await OutsideHomeAsync();
        var folder = Path.Combine(_person.Folder, "conversation");
        Directory.CreateDirectory(folder);
        var child = Path.Combine(folder, "kh-aaaaaaaaaa");
        await DirectoryLink.MakeAsync(new ProcessLauncher(), child, outside.OwnedRoot);
        var before = _person.Hash();

        var count = KimiHome.DisposeAllUnder(folder, _ => { });
        var direct = KimiHome.Dispose(child, _ => { });

        OwnedPaths.IsLinkIfThere(outside.Link).Should().BeTrue("the junction OUTSIDE the swept folder is untouched");
        count.Should().Be(0, "a link is no home of this folder's to unlink in");
        direct.Should().BeOfType<Disposal.Stopped>().Which.Reason.Should().Contain("is a link").And.Contain(child);
        File.Exists(outside.Config).Should().BeTrue();
        ThePersonsFolderIsWhole(before);
        DirectoryLink.Remove(child);
    }

    [Fact]
    public void ALinkThatIsPutBackWhileTheJunctionIsUnlinked_StopsTheDisposal_NothingMoreDeleted()
    {
        using var standIn = WindowsStandIn.Begin();
        var places = Made();
        Write(Path.Combine(places.Home, "sessions", "x"));
        KimiHome.AfterUnlink = link => Junctions.Make(HostKind.Windows, link, _person.Credentials).Should().BeEmpty("the link is put back, as a Kimi refreshing the sign-in might");
        try
        {
            var disposal = KimiHome.Dispose(places.OwnedRoot, _ => { });

            disposal.Should().BeOfType<Disposal.Stopped>().Which.Reason.Should().Contain("still exists after its unlink");
        }
        finally
        {
            KimiHome.AfterUnlink = null;
            DirectoryLink.Remove(places.Link);
        }

        File.Exists(Path.Combine(places.Home, "sessions", "x")).Should().BeTrue("nothing more was deleted");
        File.Exists(Path.Combine(_person.Credentials, "kimi-code.json")).Should().BeTrue("the person's folder is whole");
    }
}
