using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A session file keeps the members a NEWER server wrote into it, when an OLDER server loads it and saves it again.
/// </summary>
/// <remarks>
/// <para>Several <c>coai-mcp</c> processes share one data folder, and a window that was not reloaded after an update runs the
/// older binary. That binary read the file with a context that skips what it does not know, and wrote back only what it
/// knew — so a member a newer release added was gone after one save. The fixtures here plant members no type declares
/// (<c>futureRoot</c>, <c>futureRound</c>, …): they stand for what a newer release will add, and the test is that they come back
/// out of <see cref="SessionStore.Save"/> with the same value.</para>
/// <para>Every fixture carries <c>"rejections": []</c> because it is built by serialising a real session — a hand-made file
/// without the member loads with a default <c>ImmutableArray</c> and the next save throws (plan §3, side finding).</para>
/// </remarks>
public sealed class ASessionFileKeepsWhatANewerServerWroteTests : IDisposable
{
    private const string Repo = "D:/fixture-bag";
    private const string Branch = "main";

    private readonly TempDir _data = TempDir.For("session-bag-");

    /// <summary>The placeholder for the first role of <c>state.config.roles</c>, whatever it is called.</summary>
    private const string FirstRole = "{role}";

    /// <summary>One unknown member: where it sits (a path of object names; an index is written <c>name[0]</c>), its name, its JSON.</summary>
    private sealed record Planting(string[] Where, string Name, string Json)
    {
        public string Label => $"{(Where.Length == 0 ? "root" : string.Join('.', Where))} unknown member {Name}";
    }

    /// <summary>One at the root, in the state, its config, one role gate, a round and a reviewer row.</summary>
    private static readonly Planting[] Planted =
    [
        new Planting([], "futureRoot", """{"a":1,"b":[1,2,{"c":true}]}"""),
        new Planting(["state"], "futureState", "\"text\""),
        new Planting(["state", "config"], "futureConfig", "42.5"),
        new Planting(["state", "config", "roles", FirstRole], "futureGate", """{"n":null,"m":[]}"""),
        new Planting(["rounds[0]"], "futureRound", """{"claude":{"lines":12,"files":[1,2,3]},"codex":{"lines":0,"files":[]}}"""),
        new Planting(["rounds[0]", "reviewerStates[0]"], "futureReviewer", "\"r\""),
    ];

    private readonly List<TempDir> _extra = [];

    public void Dispose()
    {
        _data.Dispose();
        _extra.ForEach(d => d.Dispose());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static PersistedSession Baseline(string repo)
    {
        var state = new SessionState("bag-1", repo, Branch, new PanelConfig()) { Stage = Stage.CodeReview };
        var reviewer = new ReviewerState("codex", "correctness", ReviewerState.Done, 2);
        var round = new RoundRecord("CodeReview", 1, "proceed", 0, "codex", new DateTime(2026, 10, 18, 9, 0, 0, DateTimeKind.Utc))
        {
            ReviewerStates = [reviewer],
            Sha = "abc123",
        };

        return new PersistedSession(state, [round])
        {
            OpenedUtc = new DateTime(2026, 10, 18, 8, 0, 0, DateTimeKind.Utc),
            PlanText = "THE SCOPE",
        };
    }

    /// <summary>A file as an OLDER server finds it: the baseline session with every <see cref="Planted"/> member added.</summary>
    private static string Plant(SessionStore store, IEnumerable<Planting> unknowns, string repo = Repo)
    {
        var json = JsonNode.Parse(JsonSerializer.Serialize(Baseline(repo), ServerJsonContext.Default.PersistedSession))!.AsObject();
        foreach (var unknown in unknowns)
        {
            Locate(json, unknown.Where)[unknown.Name] = JsonNode.Parse(unknown.Json);
        }

        var file = store.FileFor(repo, Branch);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json.ToJsonString());
        return file;
    }

    private static JsonObject Locate(JsonObject root, string[] where)
    {
        JsonNode node = root;
        foreach (var step in where)
        {
            node = Step(node, step);
        }

        return node.AsObject();
    }

    private static JsonNode Step(JsonNode node, string step)
    {
        if (step == FirstRole)
        {
            return node.AsObject().First().Value!;
        }

        var open = step.IndexOf('[');
        return open < 0
            ? node[step]!
            : node[step[..open]]![int.Parse(step[(open + 1)..step.IndexOf(']')])]!;
    }

    private static void AssertEveryUnknownIsThere(string file, IEnumerable<Planting> unknowns)
    {
        var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        // One scope: a loss at every level is reported together, not only the first one met.
        using var scope = new FluentAssertions.Execution.AssertionScope();
        foreach (var unknown in unknowns)
        {
            var parent = Locate(json, unknown.Where);
            parent.TryGetPropertyValue(unknown.Name, out var kept).Should().BeTrue(unknown.Label);
            JsonNode.DeepEquals(kept, JsonNode.Parse(unknown.Json)).Should().BeTrue(
                $"{unknown.Label} must come back with the value it had, not {kept?.ToJsonString()}");
        }
    }

