namespace CoaiMcp.Core.Work;

/// <summary>
/// The graph of one run (epoch 3 E5 section B), pure: the tasks of a scope as nodes and their edges from the validated plan. It is made from a validated <see cref="WorkFeature"/>, the resolved edges of
/// <see cref="WorkDependencyRules.Check"/> (node to the nodes it depends on) and the node of a scope (an epoch, an epic, a story or a task). It reads no file and keeps no state of a run: what is merged is an argument.
/// </summary>
/// <remarks>
/// <para><b>A task waits for</b> the tasks it names, and for every task of a story or an epic that its own story, its epic or its epoch names (G3: a <c>dependsOn</c> of a story or an epic is one edge to every task of the named node).
/// A task OUTSIDE the scope that a scope task waits for is not a node here: <see cref="Outside"/> names it, and the caller decides whether it is merged or the scope task is blocked (G6).</para>
/// <para><b>The order of ready tasks</b> (G1, G2): the longest path that remains after the task, then the higher complexity, then the id.</para>
/// </remarks>
public sealed class WorkGraph
{
    private readonly IReadOnlyList<WorkTask> _tasks;
    private readonly Dictionary<string, WorkTask> _byNode;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _waits;
    private readonly IReadOnlyDictionary<string, int> _remaining;

    private WorkGraph(string scope, string refusal, IReadOnlyList<WorkTask> tasks, IReadOnlyDictionary<string, IReadOnlyList<string>> waits, IReadOnlyDictionary<string, WorkTask> everyTask)
    {
        Scope = scope;
        Refusal = refusal;
        _tasks = tasks;
        _byNode = tasks.ToDictionary(task => task.Node, StringComparer.Ordinal);
        _waits = waits;
        AllTasks = everyTask;
        _remaining = LongestPathsAfter(tasks, waits);
    }

    /// <summary>The scope node the graph was made for.</summary>
    public string Scope { get; }

    /// <summary>Empty when the scope names a node of the plan; else the sentence that says it does not (the graph then has no task).</summary>
    public string Refusal { get; }

    /// <summary>Whether the scope names an epoch, an epic, a story or a task of the plan.</summary>
    public bool Found => Refusal.Length == 0;

    /// <summary>The tasks of the scope, in the order of the plan.</summary>
    public IReadOnlyList<WorkTask> Tasks => _tasks;

    private IReadOnlyDictionary<string, WorkTask> AllTasks { get; }

    /// <summary>The graph of <paramref name="scopeNode"/>, with the edges the validator resolves for <paramref name="feature"/>.</summary>
    public static WorkGraph Of(WorkFeature feature, string scopeNode) => Of(feature, WorkDependencyRules.Check(feature, []), scopeNode);

    /// <summary>The graph of <paramref name="scopeNode"/> over <paramref name="edges"/> (node to the nodes it depends on).</summary>
    public static WorkGraph Of(WorkFeature feature, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, string scopeNode)
    {
        var every = feature.AllTasks.ToDictionary(task => task.Node, StringComparer.Ordinal);
        var tasks = feature.AllTasks.Where(task => Inside(scopeNode, task.Node)).ToList();
        var known = scopeNode.Length > 0 && (tasks.Count > 0 || NamesAnItem(feature, scopeNode));
        var refusal = known ? string.Empty : $"'{scopeNode}' names no epoch, epic, story or task of the plan";

        return new WorkGraph(scopeNode, refusal, known ? tasks : [], WaitsOfEveryTask(feature, edges, every), every);
    }

    /// <summary>Whether the graph holds the task <paramref name="node"/>.</summary>
    public bool Contains(string node) => _byNode.ContainsKey(node);

    /// <summary>The nodes of the tasks that <paramref name="node"/> waits for, inside the scope or not, in the order of the plan. Empty for a node that is not here.</summary>
    public IReadOnlyList<string> Waits(string node) => _waits.GetValueOrDefault(node, []);

    /// <summary>G6: the tasks <paramref name="node"/> waits for that are not tasks of the scope. The caller decides, for each one, merged or blocked.</summary>
    public IReadOnlyList<string> Outside(string node) => [.. Waits(node).Where(wait => !_byNode.ContainsKey(wait))];

    /// <summary>The number of tasks on the longest path that remains after <paramref name="node"/>, among the tasks of the scope that wait for it (0 when none does).</summary>
    public int Remaining(string node) => _remaining.GetValueOrDefault(node);

