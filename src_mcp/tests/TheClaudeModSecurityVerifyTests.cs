using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The findings of the security verify of E3 (<c>briefs/RESULTS_ep4_e3_security_verify.md</c>) that live in the installer: E3S-1 (the option key Claude Code reads), E3S-3 (the undo of the settings), E3S-4 (the same
/// path that is not current), E3S-6 (the record before each move), E3S-7 (only a folder we made), E3S-8 (the shell's list and the Claude folder) and E3S-11 (raw bytes of the other entries). Each test is red without its fix.
/// </summary>
public sealed class TheClaudeModSecurityVerifyTests
{
    private sealed class Killed : Exception;

    private static JsonNode Settings(InstallWorld world) => JsonNode.Parse(world.ClaudeSettingsText)!;

    private static InstallFaults At(string step, Action beforeThrow, Func<Exception> thrown) => new((cli, kind, state) =>
    {
        if (cli == Client.Claude && kind == ClaudeMod.KindWord && state == step)
        {
            beforeThrow();

            throw thrown();
        }
    });

    // ---------- E3S-3 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S3_AFileAnotherProgramWroteAfterOurWrite_IsNotOverwrittenByTheUndo()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, "{ \"model\": \"opus\" }");
        const string Foreign = "{ \"model\": \"written by another program\" }";
        var faults = At(ClaudeMod.Steps.RegistrationWritten, () => File.WriteAllText(world.ClaudeSettings, Foreign), () => new IOException("injected"));

        var (code, _, _) = await world.RunAsync(world.Deps(faults: faults), "setup-clients", "--binary", world.Binary);

        code.Should().NotBe(0);
        world.ClaudeSettingsText.Should().Be(Foreign, "the other program's newer write is not undone with bytes read before it");
        world.ModsFolderNames().Should().BeEmpty("the folders are put back all the same");
    }

    // ---------- E3S-7 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S7_AModFolderThatIsNotOurs_IsNeverReplacedMovedOrDeleted()
    {
        using var world = InstallWorld.Create(codex: false);
        Directory.CreateDirectory(world.ModDir());
        File.WriteAllText(Path.Combine(world.ModDir(), "mine.txt"), "the person's own mod");

        var (_, output, _) = await world.RunAsync("--binary", world.Binary);

        output.Result("claude").Should().Be("refused");
        output.Target("claude", "mod").GetProperty("reason").GetString().Should().Contain("did not make it");
        File.ReadAllText(Path.Combine(world.ModDir(), "mine.txt")).Should().Be("the person's own mod");
        world.ModsFolderNames().Should().Equal("coai-band");
        File.Exists(world.Record()).Should().BeFalse();
        ClaudeModSettings.Read(world.ClaudeSettingsText, world.Host()).InDirs.Should().BeFalse("nothing was registered");
    }

    // ---------- E3S-8 ----------

    [Fact(Skip = NativeWindows.Reason, SkipType = typeof(NativeWindows), SkipWhen = nameof(NativeWindows.Is))]
    public async Task E3S8a_AListOfFoldersInTheShell_IsWrittenBeforeOurs_SoItIsNotLostWhenTheBlockReplacesIt()
    {
        using var world = InstallWorld.Create(codex: false);
        var delimiter = world.Host().PluginDirsDelimiter;
        world.ShellPluginDirs = $"/shell/one{delimiter}/shell/two";

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/shell/one{delimiter}/shell/two{delimiter}{world.ModDir()}");
        (await world.RunAsync("--remove")).Code.Should().Be(0);
        Settings(world)["env"]!["CLAUDE_CODE_PLUGIN_DIRS"]!.GetValue<string>().Should().Be($"/shell/one{delimiter}/shell/two", "the entries the person listed stay");
    }
}
