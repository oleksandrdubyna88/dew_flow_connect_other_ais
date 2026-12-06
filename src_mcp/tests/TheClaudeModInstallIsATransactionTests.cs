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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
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

    /// <summary>Faults at several steps of the mod target: each step's action runs when the run reaches it.</summary>
    private static InstallFaults AtEach(params (string Step, Action Act)[] steps) => new((cli, kind, state) =>
    {
        if (cli == Client.Claude && kind == ClaudeMod.KindWord && steps.FirstOrDefault(one => one.Step == state).Act is { } act)
        {
            act();
        }
    });

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AFailedDeleteOfTheAside_IsReportedOnTheDoneTarget_AndTheNextRunFinishesIt_EvenAfterThePersonChangedTheSettings()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);

        var (code, output, err) = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideDeleting, () => new IOException("injected: the aside cannot be deleted"))), "setup-clients", "--binary", next);

        code.Should().Be(0, err);
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain(ClaudeMod.Steps.AsideDeleting, "the done target says which step did not end");
        err.Should().Contain(ClaudeMod.Steps.AsideDeleting, "and so does the note on stderr");

        // The person takes our registration out by hand before the next run: the record says the transaction was committed, so the next run must NOT read that as "the write never landed" and put the old folder back.
        world.Put(world.ClaudeSettings, "{}\n");
        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the recovery of a committed install only deleted the aside; the new folder stayed");
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AStopRightBeforeTheAsideIsDeleted_IsFinishedByTheNextRun()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideDeleting, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        world.ModsFolderNames().Should().Contain(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal), "positive control: the aside is still there");

        var (code, _, err) = await world.RunAsync("--binary", next);

        code.Should().Be(0, err);
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "the next run deleted the aside");
        File.Exists(world.Record()).Should().BeFalse();
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{next}");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AStopRightAfterAnUndoMovedTheOldFolderBack_NeverLetsTheNextRunDeleteThatOldFolder()
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);

        // The rename fails, the undo moves the old folder back, and the run is stopped right there, before the record goes.
        var faults = AtEach((ClaudeMod.Steps.FolderRenamed, () => throw new IOException("injected")), (ClaudeMod.Steps.AsideRestored, () => throw new Killed()));
        var dead = async () => await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "positive control: the old folder is back in place");
        File.Exists(world.Record()).Should().BeTrue("positive control: the run stopped before the record went");

        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the recovery did not take the old folder for the new one");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AStopOfARemoveRun_AfterTheSettingsWereChanged_IsFinishedByTheNextRemoveRun()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(ManifestStates.Verified, () => new Killed())), "setup-clients", "--remove");
        await dead.Should().ThrowAsync<Killed>();
        ModSettingsOf(world.ClaudeSettingsText).Should().Be("|", "positive control: the registration is out");
        Directory.Exists(world.ModDir()).Should().BeTrue("positive control: the run stopped before the folder went");

        var (code, output, err) = await world.RunAsync("--remove");

        code.Should().Be(0, err);
        output.Action("claude", ClaudeMod.KindWord).Should().Be("remove", "the record of the stopped remove run is what is left of ours");
        Directory.Exists(world.ModDir()).Should().BeFalse("the next remove run deleted our folder");
        File.Exists(world.Record()).Should().BeFalse();
        (await world.RunAsync("--remove")).Out.Action("claude", ClaudeMod.KindWord).Should().Be("none", "and the run after that has nothing to do");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task TwoClaudeFolders_OfOneHome_KeepARecordEach_SoARunInOneNeverLosesTheStoppedRunOfTheOther()
    {
        using var world = InstallWorld.Create(codex: false, claudeConfigDir: true);
        var (_, _, next) = await WorldWithAnOldMod(world);
        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideMoved, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        var aside = world.ModsFolderNames().Single(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal));

        // A run in ANOTHER Claude folder of the same home, with the same state folder.
        var other = Path.Combine(world.Root, "claude-dir-2");
        Directory.CreateDirectory(other);
        var otherDeps = world.Deps() with { Env = name => name == "CLAUDE_CONFIG_DIR" ? other : world.Env.GetValueOrDefault(name) };
        (await world.RunAsync(otherDeps, "setup-clients", "--binary", next)).Code.Should().Be(0);

        world.ModsFolderNames().Should().Contain(aside, "positive control: the first folder's aside is still there");
        var (code, _, err) = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);
        code.Should().NotBe(0, err);
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "the first folder's own record was still there, so its next run put the aside back");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AFailedReadBack_NeverOverwritesAnEditAnotherProgramMadeAfterTheWrite()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);
        const string Foreign = "{ \"theme\": \"dark\" }\n";

        var (code, output, err) = await world.RunAsync(world.Deps(faults: AtEach((ClaudeMod.Steps.RegistrationWritten, () => world.Put(world.ClaudeSettings, Foreign)))), "setup-clients", "--binary", next);

        code.Should().NotBe(0, err);
        world.ClaudeSettingsText.Should().Be(Foreign, "the other program's edit is kept as it made it");
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain("another program changed it");
    }

    /// <summary>The name a crash-safe delete gives the mod folder before it deletes it (the seam <c>mod-folder-moved-out</c> fires right after that rename).</summary>
    private const string ModFolderMovedOut = "mod-folder-moved-out";

    /// <summary>A stop in the middle of a delete that goes in directory order: the marker is gone, other files are still there.</summary>
    private static void HalfDeleted(InstallWorld world)
    {
        var moved = Directory.GetDirectories(world.ModsDir(), ".coai-band.new-*").Single();
        File.Delete(Path.Combine(moved, ClaudeMod.MarkerName));
        Directory.EnumerateFileSystemEntries(moved).Should().NotBeEmpty("positive control: the delete was only half done");
    }

    /// <summary>The run is stopped right after the move out, or (half way) after a delete in directory order took the marker first.</summary>
    private static Action StopAfterTheMoveOut(InstallWorld world, bool halfWay) => () =>
    {
        if (halfWay)
        {
            HalfDeleted(world);
        }

        throw new Killed();
    };

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStopWhileAnUndoDeletesTheNewFolder_RightAfterItWasMovedOut_OrHalfWayThroughTheDelete_IsFinishedByTheNextRun_WithTheOldFolderBack(bool halfWay)
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);

        var faults = AtEach(
            (ClaudeMod.Steps.FolderRenamed, () => throw new IOException("injected")),
            (ModFolderMovedOut, StopAfterTheMoveOut(world, halfWay)));
        var dead = async () => await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();
        Directory.Exists(world.ModDir()).Should().BeFalse("positive control: the new folder was moved out under the temporary name before any of it was deleted");

        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the recovery put the old folder back");
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "and deleted what was left under the temporary name");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Theory(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStopWhileARemoveRunDeletesOurFolder_RightAfterItWasMovedOut_OrHalfWayThroughTheDelete_IsFinishedByTheNextRemoveRun(bool halfWay)
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var faults = AtEach((ModFolderMovedOut, StopAfterTheMoveOut(world, halfWay)));
        var dead = async () => await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--remove");
        await dead.Should().ThrowAsync<Killed>();
        Directory.Exists(world.ModDir()).Should().BeFalse("positive control: our folder was moved out before any of it was deleted");

        var (code, _, err) = await world.RunAsync("--remove");

        code.Should().Be(0, err);
        Directory.Exists(world.ModsDir()).Should().BeFalse("the next remove run deleted what was left, then the empty mods folder");
        File.Exists(world.Record()).Should().BeFalse();
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0, "and an install after that is not refused as 'not made by this installer'");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ARecoveryThatFindsTheRegistrationWritten_SavesTheRunAsCommitted_BeforeItDeletesTheAside()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.RegistrationWritten, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();

        // The recovery's delete of the aside fails: the record must already say the run was committed.
        var (code, _, _) = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideDeleting, () => new IOException("injected: the aside cannot be deleted"))), "setup-clients", "--binary", next);

        code.Should().NotBe(0, "the recovery failed");
        File.ReadAllText(world.Record()).Should().Contain("\"committed\"", "the write had landed, so the recovery saved the run as committed before it touched the aside");

        // So the person's own edit of the settings afterwards never makes a later run take the new folder out.
        world.Put(world.ClaudeSettings, "{}\n");
        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the new folder stayed");
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ASettingsFileThatAnotherProgramBreaksDuringARemoveRun_IsRefused_NotACrash_AndTheRecordGoes()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var faults = AtEach((ClaudeMod.Steps.Removing, () => world.Put(world.ClaudeSettings, "{ not json")));
        var (_, output, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--remove");

        output.Action("claude", ClaudeMod.KindWord).Should().Be("remove", "the plan read a good file");
        output.Result("claude").Should().Be("refused", "the run refused when it read the file again");
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain("cannot be changed");
        Directory.Exists(world.ModDir()).Should().BeTrue("nothing of ours was deleted");
        File.Exists(world.Record()).Should().BeFalse("the refused remove run left no record behind");
    }

    /// <summary>Puts a folder where the record file is, so the next save of the record fails; the text it held is kept to put back.</summary>
    private static void BlockTheRecord(InstallWorld world, Dictionary<string, string> kept)
    {
        kept["record"] = File.ReadAllText(world.Record());
        File.Delete(world.Record());
        Directory.CreateDirectory(world.Record());
    }

    private static void UnblockTheRecord(InstallWorld world, Dictionary<string, string> kept)
    {
        Directory.Delete(world.Record(), recursive: true);
        File.WriteAllText(world.Record(), kept["record"]);
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AnUndoThatCannotSaveItsStep_NeverMovesTheAsideBack_SoALaterRunNeverDeletesTheOldFolder()
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);
        var kept = new Dictionary<string, string>();

        // The rename fails; the undo takes the new folder out; then the record can no longer be written, and the run is stopped.
        var faults = AtEach(
            (ClaudeMod.Steps.FolderRenamed, () => throw new IOException("injected")),
            (ModFolderMovedOut, () => BlockTheRecord(world, kept)));
        var (code, output, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next);
        code.Should().NotBe(0);
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain("could NOT be fully undone");
        world.ModsFolderNames().Should().Contain(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal), "the aside stays where the record finds it");
        UnblockTheRecord(world, kept);

        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", next);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the recovery put the old folder back and did not take it for the new one");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AStopWhileTheUndoOfASamePathInstallTakesTheNewFolderOut_IsUndoneByTheNextRun_NeverCommitted()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        Directory.Delete(world.ModDir(), recursive: true);
        ModWorld.MakeOldFolder(world);
        var oldFolder = ModWorld.TreeHash(world.ModDir());

        // The same path is registered, with the key of an older install one level up: the run must write the settings (it moves that key).
        var settings = System.Text.Json.Nodes.JsonNode.Parse(world.ClaudeSettingsText)!.AsObject();
        settings["pluginConfigs"]!["coai-band"]!["coaiPath"] = "/old/place/coai-mcp";
        world.Put(world.ClaudeSettings, settings.ToJsonString());

        // The registration step fails, the undo puts the settings back (they register this same path), takes the new folder out, and is stopped there.
        var faults = AtEach(
            (ClaudeMod.Steps.RegistrationWritten, () => throw new IOException("injected")),
            (ModFolderMovedOut, () => throw new Killed()));
        var dead = async () => await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", world.Binary);
        await dead.Should().ThrowAsync<Killed>();
        Directory.Exists(world.ModDir()).Should().BeFalse("positive control: the new folder was taken out");

        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", world.Binary);

        rerun.Code.Should().NotBe(0, "positive control: the rerun failed at its first step, right after the recovery");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the stopped undo was finished: the old folder is back, the aside was not deleted as if the run had been committed");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task AStopOfARemoveRun_BeforeItsUnregistrationLanded_KeepsTheFolderTheSettingsStillList()
    {
        using var world = InstallWorld.Create(codex: false);
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.Removing, () => new Killed())), "setup-clients", "--remove");
        await dead.Should().ThrowAsync<Killed>();
        ModSettingsOf(world.ClaudeSettingsText).Should().Be($"{world.ModDir()}|{world.Binary}", "positive control: the settings still list our folder");

        var rerun = await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.TempWritten, () => new IOException("injected"))), "setup-clients", "--binary", world.Binary);

        // With the folder kept the install has nothing to do and the fault never fires; had the recovery deleted the folder, the install would write it again and fail at that fault, leaving none.
        rerun.Code.Should().Be(0, rerun.Err);
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash(), "the recovery did not delete a folder the settings still list");
        File.Exists(world.Record()).Should().BeFalse();
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ASettingsFileThatAnotherProgramBreaksAfterTheRecovery_IsRefused_NotACrash()
    {
        using var world = InstallWorld.Create(codex: false);
        var (oldFolder, _, next) = await WorldWithAnOldMod(world);
        var dead = async () => await world.RunAsync(world.Deps(faults: At(ClaudeMod.Steps.AsideMoved, () => new Killed())), "setup-clients", "--binary", next);
        await dead.Should().ThrowAsync<Killed>();

        var faults = AtEach((ClaudeMod.Steps.AsideRestored, () => world.Put(world.ClaudeSettings, "{ not json")));
        var (_, output, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next);

        output.Result("claude").Should().Be("refused", "the install read the file again and refused it");
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain("cannot be changed");
        ModWorld.TreeHash(world.ModDir()).Should().Be(oldFolder, "the recovery put the old folder back, and nothing else changed");
    }

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task ACommitThatCannotBeSaved_IsReportedAsSuch_AndTheAsideStaysForTheNextRun()
    {
        using var world = InstallWorld.Create(codex: false);
        var (_, _, next) = await WorldWithAnOldMod(world);
        var kept = new Dictionary<string, string>();

        var faults = AtEach((ClaudeMod.Steps.RegistrationWritten, () => BlockTheRecord(world, kept)));
        var (code, output, err) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", next);

        code.Should().Be(0, err);
        output.Target("claude", ClaudeMod.KindWord).GetProperty("reason").GetString().Should().Contain("could not be marked committed", "the answer names the step that did not end, not the delete of the aside");
        world.ModsFolderNames().Should().Contain(name => name.StartsWith(".coai-band.old-", StringComparison.Ordinal), "the aside was not deleted while the record cannot say committed");
        UnblockTheRecord(world, kept);

        var (rerunCode, _, rerunErr) = await world.RunAsync("--binary", next);

        rerunCode.Should().Be(0, rerunErr);
        world.ModsFolderNames().Should().Equal(new[] { "coai-band" }, "the next run read the settings, committed the run and deleted the aside");
        ModWorld.TreeHash(world.ModDir()).Should().Be(ModWorld.EmbeddedHash());
        File.Exists(world.Record()).Should().BeFalse();
    }
}