    /// <summary>
    /// G1 and G2: the tasks of the scope that are not merged and whose every edge is merged, in this order: the longest path that remains after the task, then the higher complexity, then the id.
    /// <paramref name="merged"/> holds task nodes, those of the scope and any outside task that is merged.
    /// </summary>
    public IReadOnlyList<WorkTask> Ready(IReadOnlySet<string> merged) =>
        [.. _tasks
            .Where(task => !merged.Contains(task.Node) && Waits(task.Node).All(merged.Contains))
            .OrderByDescending(task => Remaining(task.Node))
            .ThenByDescending(task => task.Complexity)
            .ThenBy(task => task.Node, StringComparer.Ordinal)];

    /// <summary>
    /// G4 and G5: whether the tasks <paramref name="a"/> and <paramref name="b"/> may run at the same time — only when both say <c>parallel: true</c>, no path leads from one to the other (through any task of the plan), and their files do not
    /// overlap. The overlap test is <see cref="WorkParallelRules.Overlap"/>, the validator's own; it holds for two tasks of two stories. A task that says <c>parallel: false</c> runs alone.
    /// </summary>
    public bool MayRunTogether(string a, string b)
    {
        if (a == b || !AllTasks.TryGetValue(a, out var left) || !AllTasks.TryGetValue(b, out var right) || !left.Parallel || !right.Parallel)
        {
            return false;
        }

        return WorkParallelRules.Undecidable(left).Length == 0
            && WorkParallelRules.Undecidable(right).Length == 0
            && !WorkParallelRules.Reaches(a, b, _waits)
            && !WorkParallelRules.Reaches(b, a, _waits)
            && WorkParallelRules.Overlap(left.Files, right.Files) is null;
    }

    // ---------- the edges ----------

    /// <summary>For each task of the scope, the number of tasks on the longest path of the scope that waits for it. A loop (the validator refuses one) counts as no path rather than running for ever.</summary>
    private static Dictionary<string, int> LongestPathsAfter(IReadOnlyList<WorkTask> tasks, IReadOnlyDictionary<string, IReadOnlyList<string>> waits)
    {
        var dependants = tasks.ToDictionary(task => task.Node, task => tasks.Where(other => waits.GetValueOrDefault(other.Node, []).Contains(task.Node)).Select(other => other.Node).ToList(), StringComparer.Ordinal);
        var known = new Dictionary<string, int>(StringComparer.Ordinal);
        tasks.ToList().ForEach(task => Longest(task.Node, dependants, known, []));

        return known;
    }

    private static int Longest(string node, Dictionary<string, List<string>> dependants, Dictionary<string, int> known, HashSet<string> path)
    {
        if (known.TryGetValue(node, out var done))
        {
            return done;
        }

        if (!path.Add(node))
        {
            return 0;
        }

        var longest = dependants[node].Select(next => 1 + Longest(next, dependants, known, path)).DefaultIfEmpty(0).Max();
        path.Remove(node);
        known[node] = longest;

        return longest;
    }

    private static bool Inside(string scope, string node) =>
        scope.Length > 0 && (node == scope || node.StartsWith(scope + "/", StringComparison.Ordinal));

    private static bool NamesAnItem(WorkFeature feature, string node) =>
        feature.Epochs.Any(epoch => epoch.Node == node || epoch.Epics.Any(epic => epic.Node == node || epic.Stories.Any(story => story.Node == node)));

    /// <summary>For every task of the plan, the tasks it waits for: its own edges, and those of its story, its epic and its epoch, each node of them widened to every task below it (G3).</summary>
    private static Dictionary<string, IReadOnlyList<string>> WaitsOfEveryTask(WorkFeature feature, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, IReadOnlyDictionary<string, WorkTask> every)
    {
        var order = feature.AllTasks.Select((task, index) => (task.Node, index)).ToDictionary(pair => pair.Node, pair => pair.index, StringComparer.Ordinal);
        var waits = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (epoch, epic, story, task) in Placed(feature))
        {
            var named = new[] { epoch.Node, epic.Node, story.Node, task.Node }.SelectMany(owner => edges.GetValueOrDefault(owner, []));
            waits[task.Node] = [.. named
                .SelectMany(target => every.Keys.Where(node => Inside(target, node)))
                .Where(node => node != task.Node)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(node => order[node])];
        }

        return waits;
    }

    private static IEnumerable<(WorkEpoch Epoch, WorkEpic Epic, WorkStory Story, WorkTask Task)> Placed(WorkFeature feature) =>
        from epoch in feature.Epochs
        from epic in epoch.Epics
        from story in epic.Stories
        from task in story.Tasks
        select (epoch, epic, story, task);
}
