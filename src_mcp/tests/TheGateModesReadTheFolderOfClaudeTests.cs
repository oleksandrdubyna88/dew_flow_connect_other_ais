using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1217: a window on another side starts <c>coai-mcp</c> here with <c>--claude-folder</c> and no variable. When the folder that Claude Code's <c>coai</c> entry names is not the one that is read, the person sees "no
/// files" while a session waits, or a choice is written where no agent reads it. The real binary, a scratch home, no other double.
/// </summary>
public sealed class TheGateModesReadTheFolderOfClaudeTests : IDisposable
{
    private const string Page = "<!DOCTYPE html><p>Приклад — page</p>";
    private const string FileId = "abcd1234.design-1";
    private static readonly string Sha = new('a', 64);
    private readonly TempDir _root = TempDir.For("coai-gates-claude-");
    private readonly string _home;
    private readonly string _chosen;

    public TheGateModesReadTheFolderOfClaudeTests()
    {
        _home = _root.At("home");
        _chosen = _root.At("chosen");
        Directory.CreateDirectory(Path.Combine(_home, ".local", "share"));
        Directory.CreateDirectory(_chosen);
    }

    public void Dispose() => _root.Dispose();

    private void ClaudeNames(string directory) => File.WriteAllText(Path.Combine(_home, ".claude.json"), new JsonObject
    {
        ["mcpServers"] = new JsonObject
        {
            ["coai"] = new JsonObject
            {
                ["command"] = "/opt/coai/coai-mcp",
                ["env"] = new JsonObject { ["COAI_DATA_DIR"] = directory, ["COAI_DATA_SIDE"] = "side-a" },
            },
        },
    }.ToJsonString());

    private static void Show(string data)
    {
        var state = new SessionState("abcd1234", "/work/repo", "feature", new PanelConfig())
        {
            Stage = Stage.DesignGate,
            PlanProceeded = true,
            Declarations = new PlanDeclarations(true, "a reason with words", false, "a reason with words"),
        }.WithTrack(GateKind.Design, new GateTrack { FileNumber = 1, ReviewRan = true, ReviewResolved = true });
        new SessionStore(data).Save(new PersistedSession(state, []));
        var folder = GateFiles.FolderOf(data, "abcd1234", GateKind.Design, 1);
        GateFiles.WriteMeta(folder, new GateMeta(FileId, "abcd1234", "/work/repo", "feature", "design", 1, "A title", "p", "r", Sha, "h1", "h2", DateTime.UtcNow, "person", GateStates.Waiting, null,
            [new GateCard("v1", "One", "the first", [], [], "small", "low")], "v1"));
        GateFiles.WriteText(folder, "gate.html", Page);
    }

    private AskHookOutcome Run(string stdin, params string[] args)
    {
        ProcessStartInfo start = AskHookProcess.StartInfo(_chosen, _home, _home);
        start.ArgumentList.Clear();
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var name in new[] { "COAI_DATA_DIR", "CLAUDE_CONFIG_DIR", "XDG_DATA_HOME" })
        {
            start.Environment.Remove(name);
        }

        start.Environment["LOCALAPPDATA"] = Path.Combine(_home, ".local", "share");
        start.StandardOutputEncoding = Encoding.UTF8;

