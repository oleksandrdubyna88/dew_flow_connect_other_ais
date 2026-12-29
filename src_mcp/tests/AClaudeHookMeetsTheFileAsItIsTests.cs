using System.Text.Json.Nodes;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Scenarios 4, 8, 10, 16, 17 and 18 (hook halves), v2 E3.S7 t2: an old hook at another path is MOVED, not doubled; a malformed settings.json refuses the hook alone; a file that changes under the
/// installer is read again and, past three tries, refused with nothing written; a symbolic link stays a link; and the hook is restored and removed like the MCP entry.
/// </summary>
public sealed class AClaudeHookMeetsTheFileAsItIsTests
{

    [Theory]
    [InlineData("[1, 2]")]
    [InlineData("{ \"hooks\": [1] }")]
    [InlineData("{ // a comment\n \"hooks\": {} }")]
    public async Task AWronglyShapedSettings_IsRefused_BytesUnchanged(string bad)
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, bad);

        var (code, output, _) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(78);
        output.Action("claude", "hook").Should().Be("refuse");
        var kept = ClaudeHookFixtures.WithoutMod(world);
        (kept == bad || System.Text.Json.Nodes.JsonNode.Parse(kept)!.ToJsonString() == System.Text.Json.Nodes.JsonNode.Parse(bad)!.ToJsonString())
            .Should().BeTrue("the hook wrote nothing (the mod target, a separate target of the same file, may have its own keys)");
    }

    private static InstallFaults ForeignWriterOnAttempts(int lastAttempt, List<int> seen) => new(
        InstallFaults.None.AfterState,
        (file, attempt) =>
        {
            Record(seen, attempt);
            if (attempt <= lastAttempt)
            {
                File.WriteAllText(file, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(file), "\"model\": \"[^\"]*\"", $"\"model\": \"changed-{attempt}\""));
            }
        });

    /// <summary>
    /// Records an attempt of the first two runs of attempts (the hook's and the ask hook's) only. The Claude mod target edits the same file after them, so its reads come here too: the third run that starts (a first attempt after two
    /// first attempts) leaves the sentinel -1, and nothing is recorded after it.
    /// </summary>
    private static void Record(List<int> seen, int attempt)
    {
        if (seen.Contains(-1))
        {
            return;
        }

        seen.Add(attempt == 1 && seen.Count(recorded => recorded == 1) >= 2 ? -1 : attempt);
    }

    [Fact]
    public async Task Scenario10_AFileThatChangesBetweenReadAndWrite_IsReadAgain_AndTheOtherWritersChangeSurvives()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        var seen = new List<int>();

        var (code, output, err) = await world.RunAsync(world.Deps(faults: ForeignWriterOnAttempts(2, seen)), "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        seen.TakeWhile(attempt => attempt > 0).Should().Equal([1, 2, 3, 1, 2, 3], "one read-again cycle for each of the two settings targets");
        output.Action("claude", "hook").Should().Be("add");
        output.Action("claude", "ask-hook").Should().Be("add");
        world.ClaudeSettingsText.Should().Contain("\"model\": \"changed-2\"", "the other writer's last change is not overwritten with the text read first");
        ClaudeHookFixtures.OurHandlers(world.ClaudeSettingsText).Should().HaveCount(1);
        Directory.GetFiles(Path.GetDirectoryName(world.ClaudeSettings)!).Should().ContainSingle(file => file.EndsWith("settings.json"), "no temporary file is left");
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task Scenario18_ASymlinkedSettings_StaysALink_AndItsTargetIsWritten()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "symbolic links need a privilege on Windows");
        using var world = InstallWorld.Create(codex: false);
        var target = Path.Combine(world.Root, "dotfiles", "settings.json");
        world.Put(target, ClaudeHookFixtures.Lived);
        Directory.CreateDirectory(Path.GetDirectoryName(world.ClaudeSettings)!);
        File.CreateSymbolicLink(world.ClaudeSettings, target);

        var (code, _, err) = await world.RunAsync("--binary", world.Binary);

        code.Should().Be(0, err);
        new FileInfo(world.ClaudeSettings).LinkTarget.Should().Be(target, "the link is still there, pointing where it did");
        ClaudeHookFixtures.OurHandlers(File.ReadAllText(target)).Should().HaveCount(1);
        ClaudeHookFixtures.WithoutOurs(File.ReadAllText(target)).ToJsonString().Should().Be(JsonNode.Parse(ClaudeHookFixtures.Lived)!.ToJsonString());
    }

    [Fact]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public async Task TheFilesModeIsKept()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "POSIX modes");
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, ClaudeHookFixtures.Lived);
        File.SetUnixFileMode(world.ClaudeSettings, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);

        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);

        File.GetUnixFileMode(world.ClaudeSettings).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
    }

    [Fact]
    public async Task Scenario17_Remove_KeepsAForeignHandlerInOurGroup()
    {
        using var world = InstallWorld.Create(codex: false);
        world.Put(world.ClaudeSettings, $$"""
            { "hooks": { "SessionStart": [ { "hooks": [
              { "type": "command", "command": "{{world.BinaryJson}}", "args": ["--roles", "--format", "claude-hook"], "timeout": 10 },
              { "type": "command", "command": "node", "args": ["/x/keep.mjs"] }
            ] } ] } }
            """);

        var (code, _, err) = await world.RunAsync("--remove");

        code.Should().Be(0, err);
        ClaudeHookFixtures.OurHandlers(world.ClaudeSettingsText).Should().BeEmpty();
        JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["SessionStart"]![0]!["hooks"]!.AsArray().Select(handler => handler!["command"]!.GetValue<string>()).Should().Equal("node");
    }
}
