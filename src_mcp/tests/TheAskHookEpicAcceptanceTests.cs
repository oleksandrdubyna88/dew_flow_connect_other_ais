using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using CoaiMcp.Install;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The acceptance of epoch 4 E1 on the REAL binary (s5 t1): the first call of a session is answered by the rows, a call in the next 30 minutes gets nothing (the person has the widget), a call after the window
/// is answered again; every bad road prints nothing and exits 0; and the installer writes the hook only when the capability record says <c>measured</c>. The rows are the FAKE CLI: no paid call, no real home.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheAskHookEpicAcceptanceTests : IAsyncLifetime
{
    private const string Session = "00000000-0000-4000-8000-0000000000e1";

    private readonly string _data = TempDir.For("coai-askhook-epic-data-").Path;
    private readonly string _home = TempDir.For("coai-askhook-epic-home-").Path;
    private readonly string _mapFile = Path.Combine(TempDir.For("coai-askhook-epic-map-").Path, "model-map.json");
    private TempGitRepo _repo = null!;
    private IDisposable _steering = FakeCliSteering.Unwritten;

    public async ValueTask InitializeAsync() => _repo = await AskHookProcess.RepoAsync();

    public async ValueTask DisposeAsync()
    {
        _steering.Dispose();
        await _repo.DisposeAsync();
        foreach (var dir in (string[])[_data, _home, Path.GetDirectoryName(_mapFile)!])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private string AskHookFolder => Path.Combine(_data, "ask-hook");

    /// <summary>What each row answers: the model of the row (<c>gpt-fake-N</c>) to the text its fake writes. A row that is not named fails with exit 1.</summary>
    private void Steer(params (string Model, string? Answer)[] rows)
    {
        var map = new JsonObject();
        foreach (var (model, answer) in rows)
        {
            map[model] = answer is null
                ? new JsonObject { ["exit"] = "1", ["stderr"] = "the stand-in row failed" }
                : new JsonObject { ["outfileText"] = answer };
        }

        File.WriteAllText(_mapFile, map.ToJsonString());
        _steering.Dispose();
        _steering = FakeCliSteering.Write(new Dictionary<string, string> { ["FAKECLI_MODEL_MAP"] = _mapFile });
    }

    /// <summary>The one JSON object a row is asked for: one entry for each question, by its number.</summary>
    private static string Answer(params (int Index, string[] Labels)[] questions) => new JsonObject
    {
        ["answers"] = new JsonArray([.. questions.Select(q => (JsonNode)new JsonObject
        {
            ["index"] = q.Index,
            ["labels"] = new JsonArray([.. q.Labels.Select(label => (JsonNode)JsonValue.Create(label)!)]),
            ["why"] = "a stand-in answer",
        })]),
    }.ToJsonString();

    private AskHookOutcome Run(JsonNode payload, int rows = 1, IReadOnlyDictionary<string, string>? more = null) =>
        AskHookProcess.Run(AskHookProcess.StartInfo(_data, _home, _repo.Path, AskHookProcess.RowsJson(rows), more), AskHookFixtures.Bytes(payload));

    private static JsonObject Call(string session = Session) =>
        AskHookFixtures.Call(session, string.Empty, AskHookFixtures.ColorQuestionNode(), AskHookFixtures.AnimalQuestionNode());

    private void State(string session, TimeSpan age)
    {
        var path = new QuestionWindowStore(_data, TimeProvider.System).StatePathOf(session);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var reserved = DateTimeOffset.UtcNow - age;
        string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        File.WriteAllText(path, $"{{\"state\":\"answering\",\"reservedUtc\":\"{Iso(reserved)}\",\"windowEndsUtc\":\"{Iso(reserved + TimeSpan.FromMinutes(30))}\"}}");
    }

    // ---------- d1: answered, then the person, then answered again ----------

    [Fact]
    public void Call1OfASession_PrintsOneObjectWithAnAnswerForEveryQuestion()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));

        var run = Run(Call());

        run.Code.Should().Be(0, run.Err);
        run.Out.TrimEnd('\n').Should().NotContain("\n", "one object on one line");
        var output = JsonNode.Parse(run.Out)!.AsObject();
        output.Select(p => p.Key).Should().Equal("hookSpecificOutput");
        var hook = output["hookSpecificOutput"]!;
        hook["hookEventName"]!.GetValue<string>().Should().Be("PreToolUse");
        hook["permissionDecision"]!.GetValue<string>().Should().Be("allow");
        var answers = hook["updatedInput"]!["answers"]!.AsObject();
        answers.Select(p => p.Key).Should().Equal(AskHookFixtures.ColorQuestion, AskHookFixtures.AnimalQuestion);
        answers[AskHookFixtures.ColorQuestion]!.GetValue<string>().Should().Be("Blue");
        answers[AskHookFixtures.AnimalQuestion]!.GetValue<string>().Should().Be("Dog");
        hook["updatedInput"]!["questions"]!.AsArray().Should().HaveCount(2, "the questions go back as received");
    }

    /// <summary>
    /// The hook reads the folder the person chose (issue #1206): Claude Code starts the handler with no COAI_* variable, so the installed command line is the only place the folder can come from. Everything here is what the installer
    /// wrote: the arguments are read out of settings.json, and the rows exist only in the settings file of that folder and side.
    /// </summary>
    [Fact]
    public async Task TheInstalledHandler_AsksTheRowsOfTheChosenDataFolder_WithNoVariableInItsEnvironment()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));
        using var world = InstallWorld.Create(codex: false);
        world.DataDir = _data;
        world.DataSide = "side-a";
        world.Put(Path.Combine(_data, "side-a", "settings.json"), new JsonObject { ["COAI_CONSASK_ROWS"] = AskHookProcess.RowsJson(1) }.ToJsonString());
        (await world.RunAsync("--binary", world.Binary)).Code.Should().Be(0);
        var handler = ClaudeHookFixtures.Handlers(JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.AsArray().Single()).Single()!;

        var start = AskHookProcess.StartInfo(_data, _home, _repo.Path);
        start.ArgumentList.Clear();
        foreach (var arg in handler["args"]!.AsArray())
        {
            start.ArgumentList.Add(arg!.GetValue<string>());
        }

        start.Environment.Remove("COAI_DATA_DIR");
        start.Environment.Remove("XDG_DATA_HOME");
        start.Environment["LOCALAPPDATA"] = _home;
        Directory.CreateDirectory(Path.Combine(_home, ".local", "share")); // the default folder is one a real home has
        var run = AskHookProcess.Run(start, AskHookFixtures.Bytes(Call()));

        run.Code.Should().Be(0, run.Err);
        run.Out.Should().NotBeEmpty($"the row of the chosen folder answers; the hook said: {run.Err}");
        JsonNode.Parse(run.Out)!["hookSpecificOutput"]!["updatedInput"]!["answers"]![AskHookFixtures.ColorQuestion]!.GetValue<string>().Should().Be("Blue");
    }
}
