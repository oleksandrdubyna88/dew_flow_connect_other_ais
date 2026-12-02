using System.Text.Json;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E5 s1 t1: <c>coai-mcp --plan-tree &lt;feature-dir&gt; --json</c> prints the whole YAML tree of a plan as ONE object — every item with its path, title and parent, a task with its kind,
/// complexity, security flag, <c>dependsOn</c>, declared status and dod items — read by the loader <c>--validate-work</c> uses, with the validator's errors beside the item they name.
/// </summary>
public sealed class ThePlanTreeModeTests : IDisposable
{
    private readonly PlanTreeRig _rig = new();

    public void Dispose() => _rig.Dispose();

    private static string[] Paths(JsonElement answer) => [.. answer.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("path").GetString()!)];

    [Fact]
    public void TheTree_HoldsTheFeatureEpochEpicStoryAndTask_EachWithItsPathTitleAndParent()
    {
        var (code, answer, err) = _rig.Tree();

        code.Should().Be(0, err);
        answer.GetProperty("mode").GetString().Should().Be("plan-tree");
        answer.GetProperty("featureDir").GetString().Should().Be(PlanTreeRig.Feature);
        Paths(answer).Should().Equal(
            PlanTreeRig.Feature, PlanTreeRig.Epoch, PlanTreeRig.Epic, PlanTreeRig.Story, PlanTreeRig.TaskOne, PlanTreeRig.TaskTwo, PlanTreeRig.StoryTwo, PlanTreeRig.TaskThree);
        var expected = new (string Path, string Parent, string Level, string Title)[]
        {
            (PlanTreeRig.Feature, string.Empty, "feature", "Demo plan"),
            (PlanTreeRig.Epoch, PlanTreeRig.Feature, "epoch", "Foundation"),
            (PlanTreeRig.Epic, PlanTreeRig.Epoch, "epic", "Core"),
            (PlanTreeRig.Story, PlanTreeRig.Epic, "story", "First"),
            (PlanTreeRig.TaskOne, PlanTreeRig.Story, "task", "Task t1-one"),
        };
        foreach (var (path, parent, level, title) in expected)
        {
            var item = PlanTreeRig.Item(answer, path);
            item.GetProperty("parent").GetString().Should().Be(parent, path);
            item.GetProperty("level").GetString().Should().Be(level, path);
            item.GetProperty("title").GetString().Should().Be(title, path);
        }
    }

    [Fact]
    public void ATask_HasItsKindComplexitySecurityFlagDependsOnDeclaredStatusAndDodItems()
    {
        _rig.Write(new Dictionary<string, string>
        {
            [WorkPlan.TaskPath(WorkPlan.Story, "t2-two")] = WorkPlan.Task("t2-two", kind: "test", complexity: 5, dependsOn: "\n  - t1-one", extra: "security: true\nstatus: in-progress\n"),
        });

        var (code, answer, err) = _rig.Tree();

        code.Should().Be(0, err);
        var two = PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo);
        two.GetProperty("kind").GetString().Should().Be("test");
        two.GetProperty("complexity").GetInt32().Should().Be(5);
        two.GetProperty("security").GetBoolean().Should().BeTrue();
        two.GetProperty("dependsOn").EnumerateArray().Select(one => one.GetString()).Should().Equal("t1-one");
        two.GetProperty("declaredStatus").GetString().Should().Be("in-progress");
        two.GetProperty("dod").EnumerateArray().Select(one => $"{one.GetProperty("id").GetString()}={one.GetProperty("item").GetString()}").Should().Equal("d1=it works");

        var one = PlanTreeRig.Item(answer, PlanTreeRig.TaskOne);
        one.GetProperty("security").ValueKind.Should().Be(JsonValueKind.Null, "a file that says nothing about security is not a file that says false");
        one.GetProperty("declaredStatus").GetString().Should().BeEmpty("a file with no status declares none");
    }

    [Fact]
    public void ABrokenPlan_IsATreeWithItsErrorsBesideTheItemsTheyName_NotAnEmptyTree()
    {
        _rig.WriteTask(WorkPlan.Story, "t2-two", "status: finished\n");
        File.Delete(Path.Combine(_rig.FeatureFolder, "epoch-1", "epoch.yaml"));

        var (code, answer, err) = _rig.Tree();

        code.Should().Be(0, "a broken plan is an answer with its errors; the exit code is for a request that could not be served: " + err);
        answer.GetProperty("valid").GetBoolean().Should().BeFalse();
        Paths(answer).Should().HaveCount(8, "every folder of the plan is still an item");
        var bad = PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo).GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("code").GetString()).ToList();
        bad.Should().Contain("bad-value");
        PlanTreeRig.Item(answer, PlanTreeRig.Epoch).GetProperty("errors").EnumerateArray().Select(error => error.GetProperty("code").GetString()).Should().Contain("missing-file");
        PlanTreeRig.Item(answer, PlanTreeRig.TaskOne).GetProperty("errors").GetArrayLength().Should().Be(0, "an error sits beside the item it names and no other");
        PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo).GetProperty("loaded").GetBoolean().Should().BeFalse("a file with a fault is read as far as it can be and marked not loaded");
    }

    [Fact]
    public void ANoteOfTheValidator_SitsBesideTheTaskItNames()
    {
        _rig.Write(new Dictionary<string, string>
        {
            [WorkPlan.TaskPath(WorkPlan.Story, "t2-two")] = WorkPlan.Task("t2-two").Replace("title: Task t2-two", "title: Rotate the password of the vault", StringComparison.Ordinal),
        });

        var (code, answer, err) = _rig.Tree();

        code.Should().Be(0, err);
        PlanTreeRig.Item(answer, PlanTreeRig.TaskTwo).GetProperty("notes").EnumerateArray().Select(note => note.GetString()).Should().ContainSingle(note => note!.Contains("credential word", StringComparison.Ordinal));
        PlanTreeRig.Item(answer, PlanTreeRig.TaskOne).GetProperty("notes").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public void TheCountsOfTheV2Folder_EqualThoseOfValidateWork_ForTheSameFolder()
    {
        var root = RepoPaths.Root();
        var env = new Dictionary<string, string> { ["COAI_DATA_DIR"] = _rig.Data };
        var output = new StringWriter();

        var code = PlanTreeMode.Run(["--plan-tree", Path.Combine(root, "v2"), "--json"], name => env.GetValueOrDefault(name), root, output, _ => { });
        var validated = ValidateWorkMode.Evaluate(name => env.GetValueOrDefault(name), Path.Combine(root, "v2"), "v2");

        code.Should().Be(0);
        using var tree = JsonDocument.Parse(output.ToString());
        using var work = JsonDocument.Parse(validated.Json);
        var counts = tree.RootElement.GetProperty("counts");
        foreach (var name in new[] { "epochs", "epics", "stories", "tasks" })
        {
            counts.GetProperty(name).GetInt32().Should().Be(work.RootElement.GetProperty("counts").GetProperty(name).GetInt32(), name);
        }

        var levels = tree.RootElement.GetProperty("items").EnumerateArray().GroupBy(item => item.GetProperty("level").GetString()!).ToDictionary(group => group.Key, group => group.Count());
        levels["task"].Should().Be(counts.GetProperty("tasks").GetInt32(), "every task of the count is an item");
        levels["story"].Should().Be(counts.GetProperty("stories").GetInt32());
        levels["epic"].Should().Be(counts.GetProperty("epics").GetInt32());
        levels["epoch"].Should().Be(counts.GetProperty("epochs").GetInt32());
        levels["feature"].Should().Be(1);
        tree.RootElement.GetProperty("valid").GetBoolean().Should().Be(work.RootElement.GetProperty("valid").GetBoolean());
    }

    [Fact]
    public void ABadRequest_IsA65Not64_AndAnAnswerCarriesNothingOnStdout()
    {
        var outside = TempDir.For("coai-plan-tree-outside-").Path;
        var noFeature = Path.Combine(_rig.Root, "empty");
        Directory.CreateDirectory(noFeature);
        var cases = new (string Name, string[] Args)[]
        {
            ("no folder", ["--plan-tree"]),
            ("no --json", ["--plan-tree", _rig.FeatureFolder]),
            ("an unknown flag", ["--plan-tree", _rig.FeatureFolder, "--yaml"]),
            ("a folder that is not there", ["--plan-tree", Path.Combine(_rig.Root, "no-such-folder"), "--json"]),
            ("a folder with no feature.yaml", ["--plan-tree", noFeature, "--json"]),
            ("a folder outside a checkout", ["--plan-tree", outside, "--json"]),
        };

        foreach (var (name, args) in cases)
        {
            var output = new StringWriter();
            var said = new List<string>();

            var code = PlanTreeMode.Run(args, _ => null, _rig.Root, output, said.Add);

            code.Should().Be(65, $"{name} is a bad REQUEST to a mode this binary has; 64 would read as an old binary");
            output.ToString().Should().BeEmpty(name);
            string.Join('\n', said).Should().Contain("--plan-tree", name);
        }
    }

    [Fact]
    public void ADatabaseThatCannotBeRead_Is74_NotAnEmptyTree()
    {
        Directory.CreateDirectory(_rig.Data);
        File.WriteAllText(Path.Combine(_rig.Data, RoundsDb.FileName), "this is not a database, it is a sentence");
        var output = new StringWriter();
        var said = new List<string>();
        var env = new Dictionary<string, string> { ["COAI_DATA_DIR"] = _rig.Data };

        var code = PlanTreeMode.Run(["--plan-tree", _rig.FeatureFolder, "--json"], name => env.GetValueOrDefault(name), _rig.Root, output, said.Add);

        code.Should().Be(74, "the disk would not answer, which is not a plan with no events");
        output.ToString().Should().BeEmpty();
    }

    [Fact]
    public void TheMode_NeverMakesTheDataDirectory_AndAnAbsentDatabaseIsAnEmptyReportNotAnError()
    {
        var missing = Path.Combine(TempDir.For("coai-plan-tree-parent-").Path, "named-but-missing");
        var env = new Dictionary<string, string> { ["COAI_DATA_DIR"] = missing };
        var output = new StringWriter();

        var code = PlanTreeMode.Run(["--plan-tree", _rig.FeatureFolder, "--json"], name => env.GetValueOrDefault(name), _rig.Root, output, _ => { });

        code.Should().Be(0);
        Directory.Exists(missing).Should().BeFalse("a reader never makes the data directory");
        using var json = JsonDocument.Parse(output.ToString());
        json.RootElement.GetProperty("items").GetArrayLength().Should().Be(8, "the positive control: the same call did answer");
    }
}
