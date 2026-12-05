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

    [Fact]
    public async Task APositiveControl_ARenameOverAFolderThatIsNotEmpty_Fails_SoTheUpgradeMustMoveTheOldOneAside()
    {
        using var world = InstallWorld.Create(codex: false);
        var from = Path.Combine(world.Root, "new");
        var onto = Path.Combine(world.Root, "old");
        Directory.CreateDirectory(from);
        Directory.CreateDirectory(onto);
        File.WriteAllText(Path.Combine(onto, "file"), "x");

        var rename = () => Directory.Move(from, onto);

        rename.Should().Throw<IOException>();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task AnUpgrade_OverAFolderThatHoldsFiles_EndsWithTheNewFilesInPlace_NoAsideAndNoTemporaryFolder()
    {
        using var world = InstallWorld.Create(codex: false);
        var (old, _, next) = await WorldWithAnOldMod(world);
        old.Should().NotBe(ModWorld.EmbeddedHash());

        var (code, output, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        output.Action("claude", "mod").Should().Be("update");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(AllSteps))]
    public async Task AFailureAtAStep_PutsTheOldFolderAndTheOldRegistrationBack_ByteForByte_AndSaysTheStep(string step)
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, settingsBefore, next) = await WorldWithAnOldMod(world);

        var (code, output, err) = await world.RunAsync(world.Deps(faults: At(step, () => new IOException($"injected after {step}"))), "setup-clients", "--binary", next);

        code.Should().NotBe(0);
        output.Client("claude").GetProperty("result").GetString().Should().Be("failed");
        output.Target("claude", "mod").GetProperty("reason").GetString().Should().Contain(step, "the report names the step");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the old folder is in place byte for byte");
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "no temporary folder, no aside");
        File.Exists(world.Record()).Should().BeFalse("the record goes when the undo ended well");
        ModSettingsOf(world.ClaudeSettingsText).Should().Be(ModSettingsOf(settingsBefore), "the registration is as it was");
        err.Should().Contain("mod");
    }

    /// <summary>The mod's two keys of a settings text — what a failed install must leave as they were. (The other targets of the same run may add their own lines, which this does not compare.)</summary>
    private static string ModSettingsOf(string text) =>
        System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject root
            ? $"{root["env"]?["CLAUDE_CODE_PLUGIN_DIRS"]}|{root["pluginConfigs"]?["coai-band"]?["options"]?["coaiPath"]}"
            : string.Empty;

    [Theory]
    [InlineData(ClaudeMod.Steps.TempWritten)]
    [InlineData(ClaudeMod.Steps.FolderRenamed)]
    [InlineData(ClaudeMod.Steps.FolderRenamedUnrecorded)]
    [InlineData(ClaudeMod.Steps.RegistrationWritten)]
    public async Task AFailureAtAStep_OfAFirstInstall_LeavesNoFolderAndNoRegistration(string step)
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, _, _) = await world.RunAsync(world.Deps(faults: At(step, () => new IOException("injected"))), "setup-clients", "--binary", world.Binary);

        code.Should().NotBe(0);
        Directory.Exists(world.ModDir()).Should().BeFalse();
        world.ModsFolderNames().Should().BeEmpty();
        File.Exists(world.Record()).Should().BeFalse();
        ModSettingsOf(world.ClaudeSettingsText).Should().Be("|", "the mod's keys are not in the file");
    }

    [Theory]
    [MemberData(nameof(AllSteps))]
    public async Task ARetryAfterAFailure_Succeeds(string step)
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);
        (await world.RunAsync(world.Deps(faults: At(step, () => new IOException("injected"))), "setup-clients", "--binary", next)).Code.Should().NotBe(0);

        var (code, output, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        output.Action("claude", "mod").Should().Be("update");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        world.ModsFolderNames().Should().Equal("coai-band");
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{next}");
    }

    [Theory]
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

    [Theory]
    [InlineData(ClaudeMod.Steps.TempWritten)]
    [InlineData(ClaudeMod.Steps.AsideMoved)]
    public async Task AStopThatLeftTheOldFolderMovedAside_GetsItBack_BeforeTheRunGoesOn(string step)
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(step, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        var asideExists = world.ModsFolderNames().Any(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal));
        asideExists.Should().Be(step == ClaudeMod.Steps.AsideMoved, "positive control: the aside exists exactly after the move");
        Directory.Exists(world.ModDir()).Should().Be(step != ClaudeMod.Steps.AsideMoved, "positive control: after the move there is no folder in place");

        // The next run is made to FAIL at its first step, right after the recovery: what is left is what the recovery put right.
        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0);
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the recovery put the old folder back, and the failed run left it so");
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact]
    public async Task AnAsideOrATemporaryFolderTheRecordDoesNotName_IsNeverTouched()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);
        var stray = new[]
        {
            Path.Combine(world.ModsDir(), $".coai-band.old-{new string('a', 32)}"),
            Path.Combine(world.ModsDir(), $".coai-band.new-{new string('b', 32)}"),
            Path.Combine(world.ModsDir(), "precious"),
        };
        foreach (var folder in stray)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "keep.txt"), folder);
        }

        // A record that names a folder that is not the shape we make (here: someone's own folder) is read as no record at all.
        world.Put(world.Record(), $$"""{ "folder": "{{world.ModDir().Replace("\\", "\\\\")}}", "temp": "precious", "aside": "precious", "binary": "x", "step": "folder-renamed" }""");

        var (code, _, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        foreach (var folder in stray)
        {
            File.ReadAllText(Path.Combine(folder, "keep.txt")).Should().Be(folder, $"{Path.GetFileName(folder)} was not named by a valid record");
        }

        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
    }

    [Fact]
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

    [Fact]
    public async Task AFailedDeleteOfTheAside_AfterAGoodRegistration_IsNotRolledBack_AndTheNextRunFinishesIt()
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);

        var (code, _, err) = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideDeleting, () => new IOException("injected: the aside cannot be deleted"))), "setup-clients", "--binary", next);

        code.Should().Be(0, err);
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the new folder stays in place");
        ModWorld.TreeHash(world.ModDir()).Should().NotBe(oldFolder);
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{next}", "the registration stays");
        world.ModsFolderNames().Should().Contain(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal), "positive control: the aside is still there, because its delete failed");
        File.Exists(world.Record()).Should().BeTrue("the record is kept, so that the next run knows what to finish");

        var (rerunCode, _, rerunErr) = await world.RunAsync("--binary", next);

        rerunCode.Should().Be(0, rerunErr);
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "the next run deleted the aside");
        File.Exists(world.Record()).Should().BeFalse();
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{next}");
    }
}
