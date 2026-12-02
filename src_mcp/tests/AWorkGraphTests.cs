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
    private const string Epic2 = "epoch-1/e2-next";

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

    // ---------- d1: the nodes, and purity ----------

    [Fact]
    public void ANode_IsATaskOfTheScope_AndTheScopeCanBeAnEpochAnEpicAStoryOrATask()
    {
        var plan = new Plan().Epic("e1-core", mvp: true).Epic("e2-next")
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a").Task("e1-core", "s1-first", "t2-b")
            .Story("e1-core", "s2-second").Task("e1-core", "s2-second", "t1-c")
            .Story("e2-next", "s1-other").Task("e2-next", "s1-other", "t1-d");

        plan.Graph(Epoch).Tasks.Select(task => task.Node).Should().Equal(T("t1-a"), T("t2-b"), N(Epic1, "s2-second", "t1-c"), N(Epic2, "s1-other", "t1-d"));
        plan.Graph(Epic1).Tasks.Should().HaveCount(3);
        plan.Graph(Epic2).Tasks.Should().HaveCount(1);
        plan.Graph($"{Epic1}/s1-first").Tasks.Select(task => task.Folder).Should().Equal("t1-a", "t2-b");
        plan.Graph(T("t2-b")).Tasks.Should().ContainSingle().Which.Folder.Should().Be("t2-b");
        plan.Graph(Epic1).Found.Should().BeTrue();
    }

    [Fact]
    public void AScopeThatNamesNothing_IsRefused_ByName_AndHasNoNode()
    {
        var plan = OneStory(("t1-a", "[]", 3));

        foreach (var scope in new[] { "epoch-9", "epoch-1/e9-none", "", Epic1[..^1], "epoch-1/e1-core/s1-first/t9" })
        {
            var graph = plan.Graph(scope);

            graph.Found.Should().BeFalse($"'{scope}' is no node of the plan");
            graph.Refusal.Should().Contain($"'{scope}'").And.Contain("names no");
            graph.Tasks.Should().BeEmpty();
            graph.Ready(Merged()).Should().BeEmpty();
        }
    }

    [Fact]
    public void AScopeIsAFolderNotAPrefix_SoEpoch1IsNotEpoch10()
    {
        var plan = OneStory(("t1-a", "[]", 3));

        plan.Graph("epoch-").Found.Should().BeFalse();
        plan.Graph("epoch-1/e1").Found.Should().BeFalse();
    }

    [Fact]
    public void TheGraph_IsAPureFunctionOfItsInputs_TwoMakesAgree()
    {
        var plan = OneStory(("t1-a", "[]", 3), ("t2-b", "[t1-a]", 3), ("t3-c", "[t1-a]", 4));
        var (feature, edges) = plan.Load();

        var first = WorkGraph.Of(feature, edges, Epic1);
        var second = WorkGraph.Of(feature, Epic1);

        first.Tasks.Select(task => task.Node).Should().Equal(second.Tasks.Select(task => task.Node));
        first.Ready(Merged(T("t1-a"))).Select(task => task.Node).Should().Equal(second.Ready(Merged(T("t1-a"))).Select(task => task.Node));
        first.Ready(Merged(T("t1-a"))).Should().NotBeEmpty();
    }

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

    [Fact]
    public void G3_ADependsOnOfAnEpic_IsOneEdgeToEveryTaskOfTheNamedEpic()
    {
        var plan = new Plan().Epic("e1-core", mvp: true).Epic("e2-next", "[e1-core]")
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a")
            .Story("e1-core", "s2-second").Task("e1-core", "s2-second", "t1-b")
            .Story("e2-next", "s1-other").Task("e2-next", "s1-other", "t1-c").Task("e2-next", "s1-other", "t2-d");
        var graph = plan.Graph(Epoch);
        var c = N(Epic2, "s1-other", "t1-c");
        var d = N(Epic2, "s1-other", "t2-d");
        var b = N(Epic1, "s2-second", "t1-b");

        graph.Waits(c).Should().Equal(T("t1-a"), b);
        graph.Waits(d).Should().Equal(T("t1-a"), b);
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Node).Should().Equal(b);
        graph.Ready(Merged(T("t1-a"), b)).Select(task => task.Node).Should().Equal(c, d);
    }

    [Fact]
    public void ATaskNamedDirectly_IsOneEdge_AndAMergedTaskIsNeverReady()
    {
        var graph = OneStory(("t1-a", "[]", 3), ("t2-b", "[t1-a]", 3)).Graph(Epic1);

        graph.Waits(T("t2-b")).Should().Equal(T("t1-a"));
        graph.Waits(T("t1-a")).Should().BeEmpty();
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Node).Should().Equal(T("t2-b"));
        graph.Ready(Merged(T("t1-a"), T("t2-b"))).Should().BeEmpty("every task is merged");
    }

    // ---------- d2: the order ----------

    [Fact]
    public void G1_AChain_ReleasesOneTaskAtATime_InTheOrderOfTheChain()
    {
        var graph = OneStory(("t1-a", "[]", 3), ("t2-b", "[t1-a]", 3), ("t3-c", "[t2-b]", 3)).Graph(Epic1);

        graph.Ready(Merged()).Select(task => task.Folder).Should().Equal("t1-a");
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Folder).Should().Equal("t2-b");
        graph.Ready(Merged(T("t1-a"), T("t2-b"))).Select(task => task.Folder).Should().Equal("t3-c");
        graph.Ready(Merged(T("t2-b"))).Select(task => task.Folder).Should().Equal("t1-a", "t3-c");
        graph.Remaining(T("t1-a")).Should().Be(2);
        graph.Remaining(T("t2-b")).Should().Be(1);
        graph.Remaining(T("t3-c")).Should().Be(0);
    }

    [Fact]
    public void G2_ADiamond_IsOrderedByTheLongestPathThatRemains_ThenByComplexity_ThenById()
    {
        // a -> (b, c, e) -> d. b, c and e each leave one task after them, so the path ties; complexity breaks it (c = e = 5 over b = 2), and the id breaks the last tie (c before e).
        var graph = OneStory(("t1-a", "[]", 3), ("t2-b", "[t1-a]", 2), ("t3-c", "[t1-a]", 5), ("t4-d", "[t2-b, t3-c, t5-e]", 3), ("t5-e", "[t1-a]", 5)).Graph(Epic1);

        graph.Ready(Merged()).Select(task => task.Folder).Should().Equal("t1-a");
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Folder).Should().Equal("t3-c", "t5-e", "t2-b");
        graph.Ready(Merged(T("t1-a"), T("t3-c"), T("t5-e"))).Select(task => task.Folder).Should().Equal("t2-b");
        graph.Ready(Merged(T("t1-a"), T("t2-b"), T("t3-c"), T("t5-e"))).Select(task => task.Folder).Should().Equal("t4-d");
    }

    [Fact]
    public void G2_TheLongestPath_BeatsComplexity()
    {
        // p opens a path of two tasks (q, r); s opens none, and is far heavier.
        var graph = OneStory(("t1-p", "[]", 1), ("t2-q", "[t1-p]", 1), ("t3-r", "[t2-q]", 1), ("t4-s", "[]", 9)).Graph(Epic1);

        graph.Ready(Merged()).Select(task => task.Folder).Should().Equal("t1-p", "t4-s");
    }

    [Fact]
    public void G2_ThePathIsMeasuredInsideTheScopeOnly()
    {
        var plan = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a", complexity: 1).Task("e1-core", "s1-first", "t2-b", complexity: 1)
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-c").Task("e1-core", "s2-second", "t2-d", "[t1-c]");

        plan.Graph(Epic1).Remaining(T("t1-a")).Should().Be(2, "a, then c, then d");
        plan.Graph($"{Epic1}/s1-first").Remaining(T("t1-a")).Should().Be(0, "the story alone has no task after a");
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

    [Fact]
    public void G4_TwoParallelTasksOfTwoStories_WithDifferentFiles_MayRunTogether()
    {
        var graph = TwoStories().Graph(Epic1);

        graph.MayRunTogether(A, B).Should().BeTrue();
        graph.MayRunTogether(B, A).Should().BeTrue("the rule is symmetric");
    }

    [Fact]
    public void G4_TwoParallelTasksOfTwoStories_WithASharedFile_NeverRunTogether()
    {
        TwoStories(aFiles: "\n  - src/x.cs", bFiles: "\n  - src/x.cs").Graph(Epic1).MayRunTogether(A, B).Should().BeFalse();
    }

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

    [Fact]
    public void G4_AFolderNameThatOnlyStartsTheSameWay_IsNotAnOverlap()
    {
        TwoStories(aFiles: "\n  - src/dir", bFiles: "\n  - src/directory/file.cs").Graph(Epic1).MayRunTogether(A, B).Should().BeTrue();
    }

    [Fact]
    public void G4_ThereIsNoWay_WhenOneWaitsForTheOther_DirectlyThroughAStoryOrThroughATaskBetween()
    {
        TwoStories(secondStoryDependsOn: "[s1-first]").Graph(Epic1).MayRunTogether(A, B).Should().BeFalse("the story of b waits for the story of a");

        var chain = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a", parallel: true, files: "\n  - src/a.cs")
            .Story("e1-core", "s2-second").Task("e1-core", "s2-second", "t1-m", "[]", parallel: false)
            .Story("e1-core", "s3-third").Task("e1-core", "s3-third", "t1-z", parallel: true, files: "\n  - src/z.cs");
        chain.Graph(Epic1).MayRunTogether(A, N(Epic1, "s3-third", "t1-z")).Should().BeTrue("no path, no shared file");

        var through = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a", parallel: true, files: "\n  - src/a.cs")
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-m", parallel: false)
            .Story("e1-core", "s3-third", "[s2-second]").Task("e1-core", "s3-third", "t1-z", parallel: true, files: "\n  - src/z.cs");
        through.Graph(Epic1).MayRunTogether(A, N(Epic1, "s3-third", "t1-z")).Should().BeFalse("a path through a task between");
    }

    [Fact]
    public void G4_ThePathIsFoundThroughATaskOutsideTheScopeToo()
    {
        var plan = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a", parallel: true, files: "\n  - src/a.cs")
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-m", parallel: false)
            .Story("e1-core", "s3-third", "[s2-second]").Task("e1-core", "s3-third", "t1-z", parallel: true, files: "\n  - src/z.cs");
        var (feature, edges) = plan.Load();
        var graph = WorkGraph.Of(feature, edges, $"{Epic1}/s3-third");

        graph.Contains(A).Should().BeFalse("a is outside this scope");
        graph.MayRunTogether(A, N(Epic1, "s3-third", "t1-z")).Should().BeFalse();
    }

    [Fact]
    public void G5_ATaskThatSaysParallelFalse_RunsAlone()
    {
        TwoStories(aParallel: false).Graph(Epic1).MayRunTogether(A, B).Should().BeFalse();
        TwoStories(bParallel: false).Graph(Epic1).MayRunTogether(A, B).Should().BeFalse();
        TwoStories(aParallel: false, bParallel: false).Graph(Epic1).MayRunTogether(A, B).Should().BeFalse();
    }

    [Fact]
    public void ATaskIsNeverTogetherWithItself_AndANodeThatIsNotInThePlanIsNeverTogetherWithAnything()
    {
        var graph = TwoStories().Graph(Epic1);

        graph.MayRunTogether(A, A).Should().BeFalse();
        graph.MayRunTogether(A, "epoch-1/e1-core/s9-none/t1-x").Should().BeFalse();
        graph.MayRunTogether("epoch-1/e1-core/s9-none/t1-x", B).Should().BeFalse();
    }

    [Fact]
    public void ATaskWhoseFilesCannotBeDecided_NeverRunsTogether_AGlobIsNotAnOverlapProof()
    {
        // The validator refuses a parallel task with no files or a glob; a graph made over a plan that was not validated still answers false rather than guessing.
        var plan = TwoStories(aFiles: "\n  - src/a.cs");
        var (feature, edges) = plan.Load();
        var loose = feature with { Epochs = [.. feature.Epochs.Select(epoch => epoch with { Epics = [.. epoch.Epics.Select(epic => epic with { Stories = [.. epic.Stories.Select(story => story with { Tasks = [.. story.Tasks.Select(task => task.Folder == "t1-a" ? task with { Files = ["src/*.cs"] } : task)] })] })] })] };

        WorkGraph.Of(loose, edges, Epic1).MayRunTogether(A, B).Should().BeFalse();
    }

    [Fact]
    public void G4_TheOverlapTest_IsTheFunctionOfWorkParallelRules_CalledNotCopied()
    {
        var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "core", "Work", "WorkGraph.cs"));
        var rules = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "core", "Work", "WorkParallelRules.cs"));

        source.Should().Contain("WorkParallelRules.Overlap(").And.Contain("WorkParallelRules.Reaches(");
        source.Should().NotContain("StartsWith(left", "no second reading of 'one path above the other'").And.NotContain("ToLowerInvariant");
        // The companion: the scan matches something — the function is there, internal, and the validator calls it too.
        rules.Should().Contain("internal static string? Overlap(");
        rules.Should().Contain("Overlap(a.Files, b.Files)");
    }

    // ---------- d4: outside the scope, and the plan of v2 ----------

    [Fact]
    public void G6_AScopeTaskThatWaitsForATaskOutsideTheScope_IsAnsweredWithTheNodeOfTheOutsideTask()
    {
        var plan = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a").Task("e1-core", "s1-first", "t2-x")
            .Story("e1-core", "s2-second").Task("e1-core", "s2-second", "t1-b", "[]").Task("e1-core", "s2-second", "t2-c", "[t1-b]");
        var withOutside = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a")
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-b").Task("e1-core", "s2-second", "t2-c", "[t1-b]");
        var graph = withOutside.Graph($"{Epic1}/s2-second");
        var b = N(Epic1, "s2-second", "t1-b");

        graph.Contains(T("t1-a")).Should().BeFalse();
        graph.Outside(b).Should().Equal(T("t1-a"));
        graph.Outside(N(Epic1, "s2-second", "t2-c")).Should().Equal([T("t1-a")], "c waits for b, which is inside, and — as its story waits for the story of a — for a too");
        graph.Ready(Merged()).Should().BeEmpty("the outside task is not merged, so the scope task is not ready; the caller decides blocked");
        graph.Ready(Merged(T("t1-a"))).Select(task => task.Node).Should().Equal(b);
        plan.Graph($"{Epic1}/s2-second").Outside(b).Should().BeEmpty();
    }

    [Fact]
    public void G6_ADependsOnOfAStoryOutsideTheScope_NamesEveryTaskOfThatStory()
    {
        var plan = new Plan().Epic("e1-core", mvp: true)
            .Story("e1-core", "s1-first").Task("e1-core", "s1-first", "t1-a").Task("e1-core", "s1-first", "t2-x")
            .Story("e1-core", "s2-second", "[s1-first]").Task("e1-core", "s2-second", "t1-b");

        plan.Graph($"{Epic1}/s2-second").Outside(N(Epic1, "s2-second", "t1-b")).Should().Equal(T("t1-a"), T("t2-x"));
    }

    [Fact]
    public void G7_ThePlanOfV2AtHead_GivesAGraphWithNoCycle_AndOneNodeForEachTaskOfTheEpoch3Scope()
    {
        var folder = new DiskWorkFolder(Path.Combine(RepoPaths.Root(), "v2"));
        var errors = new List<WorkError>();
        var feature = new WorkPlanLoader(folder, new StrictYamlReader(), errors).Load()!;
        var edges = WorkDependencyRules.Check(feature, errors);

        errors.Where(error => error.Code == WorkErrorCodes.DependencyCycle).Should().BeEmpty("the plan has no cycle");
        var graph = WorkGraph.Of(feature, edges, "epoch-3");
        var expected = feature.AllTasks.Where(task => task.Node.StartsWith("epoch-3/", StringComparison.Ordinal)).Select(task => task.Node).ToList();

        graph.Found.Should().BeTrue();
        expected.Should().NotBeEmpty();
        graph.Tasks.Select(task => task.Node).Should().BeEquivalentTo(expected, options => options.WithoutStrictOrdering());
        graph.Tasks.Select(task => task.Node).Should().OnlyHaveUniqueItems("one node for each task");
        graph.Tasks.Select(task => task.Node).Should().Contain(node => node.StartsWith("epoch-3/e5-work-scheduler/", StringComparison.Ordinal));
    }

    [Fact]
    public void G7_ThePlanOfV2_CanBeDrainedToTheEnd_ByReadyAlone()
    {
        var folder = new DiskWorkFolder(Path.Combine(RepoPaths.Root(), "v2"));
        var errors = new List<WorkError>();
        var feature = new WorkPlanLoader(folder, new StrictYamlReader(), errors).Load()!;
        var graph = WorkGraph.Of(feature, WorkDependencyRules.Check(feature, errors), "epoch-3");
        var merged = graph.Tasks.SelectMany(task => graph.Outside(task.Node)).ToHashSet(StringComparer.Ordinal);

        var rounds = 0;
        while (graph.Ready(merged) is { Count: > 0 } ready && rounds++ < 10_000)
        {
            ready.ToList().ForEach(task => merged.Add(task.Node));
        }

        graph.Tasks.Should().OnlyContain(task => merged.Contains(task.Node), "a graph with no cycle drains: every task becomes ready once its edges are merged");
        rounds.Should().BeGreaterThan(1);
    }
}