    [Fact]
    public void AnOlderServersReSave_KeepsEveryMemberItDoesNotKnow()
    {
        var store = new SessionStore(_data);
        var file = Plant(store, Planted);

        var loaded = store.Load(Repo, Branch)!;
        store.Save(loaded);

        AssertEveryUnknownIsThere(file, Planted);
    }

    /// <summary>Opens a planted file, lets the test change it, writes it back — for the shapes a plain planting cannot say.</summary>
    private static void Edit(string file, Action<JsonObject> change)
    {
        var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        change(json);
        File.WriteAllText(file, json.ToJsonString());
    }

    /// <summary>How many times an object spells one member name, in any case — what a re-save must keep at ONE.</summary>
    private static int Spelled(string file, string[] where, string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var element = document.RootElement;
        foreach (var step in where)
        {
            element = StepIn(element, step);
        }

        return element.EnumerateObject().Count(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static JsonElement StepIn(JsonElement element, string step)
    {
        var open = step.IndexOf('[');
        return open < 0
            ? element.GetProperty(step)
            : element.GetProperty(step[..open])[int.Parse(step[(open + 1)..step.IndexOf(']')])];
    }

    private static JsonElement Value(string json) => JsonDocument.Parse(json).RootElement.Clone();

    /// <summary>A bag with what it held and one more entry — a copy, never the dictionary it was given.</summary>
    private static Dictionary<string, JsonElement> WithEntry(Dictionary<string, JsonElement>? bag, string name, string json) =>
        new(bag ?? []) { [name] = Value(json) };

    /// <summary>
    /// The JSON member names of each type whose file members are kept — COMMITTED here, so that a release which removes or renames
    /// one is stopped until it tells the scrub (<see cref="RetiredMembers"/>).
    /// </summary>
    private static readonly (JsonTypeInfo Info, string[] Members)[] Committed =
    [
        (ServerJsonContext.Default.PersistedSession,
            ["state", "rounds", "openedUtc", "pending", "planText", "featureBase", "carried", "caller", "usedPrompts", "duties", "manual"]),
        (ServerJsonContext.Default.SessionState,
            ["sessionId", "repoPath", "branch", "config", "stage", "roundsRunThisStage", "awaitingResolve", "planProceeded", "advanceOnResolve", "rejections", "secondRound", "document", "isDocumentSession", "feature", "isFeatureSession", "inherited", "declarations", "architectureTrack", "designTrack"]),
        (ServerJsonContext.Default.PanelConfig,
            ["catalog", "roles"]),
        (ServerJsonContext.Default.RoleGate,
            ["maxRounds", "threshold", "enabled"]),
        (ServerJsonContext.Default.RoundRecord,
            ["stage", "number", "verdict", "gatingCount", "reviewers", "completedUtc", "status", "startedUtc", "runnerPid", "sha", "note", "key", "admittedBy", "repeats", "loggedNote", "reviewerStates", "caller", "size", "gitlinks", "planSource", "subject", "tokensIn", "tokensOut", "costUsd", "costNote", "usageNote", "authors", "workItem", "conventionsRevision"]),
        (ServerJsonContext.Default.ReviewerState,
            ["provider", "role", "status", "findings", "note", "seconds", "model", "effort", "warning"]),
    ];

    [Fact]
    public void EveryBaggedTypesMembers_AreTheListedOnesOrRetired()
    {
        // A rename matters most: the old name in old files becomes a bag entry, and the new property starts empty.
        var problems = Committed.SelectMany(c => MemberProblems(c.Info, c.Members)).ToList();

        string.Join("; ", problems).Should().BeEmpty("a member that went away is named in RetiredMembers, a member that came is added to the list");
    }

    private static IEnumerable<string> MemberProblems(JsonTypeInfo info, string[] committed)
    {
        var actual = info.Properties.Where(p => !p.IsExtensionData).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var retired = RetiredMembers.Shipped.Of(info.Type);
        var listed = committed.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. listed.Except(actual).Except(retired).Select(n => $"{info.Type.Name}.{n} is gone and is not in RetiredMembers"),
            .. actual.Except(listed).Select(n => $"{info.Type.Name}.{n} is new and is not in the committed list"),
            .. retired.Intersect(actual).Select(n => $"{info.Type.Name}.{n} is retired but still a member"),
        ];
    }

    private PanelService Service() =>
        new(
            new PanelSettings { Rounds = PanelConfig.Uniform(3, 2), DataDir = _data },
            VaultKeys.None("no vault in tests"),
            default,
            new ProcessLauncher(),
            Logger.None, Noticing.None);
}
