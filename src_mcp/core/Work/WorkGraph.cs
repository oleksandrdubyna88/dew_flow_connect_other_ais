namespace CoaiMcp.Core.Work;

/// <summary>
/// The graph of one run (epoch 3 E5 section B), pure: the stories of a scope as nodes and their edges from the validated plan (a story is the unit of work, issue #1161). It is made from a validated
/// <see cref="WorkFeature"/>, the resolved edges of <see cref="WorkDependencyRules.Check"/> (node to the nodes it depends on) and the node of a scope (an epoch, an epic or a story). It reads no file
/// and keeps no state of a run: what is merged is an argument.
/// </summary>
/// <remarks>
/// <para><b>A story waits for</b> the stories it names, and for every story of an epic or an epoch that its epic or its epoch names (G3: a <c>dependsOn</c> of an epic or an epoch is one edge to
/// every story of the named node). A story OUTSIDE the scope that a scope story waits for is not a node here: <see cref="Outside"/> names it, and the caller decides whether it is merged or the
/// scope story is blocked (G6).</para>
/// <para><b>The order of ready stories</b> (G1, G2): the longest path that remains after the story, then the higher complexity, then the id.</para>
/// </remarks>
public sealed class WorkGraph
{
    private readonly IReadOnlyList<WorkStory> _stories;
    private readonly Dictionary<string, WorkStory> _byNode;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _waits;
    private readonly IReadOnlyDictionary<string, int> _remaining;

    private WorkGraph(string scope, string refusal, IReadOnlyList<WorkStory> stories, IReadOnlyDictionary<string, IReadOnlyList<string>> waits, IReadOnlyDictionary<string, WorkStory> everyStory)
    {
        Scope = scope;
        Refusal = refusal;
        _stories = stories;
        _byNode = stories.ToDictionary(story => story.Node, StringComparer.Ordinal);
        _waits = waits;
        AllStories = everyStory;
        _remaining = LongestPathsAfter(stories, waits);
    }

    /// <summary>The scope node the graph was made for.</summary>
    public string Scope { get; }

    /// <summary>Empty when the scope names a node of the plan; else the sentence that says it does not (the graph then has no story).</summary>
    public string Refusal { get; }

    /// <summary>Whether the scope names an epoch, an epic or a story of the plan.</summary>
    public bool Found => Refusal.Length == 0;

    /// <summary>The stories of the scope, in the order of the plan.</summary>
    public IReadOnlyList<WorkStory> Stories => _stories;

    private IReadOnlyDictionary<string, WorkStory> AllStories { get; }

    /// <summary>The graph of <paramref name="scopeNode"/>, with the edges the validator resolves for <paramref name="feature"/>.</summary>
    public static WorkGraph Of(WorkFeature feature, string scopeNode) => Of(feature, WorkDependencyRules.Check(feature, []), scopeNode);

    /// <summary>The graph of <paramref name="scopeNode"/> over <paramref name="edges"/> (node to the nodes it depends on).</summary>
    public static WorkGraph Of(WorkFeature feature, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, string scopeNode)
    {
        var every = feature.AllStories.ToDictionary(story => story.Node, StringComparer.Ordinal);
        var stories = feature.AllStories.Where(story => Inside(scopeNode, story.Node)).ToList();
        var known = scopeNode.Length > 0 && (stories.Count > 0 || NamesAnItem(feature, scopeNode));
        var refusal = known ? string.Empty : $"'{scopeNode}' names no epoch, epic or story of the plan";

        return new WorkGraph(scopeNode, refusal, known ? stories : [], WaitsOfEveryStory(feature, edges, every), every);
    }

    /// <summary>Whether the graph holds the story <paramref name="node"/>.</summary>
    public bool Contains(string node) => _byNode.ContainsKey(node);

    /// <summary>The nodes of the stories that <paramref name="node"/> waits for, inside the scope or not, in the order of the plan. Empty for a node that is not here.</summary>
    public IReadOnlyList<string> Waits(string node) => _waits.GetValueOrDefault(node, []);

