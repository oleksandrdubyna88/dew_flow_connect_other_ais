using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E5 s4 t1 — the acceptance of the epic "Plans page" on the REAL <c>coai-mcp</c> binary (the one <see cref="ServerBinary"/> names), run as a process: d1 <c>--plan-tree</c> of this repository's own
/// <c>v2</c> folder is valid JSON with the 5 epochs and the counts of <c>--validate-work</c>; d2 for the fixture plan <c>fixtures/plan-status</c> over a database that holds a succeeded coder job and a
/// resolved code round, the three tasks have the statuses of the rule table (done, in progress "not gated", open), and a later FAILED job of the done task takes its <c>done</c> away; d3 a parent with one event
/// on itself and two child events that overlap counts all three and its wall time is the UNION of the intervals; d4 the page side: the recorded answer of the page test (<c>plan-tree-v2.json</c>) is made by the ONE
/// command <see cref="RecordCommand"/>, which <c>src/test/plansPage.test.ts</c> names, and it has the shape of the answer of this binary.
/// </summary>
/// <remarks>
/// The data folder is a temp folder of the test (<c>COAI_DATA_DIR</c>), so no event of the machine is in an answer; the repository of the fixture is a temp folder with a <c>.git</c> folder. Nothing is paid, and the
/// real home and the real data folder are never touched. The tables are written by the writers' own code (<see cref="PlanTreeRig"/>), the way <see cref="TheWorkStatusRuleTests"/> writes them.
/// </remarks>
public sealed class ThePlansEpicAcceptanceTests : IDisposable
{
    /// <summary>The one command that makes <c>src_vs_code/src/test/fixtures/plan-tree-v2.json</c>, run at the top of the repository with an empty folder as the data folder.</summary>
    internal const string RecordCommand = "coai-mcp --plan-tree v2 --json > src_vs_code/src/test/fixtures/plan-tree-v2.json";

    private const string Feature = "plan";
    private const string Story = Feature + "/epoch-1/e1-core/stories/s1-first";
    private const string StoryTwo = Feature + "/epoch-1/e1-core/stories/s2-second";
    private const string Green = Story + "/tasks/t1-green";
    private const string Declared = StoryTwo + "/tasks/t2-declared";
    private const string Open = Story + "/tasks/t3-open";

    private readonly PlanTreeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static string RepoRoot => RepoPaths.Root();

    /// <summary>The binary as a process, in <paramref name="cwd"/>, with <paramref name="data"/> as its data folder; its stdout as JSON.</summary>
    private static JsonElement Binary(string cwd, string data, params string[] args)
    {
        var info = OneShotProcess.StartInfo(data, args);
        info.WorkingDirectory = cwd;
        var (code, said, err) = OneShotProcess.Run(info, OneShotProcess.DefaultDeadline);
        code.Should().Be(0, err);

        return JsonDocument.Parse(said).RootElement.Clone();
    }

    private JsonElement FixtureTree() => Binary(_rig.Root, _rig.Data, "--plan-tree", Feature, "--json");

    private static JsonElement Item(JsonElement tree, string path) => PlanTreeRig.Item(tree, path);

    private static string Status(JsonElement tree, string path) => Item(tree, path).GetProperty("status").GetString()!;

