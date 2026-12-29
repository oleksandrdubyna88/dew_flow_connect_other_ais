using CoaiMcp.Core.Work;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t1 — <see cref="WorkGraph"/> (scenarios G1 to G7 of the spec): the tasks of a scope and their edges from the validated plan, the order of ready tasks, and the rule for two tasks that may run together. Small plans in
/// memory, each one checked by the real validator first (a fixture the validator rejects would prove nothing), and the plan of <c>v2/</c> at HEAD for G7.
/// </summary>
public sealed class AWorkGraphTests
{
    private const string Epoch = "epoch-1";
    private const string Epic1 = "epoch-1/e1-core";

    private static string N(string epic, string story, string task) => $"{epic}/{story}/{task}";

    private static IReadOnlySet<string> Merged(params string[] nodes) => nodes.ToHashSet(StringComparer.Ordinal);

    /// <summary>A plan under construction: epics, stories and tasks written as the files of the work method, then read by the real loader after the real validator accepted them.</summary>
    private sealed class Plan
    {
        private readonly Dictionary<string, string> _files = new();
        private readonly List<string> _epics = [];

        public Plan Epic(string name, string dependsOn = "[]", bool mvp = false)
        {
            _epics.Add(name);
            _files[$"{Epoch}/{name}/epic.yaml"] = $"id: {name}\ntitle: {name}\nmvp: {(mvp ? "true" : "false")}\ndependsOn: {Block(dependsOn)}\n";

            return this;
        }

        public Plan Story(string epic, string name, string dependsOn = "[]")
        {
            _files[$"{Epoch}/{epic}/stories/{name}/story.yaml"] = $"id: {name}\ntitle: {name}\ndependsOn: {Block(dependsOn)}\n";

            return this;
        }

        public Plan Task(string epic, string story, string id, string dependsOn = "[]", bool parallel = false, int complexity = 3, string? files = null)
        {
            var named = files ?? $"\n  - src/{epic}/{story}/{id}.cs";
            _files[$"{Epoch}/{epic}/stories/{story}/tasks/{id}/task.yaml"] = WorkPlan.Task(id, complexity: complexity, dependsOn: Block(dependsOn), parallel: parallel, files: named);

            return this;
        }

        /// <summary>The reader takes no flow list but []: <c>[a, b]</c> is written as the block list the files of the plan use.</summary>
        private static string Block(string flow) =>
            flow.Trim('[', ']', ' ').Length == 0 ? "[]" : string.Concat(flow.Trim('[', ']', ' ').Split(',', StringSplitOptions.TrimEntries).Select(item => $"\n  - {item}"));

        /// <summary>The graph of <paramref name="scope"/>, after the validator found the plan valid.</summary>
        public WorkGraph Graph(string scope)
        {
            var (feature, edges) = Load();

            return WorkGraph.Of(feature, edges, scope);
        }

        public (WorkFeature Feature, IReadOnlyDictionary<string, IReadOnlyList<string>> Edges) Load()
        {
            var files = new Dictionary<string, string>(_files)
            {
                ["feature.yaml"] = "id: demo\ntitle: \"Demo plan\"\nepochs:\n  - epoch-1\n",
                [$"{Epoch}/epoch.yaml"] = $"id: epoch-1\ntitle: Foundation\ndependsOn: []\nepics:\n{string.Concat(_epics.Select(epic => $"  - {epic}\n"))}",
            };
            var report = WorkPlan.Validate(files);
            report.Errors.Should().BeEmpty("the fixture is a valid plan: " + string.Join("; ", report.Errors.Select(error => $"{error.Code} {error.Node}: {error.Message}")));
            var errors = new List<WorkError>();
            var feature = new WorkPlanLoader(new InMemoryWorkFolder(files), new StrictYamlReader(), errors).Load()!;
            var edges = WorkDependencyRules.Check(feature, errors);
            errors.Should().BeEmpty();

            return (feature, edges);
        }
    }

    private static Plan OneStory(params (string Id, string DependsOn, int Complexity)[] tasks)
    {
        var plan = new Plan().Epic("e1-core", mvp: true).Story("e1-core", "s1-first");
        foreach (var (id, dependsOn, complexity) in tasks)
        {
            plan.Task("e1-core", "s1-first", id, dependsOn, complexity: complexity);
        }

        return plan;
    }

    private static string T(string id) => N(Epic1, "s1-first", id);

    [Fact]
    public void G3_ADependsOnOfAStory_IsOneEdgeToEveryTaskOfTheNamedStory()
    {
        var plan = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a").Task("e1-core", "s1-first", "t2-b")
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-c");
        var graph = plan.Graph(Epic1);
        var c = N(Epic1, "s2-second", "t1-c");

        graph.Waits(c).Should().Equal(T("t1-a"), T("t2-b"));
        graph.Ready(Merged()).Select(task => task.Node).Should().Equal(T("t1-a"), T("t2-b"));
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Node).Should().Equal(T("t2-b"));
        graph.Ready(Merged(T("t1-a"), T("t2-b"))).Select(task => task.Node).Should().Equal(c);
    }

    // ---------- d3: together ----------

    private static Plan TwoStories(bool aParallel = true, bool bParallel = true, string aFiles = "\n  - src/a.cs", string bFiles = "\n  - src/b.cs", string secondStoryDependsOn = "[]", string bDependsOn = "[]")
    {
        return new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a", parallel: aParallel, files: aFiles)
            .Story("e1-core", "s2-second", secondStoryDependsOn).Task("e1-core", "s2-second", "t1-b", bDependsOn, parallel: bParallel, files: bFiles);
    }

    private static string A => T("t1-a");

    private static string B => N(Epic1, "s2-second", "t1-b");

    [Theory]
    [InlineData("src/dir", "src/dir/file.cs")]
    [InlineData("src/dir/file.cs", "src/dir")]
    [InlineData("src/Dir/File.cs", "SRC/dir/file.cs")]
    [InlineData("./src/dir/", "src/dir/file.cs")]
    public void G4_TheOverlapIsTheValidatorsOwn_AFolderAboveAFile_AndCaseDoNotHide_AnOverlap(string left, string right)
    {
        var graph = TwoStories(aFiles: $"\n  - {left}", bFiles: $"\n  - {right}").Graph(Epic1);

        graph.MayRunTogether(A, B).Should().BeFalse();
    }
}