    /// <summary>G6: the stories <paramref name="node"/> waits for that are not stories of the scope. The caller decides, for each one, merged or blocked.</summary>
    public IReadOnlyList<string> Outside(string node) => [.. Waits(node).Where(wait => !_byNode.ContainsKey(wait))];

    /// <summary>The number of stories on the longest path that remains after <paramref name="node"/>, among the stories of the scope that wait for it (0 when none does).</summary>
    public int Remaining(string node) => _remaining.GetValueOrDefault(node);

    /// <summary>
    /// G1 and G2: the stories of the scope that are not merged and whose every edge is merged, in this order: the longest path that remains after the story, then the higher complexity, then the id.
    /// <paramref name="merged"/> holds story nodes, those of the scope and any outside story that is merged.
    /// </summary>
    public IReadOnlyList<WorkStory> Ready(IReadOnlySet<string> merged) =>
        [.. _stories
            .Where(story => !merged.Contains(story.Node) && Waits(story.Node).All(merged.Contains))
            .OrderByDescending(story => Remaining(story.Node))
            .ThenByDescending(story => story.Complexity)
            .ThenBy(story => story.Node, StringComparer.Ordinal)];

    /// <summary>
    /// G4 and G5: whether the stories <paramref name="a"/> and <paramref name="b"/> may run at the same time — only when both say <c>parallel: true</c>, no path leads from one to the other (through any
    /// story of the plan), and their files do not overlap. The overlap test is <see cref="WorkParallelRules.Overlap"/>, the validator's own; it holds for two stories of two epics. A story that says
    /// <c>parallel: false</c> runs alone.
    /// </summary>
    public bool MayRunTogether(string a, string b)
    {
        if (a == b || !AllStories.TryGetValue(a, out var left) || !AllStories.TryGetValue(b, out var right) || !left.Parallel || !right.Parallel)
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

    /// <summary>For each story of the scope, the number of stories on the longest path of the scope that waits for it. A loop (the validator refuses one) counts as no path rather than running for ever.</summary>
    private static Dictionary<string, int> LongestPathsAfter(IReadOnlyList<WorkStory> stories, IReadOnlyDictionary<string, IReadOnlyList<string>> waits)
    {
        var dependants = stories.ToDictionary(
            story => story.Node, story => stories.Where(other => waits.GetValueOrDefault(other.Node, []).Contains(story.Node)).Select(other => other.Node).ToList(), StringComparer.Ordinal);
        var known = new Dictionary<string, int>(StringComparer.Ordinal);
        stories.ToList().ForEach(story => Longest(story.Node, dependants, known, []));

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
        feature.Epochs.Any(epoch => epoch.Node == node || epoch.Epics.Any(epic => epic.Node == node));

    /// <summary>For every story of the plan, the stories it waits for: its own edges, and those of its epic and its epoch, each node of them widened to every story below it (G3).</summary>
    private static Dictionary<string, IReadOnlyList<string>> WaitsOfEveryStory(WorkFeature feature, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, IReadOnlyDictionary<string, WorkStory> every)
    {
        var order = feature.AllStories.Select((story, index) => (story.Node, index)).ToDictionary(pair => pair.Node, pair => pair.index, StringComparer.Ordinal);
        var waits = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (epoch, epic, story) in Placed(feature))
        {
            var named = new[] { epoch.Node, epic.Node, story.Node }.SelectMany(owner => edges.GetValueOrDefault(owner, []));
            waits[story.Node] = [.. named
                .SelectMany(target => every.Keys.Where(node => Inside(target, node)))
                .Where(node => node != story.Node)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(node => order[node])];
        }

        return waits;
    }

    private static IEnumerable<(WorkEpoch Epoch, WorkEpic Epic, WorkStory Story)> Placed(WorkFeature feature) =>
        from epoch in feature.Epochs
        from epic in epoch.Epics
        from story in epic.Stories
        select (epoch, epic, story);
}