    /// <summary>The fixture plan in the rig's checkout, in place of the rig's own small plan.</summary>
    private void PlaceTheFixturePlan()
    {
        Directory.Delete(_rig.FeatureFolder, recursive: true);
        var source = Path.Combine(RepoRoot, "src_mcp", "tests", "fixtures", "plan-status", Feature);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(_rig.FeatureFolder, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    // ---------- d1: the real tree of v2 ----------

    [Fact]
    public void TheRealBinary_GivesTheTreeOfV2_WithFiveEpochsAndTheCountsOfValidateWork()
    {
        using var data = TempDir.For("coai-plans-accept-data-");
        var tree = Binary(RepoRoot, data.Path, "--plan-tree", "v2", "--json");
        var validated = Binary(RepoRoot, data.Path, "--validate-work", "v2");

        tree.GetProperty("mode").GetString().Should().Be("plan-tree");
        tree.GetProperty("items").EnumerateArray().Count(item => item.GetProperty("level").GetString() == "epoch").Should().Be(5, "v2 has 5 epochs");
        var counts = tree.GetProperty("counts");
        counts.GetProperty("epochs").GetInt32().Should().Be(5);
        foreach (var name in new[] { "epochs", "epics", "stories", "tasks" })
        {
            counts.GetProperty(name).GetInt32().Should().Be(validated.GetProperty("counts").GetProperty(name).GetInt32(), $"the counts of {name} are the counts of --validate-work");
        }

        var items = tree.GetProperty("items").EnumerateArray().ToList();
        items.Count(item => item.GetProperty("level").GetString() == "task").Should().Be(counts.GetProperty("tasks").GetInt32());
        items.Select(item => item.GetProperty("path").GetString()).Distinct().Count().Should().Be(items.Count, "an item has one path");
        tree.GetProperty("valid").GetBoolean().Should().Be(validated.GetProperty("valid").GetBoolean());
    }

    // ---------- d2 and d3: the status rule and the parent numbers, over a database ----------

    [Fact]
    public void TheFixturePlan_HasTheStatusesOfTheRuleTable_AndALaterFailedJobTakesDoneAway()
    {
        PlaceTheFixturePlan();
        _rig.Job(Green, "succeeded", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(20), id: "r-a");
        _rig.Round(Green, "CodeReview", "proceed", PlanTreeRig.Stamp(21), PlanTreeRig.Stamp(25));

        var before = FixtureTree();

        Status(before, Green).Should().Be("done", "a succeeded coder job and a resolved code round that proceeds");
        Item(before, Green).GetProperty("greenBy").GetString().Should().Be("coder-job");
        Status(before, Declared).Should().Be("in-progress", "it declares done and no gate covers it");
        Item(before, Declared).GetProperty("notGated").GetBoolean().Should().BeTrue("the page says \"not gated\"");
        Status(before, Open).Should().Be("open", "no event and no declared status");
        Status(before, Story).Should().Be("in-progress", "one task done, one open");

        _rig.Job(Green, "failed", PlanTreeRig.Stamp(40), PlanTreeRig.Stamp(45), id: "r-b");
        var after = FixtureTree();

        Status(after, Green).Should().Be("in-progress", "a later failed job takes done away");
        Item(after, Green).GetProperty("statusReason").GetString().Should().Contain("failed");
        Status(after, Declared).Should().Be("in-progress");
        Status(after, Open).Should().Be("open");
    }

    [Fact]
    public void AParentWithOneEventOnItself_AndTwoOverlappingChildEvents_CountsAllThree_AndItsWallTimeIsTheUnion()
    {
        PlaceTheFixturePlan();
        _rig.Round(Story, "CodeReview", "proceed", PlanTreeRig.Stamp(0), PlanTreeRig.Stamp(10));
        _rig.Job(Green, "succeeded", PlanTreeRig.Stamp(5), PlanTreeRig.Stamp(20), id: "r-a");
        _rig.Job(Green, "succeeded", PlanTreeRig.Stamp(15), PlanTreeRig.Stamp(30), id: "r-b");

        var rollup = Item(FixtureTree(), Story).GetProperty("rollup");

        rollup.GetProperty("rounds").GetInt32().Should().Be(1, "the gate of the story itself is counted");
        rollup.GetProperty("gates").GetInt32().Should().Be(1);
        rollup.GetProperty("roleJobs").GetProperty("count").GetInt32().Should().Be(2, "both jobs of the task below it are counted");
        rollup.GetProperty("wallSeconds").GetDouble().Should().Be(30 * 60, "10:00 to 10:30 is one interval of the union, not 10 + 15 + 15 minutes");
        Item(FixtureTree(), Story).GetProperty("report").GetProperty("roleJobs").GetProperty("count").GetInt32().Should().Be(0, "the story's own numbers are the events that name it");
    }

    // ---------- d4: the page side ----------

    [Fact]
    public void TheRecordedAnswerOfThePageTest_IsMadeByOneNamedCommand_AndHasTheShapeOfThisBinarysAnswer()
    {
        // reads-another-program: d4 of s4 t1 is that the page test NAMES the command that made its fixture; the file is searched for that one line of text and nothing in it is parsed.
        var pageTest = File.ReadAllText(Path.Combine(RepoRoot, "src_vs_code", "src", "test", "plansPage.test.ts"));
        pageTest.Should().Contain(RecordCommand.Replace("coai-mcp --plan-tree v2 --json >", "coai-mcp --plan-tree v2 --json &gt;"), "the page test names the command that made its fixture");

        using var data = TempDir.For("coai-plans-accept-shape-");
        var live = Binary(RepoRoot, data.Path, "--plan-tree", "v2", "--json");
        var recorded = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "src_vs_code", "src", "test", "fixtures", "plan-tree-v2.json"))).RootElement;

        Names(recorded).Should().BeEquivalentTo(Names(live), "the recorded answer has the keys of the live one");
        foreach (var level in new[] { "feature", "epoch", "epic", "story", "task" })
        {
            Names(OneOf(recorded, level)).Should().BeEquivalentTo(Names(OneOf(live, level)), $"a recorded {level} has the keys of a live one");
            Names(OneOf(recorded, level).GetProperty("rollup")).Should().BeEquivalentTo(Names(OneOf(live, level).GetProperty("rollup")));
        }

        recorded.GetProperty("items").EnumerateArray().Count(item => item.GetProperty("level").GetString() == "epoch").Should().Be(5);
    }

    private static JsonElement OneOf(JsonElement tree, string level) => tree.GetProperty("items").EnumerateArray().First(item => item.GetProperty("level").GetString() == level);

    private static IEnumerable<string> Names(JsonElement element) => element.EnumerateObject().Select(property => property.Name);
}