        return AskHookProcess.Run(start, Encoding.UTF8.GetBytes(stdin));
    }

    [Fact]
    public void The_list_the_page_and_the_choice_are_those_of_the_folder_that_the_coai_entry_names()
    {
        ClaudeNames(_chosen);
        var data = Path.Combine(_chosen, "side-a");
        Show(data);

        var listed = Run("", "--gates-json", "--claude-folder");
        listed.Code.Should().Be(0, listed.Err);
        var listing = JsonNode.Parse(listed.Out)!;
        listing["files"]!.AsArray().Select(file => file!["fileId"]!.GetValue<string>()).Should().Equal(FileId);
        listing["dataDir"]!.GetValue<string>().Should().Be(data, "the caller knows by it that the flag was understood");

        Run("", "--gate-page", "--claude-folder", "--file", FileId, "--sha256", Sha).Out.Should().Be(Page);
        Run("", "--gate-page", "--claude-folder", "--file", FileId, "--sha256", new string('b', 64)).Should().Match<AskHookOutcome>(run => run.Code == 75 && run.Out.Length == 0);

        var chosen = Run("ширші кнопки", "--gate-choose", "--claude-folder", "--file", FileId, "--sha256", Sha, "--choice", "v1", "--note-file", "-");
        chosen.Code.Should().Be(0, chosen.Err);
        GateFiles.ReadChoice(GateFiles.FolderOf(data, "abcd1234", GateKind.Design, 1)).Should().BeEquivalentTo(new { Choice = "v1", Note = "ширші кнопки", By = "person" });
        new SessionStore(data).Load("/work/repo", "feature")!.State.Stage.Should().Be(Stage.CodeReview, "the waiting agent goes on");
    }

    [Fact]
    public void A_choice_with_a_screenshot_comes_through_stdin_and_the_list_says_that_this_server_takes_one()
    {
        ClaudeNames(_chosen);
        var data = Path.Combine(_chosen, "side-a");
        Show(data);
        string[] choose = ["--gate-choose-images", "--claude-folder", "--file", FileId, "--sha256", Sha, "--choice", "v1"];

        JsonNode.Parse(Run("", "--gates-json", "--claude-folder").Out)!["noteImages"]!.GetValue<bool>().Should().BeTrue();
        Run("{}", [.. choose, "--in", "/etc/hostname"]).Code.Should().Be(65, "no file is read, only stdin");
        Run("{}", choose).Code.Should().Be(65);
        var chosen = Run("""{"note":"ширше","images":[{"n":1,"type":"image/png","base64":"iVBORw0KGgoBAgM=","text":"тут"}]}""", [.. choose, "--in", "-"]);

        chosen.Code.Should().Be(0, chosen.Err);
        new SessionStore(data).Load("/work/repo", "feature")!.State.TrackOf(GateKind.Design).ChoiceNote.Should().Be("ширше\nimage 1: тут");
        var row = JsonNode.Parse(Run("", "--gates-json", "--claude-folder").Out)!["files"]![0]!;
        row["images"]![0]!["path"]!.GetValue<string>().Should().Be(Path.Combine(GateFiles.FolderOf(data, "abcd1234", GateKind.Design, 1), "note-images", "1.png"));
        row["images"]![0]!["text"]!.GetValue<string>().Should().Be("тут", "the panel reads the words under this name");
    }

    [Fact]
    public void A_damaged_user_file_is_a_refusal_and_without_one_the_default_folder_is_read()
    {
        Show(Path.Combine(_home, ".local", "share", "coai-mcp"));
        var userFile = Path.Combine(_home, ".claude.json");
        File.WriteAllText(userFile, "{ damaged");
        Run("", "--gates-json", "--claude-folder").Should().Match<AskHookOutcome>(run => run.Code == 74 && run.Out.Length == 0 && run.Err.Contains("not readable"));

        Assert.SkipUnless(OperatingSystem.IsLinux(), "only Linux takes the default folder from HOME; elsewhere this would read the real one");
        File.Delete(userFile);
        var listed = Run("", "--gates-json", "--claude-folder");
        listed.Out.Should().Contain(FileId, listed.Err);
    }

    [Theory]
    [InlineData("coai-data", "relative")]
    [InlineData("{root}/unplugged", "not found")]
    public void A_folder_that_cannot_be_known_is_a_refusal_and_never_an_empty_list(string named, string reason)
    {
        ClaudeNames(named.Replace("{root}", _root.Path, StringComparison.Ordinal));
        // What a wrong resolution would list: the relative name under the working folder, and the default folder.
        Show(Path.Combine(_home, "coai-data", "side-a"));
        Show(Path.Combine(_home, ".local", "share", "coai-mcp"));

        var run = Run("", "--gates-json", "--claude-folder");

        run.Code.Should().Be(74);
        run.Out.Should().BeEmpty();
        run.Err.Should().Contain(reason);
    }
}
