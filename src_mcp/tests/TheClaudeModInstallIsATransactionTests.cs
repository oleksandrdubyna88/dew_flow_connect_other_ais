using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The install of the Claude mod is ONE transaction over the folder and the registration (v2 epoch 4, E3 s3 t3, SPEC section E): the new files go to a temporary folder beside the mod folder, the old folder is moved
/// aside, the new folder is renamed into place, the registration is written, the aside is deleted. A failure at any step puts both back; a run that was STOPPED at any step (the process ends, nothing is cleaned) is
/// put right by the next run, which then goes on.
/// </summary>
/// <remarks>
/// <para><b>A failure</b> is put in through the installer's own seam (<see cref="InstallFaults.AfterState"/>) as an <see cref="IOException"/> right after a step; <b>a stop</b> is the same seam throwing something the
/// installer does not catch, so nothing is cleaned and the record stays — as for a killed process. The steps are the ones <see cref="ClaudeMod.Steps"/> names.</para>
/// <para>The tests run on Linux, where a rename over a folder that is not empty fails: the first test proves that premise before it relies on it.</para>
/// </remarks>
public sealed class TheClaudeModInstallIsATransactionTests
{
    private sealed class Killed : Exception;

    /// <summary>The steps a test fails or stops at, in order. <c>written</c> is the registration written into settings.json.</summary>
    public static TheoryData<string> AllSteps => new()
    {
        ClaudeMod.Steps.TempWritten,
        ClaudeMod.Steps.AsideMoved,
        ClaudeMod.Steps.FolderRenamed,
        ClaudeMod.Steps.RegistrationWritten,
        ClaudeMod.Steps.AsideMovedUnrecorded,
        ClaudeMod.Steps.FolderRenamedUnrecorded,
    };

    private static InstallFaults At(string step, Func<Exception> thrown) => new((cli, kind, state) =>
    {
        if (cli == Client.Claude && kind == ClaudeMod.KindWord && state == step)
        {
            throw thrown();
        }
    });

    /// <summary>A world whose mod is installed, then made to look like an OLDER install (a changed file, an extra file) so that the next run is an upgrade. Returns the hash of the old folder and the settings text.</summary>
    /// <remarks>The upgrade that follows is made with ANOTHER binary (the third value), so that its registration changes too: without that the settings bytes would already be right and no registration step would run.</remarks>
    private static async Task<(string Folder, string Settings, string Next)> WorldWithAnOldMod(InstallWorld world)
    {
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);

        return (ModWorld.TreeHash(world.ModDir()), world.ClaudeSettingsText, world.AnotherBinary("opt", "coai2"));
    }

    /// <summary>The mod's two keys of a settings text — what a failed install must leave as they were. (The other targets of the same run may add their own lines, which this does not compare.)</summary>
    private static string ModSettingsOf(string text) =>
        System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject root
            ? $"{root["env"]?["CLAUDE_CODE_PLUGIN_DIRS"]}|{root["pluginConfigs"]?["coai-band"]?["options"]?["coaiPath"]}"
            : string.Empty;

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    [MemberData(nameof(AllSteps))]
    public async Task AStopAtAStep_IsPutRightByTheNextRun_WhichEndsWithTheNewModInstalledAndRegistered_AndNoLeftover(string step)
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(step, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        File.Exists(world.Record()).Should().BeTrue("positive control: the run stopped and nothing was cleaned");

        var (code, _, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "no aside, no temporary folder");
        File.Exists(world.Record()).Should().BeFalse();
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{next}");
        (await world.RunAsync("--binary", next)).Out.Action("claude", "mod").Should().Be("none", "and the run after that has nothing to do");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ARecordThatNamesAFolderOutsideTheModsFolder_IsIgnored_AndThatFolderIsKept()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);
        var outside = Path.Combine(world.Root, "outside");
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "keep.txt"), "keep");
        var name = $".coai-band.new-{new string('c', 32)}";
        world.Put(world.Record(), $$"""{ "folder": "{{world.ModDir().Replace("\\", "\\\\")}}", "temp": "../../outside/{{name}}", "aside": "../../outside", "binary": "x", "step": "aside-moved" }""");

        (await world.RunAsync("--binary", next)).Code.Should().Be(0);

        File.ReadAllText(Path.Combine(outside, "keep.txt")).Should().Be("keep");
    }
}
