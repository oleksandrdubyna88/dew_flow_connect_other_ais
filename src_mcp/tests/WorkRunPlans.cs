using CoaiMcp.Core.Work;
using CoaiMcp.Work;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// A small work plan for the tests of a run (epoch 3 E5 s5): epics, stories and tasks written as the files of the work method, checked by the real validator, and read by the real loader. <see cref="Files"/> are the files with
/// the path they have below the feature folder, so a test that needs a repository commits them under a folder of its own.
/// </summary>
internal sealed class WorkRunPlan
{
    internal const string Epoch = "epoch-1";
    internal const string Epic = "e1-core";
    internal const string Story = "s1-first";

    private readonly Dictionary<string, string> _files = new();
    private readonly List<string> _epics = [];

    internal WorkRunPlan WithEpic(string name, string dependsOn = "[]", bool mvp = false)
    {
        _epics.Add(name);
        _files[$"{Epoch}/{name}/epic.yaml"] = $"id: {name}\ntitle: {name}\nmvp: {(mvp ? "true" : "false")}\ndependsOn: {Block(dependsOn)}\n";

        return this;
    }

    internal WorkRunPlan WithStory(string epic, string name, string dependsOn = "[]")
    {
        _files[$"{Epoch}/{epic}/stories/{name}/story.yaml"] = $"id: {name}\ntitle: {name}\ndependsOn: {Block(dependsOn)}\n";

        return this;
    }

    internal WorkRunPlan WithTask(string epic, string story, string id, string dependsOn = "[]", bool parallel = false, int complexity = 3, string? files = null)
    {
        var named = files ?? $"\n  - src/{epic}/{story}/{id}.cs";
        _files[$"{Epoch}/{epic}/stories/{story}/tasks/{id}/task.yaml"] = WorkPlan.Task(id, complexity: complexity, dependsOn: Block(dependsOn), parallel: parallel, files: named);

        return this;
    }

    /// <summary>The node of a task of the default epic and story.</summary>
    internal static string Node(string id, string story = Story, string epic = Epic) => $"{Epoch}/{epic}/{story}/{id}";

    /// <summary>One epic and one story, and the tasks given as (id, dependsOn, parallel, complexity); the files of a task are its own, so no two tasks share one.</summary>
    internal static WorkRunPlan OneStory(params (string Id, string DependsOn, bool Parallel, int Complexity)[] tasks)
    {
        var plan = new WorkRunPlan().WithEpic(Epic, mvp: true).WithStory(Epic, Story);
        foreach (var (id, dependsOn, parallel, complexity) in tasks)
        {
            plan.WithTask(Epic, Story, id, dependsOn, parallel, complexity);
        }

        return plan;
    }

    /// <summary>Every file of the plan, by the path below the feature folder.</summary>
    internal IReadOnlyDictionary<string, string> Files() => new Dictionary<string, string>(_files)
    {
        ["feature.yaml"] = "id: demo\ntitle: \"Demo plan\"\nepochs:\n  - epoch-1\n" + Declared.YamlLines,
        [$"{Epoch}/epoch.yaml"] = $"id: epoch-1\ntitle: Foundation\ndependsOn: []\nepics:\n{string.Concat(_epics.Select(epic => $"  - {epic}\n"))}",
    };

    /// <summary>The graph of <paramref name="scope"/>, after the validator found the plan valid.</summary>
    internal WorkGraph Graph(string scope)
    {
        var files = Files();
        var report = WorkPlan.Validate(files);
        report.Errors.Should().BeEmpty("the fixture is a valid plan: " + string.Join("; ", report.Errors.Select(error => $"{error.Code} {error.Node}: {error.Message}")));
        var errors = new List<WorkError>();
        var feature = new WorkPlanLoader(new InMemoryWorkFolder(files), new StrictYamlReader(), errors).Load()!;
        var edges = WorkDependencyRules.Check(feature, errors);
        errors.Should().BeEmpty();

        return WorkGraph.Of(feature, edges, scope);
    }

    private static string Block(string flow) =>
        flow.Trim('[', ']', ' ').Length == 0 ? "[]" : string.Concat(flow.Trim('[', ']', ' ').Split(',', StringSplitOptions.TrimEntries).Select(item => $"\n  - {item}"));
}

/// <summary>A clock a test moves by hand (epoch 3 E5 s5): the time of a claim, of a job's silence and of a run's wall clock. Timers are the system's.</summary>
internal sealed class WorkClock(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

    public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
}
