using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Gate;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Critical (issue #1274): <c>shared/gate-map.json</c>, which the extension draws the map of the gates from, says what the real machine does.
/// A miss shows the person a way through the gates that does not exist.
/// </summary>
/// <remarks>The transitions are made by RUNNING <see cref="RoundMachine"/>, not read from its text. <c>COAI_WRITE_GATE_MAP=1</c> writes them; without it
/// the test only compares.</remarks>
public sealed class TheMapOfTheGatesIsTheMachineTests
{
    private const string WriteSwitch = "COAI_WRITE_GATE_MAP";

    private static readonly string MapFile = Path.Combine(ProductionSources.RepositoryRoot(), "shared", "gate-map.json");
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>What a round can end like: nothing found, over the threshold with a round left, over it with none left, nobody answered.</summary>
    private static readonly (int Findings, bool Answered, int Rounds)[] Endings = [(0, true, 2), (1, true, 2), (1, true, 1), (0, false, 1)];

    private sealed record Step(string From, string On, string To);

    [Fact]
    public void Every_way_through_the_gates_is_the_one_the_machine_takes()
    {
        var real = Transitions();
        if (Environment.GetEnvironmentVariable(WriteSwitch) == "1")
        {
            Environment.GetEnvironmentVariable("CI").Should().BeNullOrEmpty("the map is written by a person, never by CI");
            Write(real);
        }

        var drawn = Map()["transitions"]!.AsArray()
            .SelectMany(one => one!["on"]!.AsArray().Select(on => new Step(Text(one["from"]), Text(on), Text(one["to"]))));

        drawn.Should().BeEquivalentTo(real, $"the map is what the machine does; run this test with {WriteSwitch}=1 and look at the difference");
    }

    [Fact]
    public void Every_stage_has_a_stop_and_every_tool_a_stop_names_is_served()
    {
        var stops = Map()["stops"]!.AsArray().Select(one => one!).ToList();
        var served = Tools.All(new RefusingServiceSource("only listed")).Select(tool => tool.ProtocolTool.Name).ToHashSet();

        stops.Where(one => Text(one["kind"]) == "stage").Select(one => Text(one["key"])).Should().BeEquivalentTo(
            Stages.All.Select(stage => stage.Stage).Where(stage => stage != Stage.Done).Select(stage => stage.ToString()),
            "who adds a stage adds its stop");
        stops.SelectMany(one => one["tools"]!.AsArray().Select(Text)).Should().OnlyContain(tool => served.Contains(tool));
        GateCounts.Read(Path.Combine(Path.GetTempPath(), "coai-no-such-folder"), null, DateTime.UnixEpoch).Stops.Select(stop => stop.Key)
            .Should().BeEquivalentTo(stops.Select(one => Text(one["key"])), "a stop that nobody counts says for ever that its database does not track it");
    }

    [Fact]
    public void Who_is_asked_at_a_stage_is_what_the_server_asks()
    {
        Map()["stops"]!.AsArray().Where(one => one!["row"] is null).Select(one => Text(one!["kind"])).Should().OnlyContain(kind => kind != "stage", "only a stage is read by a row of the models");
        foreach (var stop in Map()["stops"]!.AsArray().Select(one => one!).Where(one => Text(one["kind"]) == "stage"))
        {
            var stage = Enum.Parse<Stage>(Text(stop["key"]));
            var row = Text(stop["row"]);

            Switches.Where(one => one.Value("").Serves(stage)).Select(one => one.Key).Should().Equal([row], $"{stage} reads one switch");
            Switches[row]("remote").Serves(stage).Should().Be(stop["onlyHere"] is null, $"{stage} on a Team server");
        }
    }

    /// <summary>A row with one switch on, and no other.</summary>
    private static readonly Dictionary<string, Func<string, ProviderSettings>> Switches = new()
    {
        ["plan"] = runtime => Off(runtime) with { Plan = true },
        ["code"] = runtime => Off(runtime) with { Code = true },
        ["document"] = runtime => Off(runtime) with { Documents = DocumentReviews.Yes },
        ["feature"] = runtime => Off(runtime) with { Feature = true },
    };

    private static ProviderSettings Off(string runtime) =>
        new("one") { Enabled = true, Runtime = runtime.Length == 0 ? "codex" : runtime, Plan = false, Code = false, Documents = DocumentReviews.No, Feature = false };

    private static HashSet<Step> Transitions() =>
    [
        .. Stages.All.Where(stage => stage.Stage != Stage.Done).SelectMany(stage => Starts(stage.Stage)).SelectMany(Rounds),
        .. Choices(Gated(ui: true, architecture: true)), .. Choices(Gated(ui: false, architecture: true)), .. Choices(Gated(ui: true, architecture: false)),
        Reopened(Stage.Done, "tests", RoundMachine.BeginTestsRound),
        Reopened(Stage.Done, "again", RoundMachine.BeginCodeRoundAgain),
        Reopened(Stage.TestsReview, "again", RoundMachine.BeginCodeRoundAgain),
    ];

    /// <summary>A session that stands at a stage; the plan's may have declared each of the changes.</summary>
    private static IEnumerable<SessionState> Starts(Stage stage) => stage == Stage.PlanReview
        ? [At(stage), Declared(false, true), Declared(true, false), Declared(true, true)]
        : [At(stage)];

    private static SessionState At(Stage stage) => new("s-1", "D:/repo", "feature/x", new PanelConfig()) { Stage = stage, PlanProceeded = stage != Stage.PlanReview };

    private static SessionState Declared(bool ui, bool architecture) => At(Stage.PlanReview) with { Declarations = new PlanDeclarations(ui, "a reason", architecture, "a reason") };

    private static IEnumerable<Step> Rounds(SessionState start) => Endings.SelectMany(ending => Round(start, ending.Findings, ending.Answered, ending.Rounds));

    /// <summary>One round and its resolve; a feature round that asks for a second is given one, which is where it ends without an approval.</summary>
    private static IEnumerable<Step> Round(SessionState start, int findings, bool answered, int rounds)
    {
        var state = start with { Config = With(rounds) };
        var gate = findings == 0 ? GateResult.Empty : new GateResult(findings, false, [Blocking], []);
        var answers = answered ? ReviewerSummary.AllAnswered(2) : Nobody;
        for (var more = true; more;)
        {
            var ok = (Transition.Ok)RoundMachine.CompleteRound(state, gate, answers);
            state = ((Transition.Moved)RoundMachine.Resolve(ok.State, [])).State;
            yield return new Step(start.Stage.ToString(), Word(ok.Verdict), state.Stage.ToString());
            more = AsksForASecond(start, ok);
        }
    }

    private static bool AsksForASecond(SessionState start, Transition.Ok ok) => ok.Verdict is RoundVerdict.Revise && start.Stage == Stage.FeatureReview;

    private static readonly ReviewerSummary Nobody = new(2, 0, ["codex: no answer", "antigravity: no answer"]);

    private static readonly Finding Blocking = new(Severity.Blocking, Category.Security, "src/A.cs", 1, "one", "why", "fix", ["codex"]);

    private static PanelConfig With(int rounds) => new(new PanelConfig().Roles.ToDictionary(role => role.Key, _ => new RoleGate(rounds, 0)));

    private static IEnumerable<Step> Choices(SessionState gated)
    {
        var gate = RoundMachine.GateOf(gated.Stage)!.Value;
        foreach (var (choice, word) in new[] { ("v1", "chosen"), ("neither", "neither") })
        {
            var next = RoundMachine.Choose(gated, gate, 1, choice, "One", string.Empty, "person");
            yield return new Step(gated.Stage.ToString(), word, next.Stage.ToString());
        }
    }

    private static SessionState Gated(bool ui, bool architecture)
    {
        var ok = (Transition.Ok)RoundMachine.CompleteRound(Declared(ui, architecture), GateResult.Empty, ReviewerSummary.AllAnswered(2));

        return ((Transition.Moved)RoundMachine.Resolve(ok.State, [])).State;
    }

    private static Step Reopened(Stage from, string word, Func<SessionState, Transition> begin) =>
        new(from.ToString(), word, ((Transition.Moved)begin(At(from))).State.Stage.ToString());

    private static string Word(RoundVerdict verdict) => JsonNamingPolicy.SnakeCaseLower.ConvertName(verdict.GetType().Name);

    private static JsonNode Map() => JsonNode.Parse(File.ReadAllText(MapFile))!;

    private static string Text(JsonNode? node) => node!.GetValue<string>();

    private static void Write(IEnumerable<Step> steps)
    {
        var map = Map();
        map["transitions"] = new JsonArray([.. steps.GroupBy(step => (step.From, step.To)).OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal).Select(pair => (JsonNode)new JsonObject
        {
            ["from"] = pair.Key.From,
            ["to"] = pair.Key.To,
            ["on"] = new JsonArray([.. pair.Select(step => step.On).Order(StringComparer.Ordinal).Select(on => (JsonNode)on)]),
        })]);
        File.WriteAllText(MapFile, map.ToJsonString(Indented).ReplaceLineEndings("\n") + "\n");
    }
}
