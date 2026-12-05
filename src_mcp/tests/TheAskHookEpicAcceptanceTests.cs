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

    private static void NothingAndZero(AskHookOutcome run, string why)
    {
        run.Code.Should().Be(0, why + " — exit 0 always");
        run.Out.Should().BeEmpty(why + " — the person gets the widget");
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

    [Fact]
    public void AMultiSelectQuestion_IsAnsweredWithTheRecordedSeparator()
    {
        Steer(("gpt-fake-1", Answer((1, ["Tests", "Docs"]))));
        var call = AskHookFixtures.Call(Session, string.Empty, AskHookFixtures.Question("Which of these should be done?", true, "Tests", "d", "Docs", "d"));

        var run = Run(call);

        run.Code.Should().Be(0, run.Err);
        JsonNode.Parse(run.Out)!["hookSpecificOutput"]!["updatedInput"]!["answers"]!["Which of these should be done?"]!.GetValue<string>().Should().Be("Tests, Docs", "the string the real widget gives (s1 M1)");
    }

    [Fact]
    public void Call2FiveMinutesLater_PrintsNothing_AndTheStateFileIsNotChanged()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));
        State(Session, TimeSpan.FromMinutes(5));
        var file = new QuestionWindowStore(_data, TimeProvider.System).StatePathOf(Session);
        var before = File.ReadAllText(file);

        var run = Run(Call());

        NothingAndZero(run, "the window of five minutes is open");
        File.ReadAllText(file).Should().Be(before, "a call that finds an open window changes nothing");
    }

    [Fact]
    public void AReservationThirtyOneMinutesOld_IsAnsweredAgain_AndTheWindowStartsAnew()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));
        State(Session, TimeSpan.FromMinutes(31));

        var run = Run(Call());

        run.Code.Should().Be(0, run.Err);
        JsonNode.Parse(run.Out)!["hookSpecificOutput"]!["permissionDecision"]!.GetValue<string>().Should().Be("allow");
        var state = JsonNode.Parse(File.ReadAllText(new QuestionWindowStore(_data, TimeProvider.System).StatePathOf(Session)))!;
        DateTimeOffset.Parse(state["reservedUtc"]!.GetValue<string>(), CultureInfo.InvariantCulture).Should().BeAfter(DateTimeOffset.UtcNow - TimeSpan.FromMinutes(2), "a new window of 30 minutes was reserved");
    }

    [Fact]
    public void TheFirstThenTheSecondCall_OfOneSession_AnswerThenNothing_OnTheRealBinary()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));

        var first = Run(Call());
        var second = Run(Call());

        first.Out.Should().Contain("\"permissionDecision\":\"allow\"");
        NothingAndZero(second, "the second call is inside the window of the first");
    }

    // ---------- d2: every bad road prints nothing ----------

    [Fact]
    public void RowsThatDisagree_GiveAnEmptyStdout_AndExitZero()
    {
        Steer(("gpt-fake-1", Answer((1, ["Red"]), (2, ["Dog"]))), ("gpt-fake-2", Answer((1, ["Blue"]), (2, ["Dog"]))));

        var run = Run(Call(), rows: 2);

        NothingAndZero(run, "one of two rows is not a strict majority");
    }

    [Fact]
    public void RowsThatAllFail_GiveAnEmptyStdout_AndExitZero()
    {
        Steer(("gpt-fake-1", null), ("gpt-fake-2", null));

        var run = Run(Call(), rows: 2);

        NothingAndZero(run, "no valid answer");
    }

    [Fact]
    public void ARowThatAnswersWithALabelThatWasNotOffered_GivesAnEmptyStdout_AndExitZero()
    {
        Steer(("gpt-fake-1", Answer((1, ["Green"]), (2, ["Dog"]))));

        var run = Run(Call());

        NothingAndZero(run, "a model cannot put its own text into the answer of the person");
    }

    // ---------- d3: no state file for a call that is not legal ----------

    [Fact]
    public void AModeOutsideAnswerModes_APairOfEqualQuestionTexts_AndNoSessionId_PrintNothing_AndLeaveNoStateFile()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));
        var outside = Call();
        outside["permission_mode"] = "bypassPermissions";
        var twins = AskHookFixtures.Call(Session, string.Empty, AskHookFixtures.ColorQuestionNode(), AskHookFixtures.ColorQuestionNode());
        var noSession = Call();
        noSession.Remove("session_id");

        AskHookSpikeFacts.AnswerModes.Should().NotContain("bypassPermissions");
        foreach (var (name, payload) in new[] { ("a mode outside answerModes", outside), ("two equal question texts", twins), ("no session_id", noSession) })
        {
            NothingAndZero(Run(payload), name);
            Directory.Exists(AskHookFolder).Should().BeFalse($"{name}: a call that is not legal makes no state file");
        }
    }

    [Fact]
    public void EveryModeOfTheRecord_IsAnswered()
    {
        Steer(("gpt-fake-1", Answer((1, ["Blue"]), (2, ["Dog"]))));
        var mode = AskHookSpikeFacts.AnswerModes.Should().NotBeEmpty().And.Subject.First();
        var call = Call();
        call["permission_mode"] = mode;

        var run = Run(call);

        run.Out.Should().Contain("\"permissionDecision\":\"allow\"", $"the mode {mode} is in answerModes");
    }

    // ---------- d4: the installer part ----------

    [Fact]
    public async Task AScratchHome_GetsTheGroup_WhenTheRecordSaysMeasured()
    {
        using var world = InstallWorld.Create(codex: false);
        var record = new AskHookCapability(AskHookCapability.Measured, [.. AskHookSpikeFacts.AnswerModes], AskHookSpikeFacts.MultiSelectSeparator);

        var (code, output, err) = await world.RunAsync(world.Deps() with { AskHook = record }, "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("add");
        var group = JsonNode.Parse(world.ClaudeSettingsText)!["hooks"]!["PreToolUse"]!.AsArray().Single()!;
        group["matcher"]!.GetValue<string>().Should().Be("AskUserQuestion");
        ClaudeHookFixtures.Handlers(group).Single()["args"]![0]!.GetValue<string>().Should().Be(AskHookMode.Argument);
    }

    [Fact]
    public async Task AScratchHome_StaysWithoutTheGroup_WhenTheRecordSaysFailed()
    {
        using var world = InstallWorld.Create(codex: false);

        var (code, output, err) = await world.RunAsync(world.Deps() with { AskHook = AskHookCapability.Off(AskHookCapability.Failed) }, "setup-clients", "--binary", world.Binary);

        code.Should().Be(0, err);
        output.Action("claude", "ask-hook").Should().Be("none");
        output.Target("claude", "ask-hook").GetProperty("reason").GetString().Should().StartWith("skipped:");
        world.ClaudeSettingsText.Should().NotContain("PreToolUse").And.NotContain("AskUserQuestion");
    }

    [Fact]
    public void TheRecordOfTheShippedFile_IsMeasured_SoTheInstallerWritesTheHookForTheRealBinary()
    {
        var record = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "install-clients.json"))).RootElement.GetProperty("claude").GetProperty("askHook");

        record.GetProperty("status").GetString().Should().Be("measured");
        AskHookSpikeFacts.Status.Should().Be("measured");
    }
}
