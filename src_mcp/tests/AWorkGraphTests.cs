using CoaiMcp.Core.Work;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t1 — <see cref="WorkGraph"/> (scenarios G1 to G7 of the spec): the stories of a scope (a story is the last level, issue #1161) and their edges from the validated plan, the order of ready stories, and the rule for two stories that may run together. Small plans in
/// memory, each one checked by the real validator first (a fixture the validator rejects would prove nothing), and the plan of <c>v2/</c> at HEAD for G7.
/// </summary>
public sealed class AWorkGraphTests
{
    private const string Epoch = "epoch-1";
    private const string Epic1 = "epoch-1/e1-core";

    private static IReadOnlySet<string> Merged(params string[] nodes) => nodes.ToHashSet(StringComparer.Ordinal);

    /// <summary>A plan under construction: epics and stories written as the files of the work method, then read by the real loader after the real validator accepted them.</summary>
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

        public Plan Story(string epic, string id, string dependsOn = "[]", bool parallel = false, int complexity = 3, string? files = null)
        {
            var named = files ?? $"\n  - src/{epic}/{id}.cs";
            _files[$"{Epoch}/{epic}/stories/{id}/story.yaml"] = WorkPlan.StoryText(id, complexity: complexity, dependsOn: Block(dependsOn), parallel: parallel, files: named);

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

    private static string S(string epic, string id) => $"{epic}/{id}";

    [Fact]
    public void G3_ADependsOnOfAnEpic_IsOneEdgeToEveryStoryOfTheNamedEpic()
    {
        var plan = new Plan().Epic("e1-core", mvp: true).Story("e1-core", "s1-a").Story("e1-core", "s2-b")
            .Epic("e2-more", "[e1-core]").Story("e2-more", "s1-c");
        var graph = plan.Graph(Epoch);
        var (a, b, c) = (S(Epic1, "s1-a"), S(Epic1, "s2-b"), S("epoch-1/e2-more", "s1-c"));

        graph.Waits(c).Should().Equal(a, b);
        graph.Ready(Merged()).Select(story => story.Node).Should().Equal(a, b);
        graph.Ready(Merged(a)).Select(story => story.Node).Should().Equal(b);
        graph.Ready(Merged(a, b)).Select(story => story.Node).Should().Equal(c);
    }

    // ---------- d3: together ----------

    /// <summary>Two parallel stories in two epics that do not wait for each other: two siblings whose files overlap are refused by the validator (parallel-overlap), so the graph's own rule is met only across epics.</summary>
    private static Plan TwoEpics(string aFiles, string bFiles) =>
        new Plan().Epic("e1-core", mvp: true).Story("e1-core", "s1-a", parallel: true, files: aFiles)
            .Epic("e2-more").Story("e2-more", "s1-b", parallel: true, files: bFiles);

    private static string A => S(Epic1, "s1-a");

    private static string B => S("epoch-1/e2-more", "s1-b");

    [Theory]
    [InlineData("src/dir", "src/dir/file.cs")]
    [InlineData("src/dir/file.cs", "src/dir")]
    [InlineData("src/Dir/File.cs", "SRC/dir/file.cs")]
    [InlineData("./src/dir/", "src/dir/file.cs")]
    public void G4_TheOverlapIsTheValidatorsOwn_AFolderAboveAFile_AndCaseDoNotHide_AnOverlap(string left, string right)
    {
        var graph = TwoEpics($"\n  - {left}", $"\n  - {right}").Graph(Epoch);

        graph.MayRunTogether(A, B).Should().BeFalse();
    }
}
