namespace CoaiMcp.Core.Work;

/// <summary>
/// Two stories of one epic may run at the same time only when nothing makes one wait for the other and they touch different files. For every pair of <c>parallel: true</c>
/// sibling stories: no dependency path between them (<c>parallel-dependent</c>) and no overlapping <c>files</c> (<c>parallel-overlap</c>: equal, or one a path prefix of the other,
/// case-insensitive). A parallel story must name its files and may not use a glob (<c>parallel-files</c>), because an overlap cannot be decided for a pattern.
/// </summary>
internal static class WorkParallelRules
{
    private static readonly char[] GlobCharacters = ['*', '?', '[', ']', '{', '}'];

    internal static void Check(WorkFeature feature, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, List<WorkError> errors)
    {
        foreach (var epic in feature.AllEpics)
        {
            var parallel = epic.Stories.Where(story => story.Loaded && story.Parallel).ToList();
            var decidable = parallel.Where(story => FilesAreDecidable(story, errors)).ToList();
            for (var i = 0; i < decidable.Count; i++)
            {
                for (var j = i + 1; j < decidable.Count; j++)
                {
                    Pair(decidable[i], decidable[j], edges, errors);
                }
            }
        }
    }

    private static bool FilesAreDecidable(WorkStory story, List<WorkError> errors)
    {
        if (Undecidable(story) is not { Length: > 0 } reason)
        {
            return true;
        }

        errors.Add(new WorkError(WorkErrorCodes.ParallelFiles, story.Path, story.Node, reason));

        return false;
    }

    /// <summary>Why no overlap can be ruled out for this story, or empty when its files are named: the one reading of "decidable", for the validator and for <see cref="WorkGraph"/>.</summary>
    internal static string Undecidable(WorkStory story)
    {
        if (story.Files.Count == 0)
        {
            return "a parallel story must list its files; without them no overlap can be ruled out";
        }

        return story.Files.FirstOrDefault(file => file.IndexOfAny(GlobCharacters) >= 0) is { } glob
            ? $"the files entry '{glob}' is a glob; a parallel story must name files or folders"
            : string.Empty;
    }

    private static void Pair(WorkStory a, WorkStory b, IReadOnlyDictionary<string, IReadOnlyList<string>> edges, List<WorkError> errors)
    {
        if (Reaches(a.Node, b.Node, edges) || Reaches(b.Node, a.Node, edges))
        {
            errors.Add(new WorkError(WorkErrorCodes.ParallelDependent, b.Path, b.Node, $"'{a.Folder}' and '{b.Folder}' are both parallel but one waits for the other, directly or through other stories"));
        }

        if (Overlap(a.Files, b.Files) is { } shared)
        {
            errors.Add(new WorkError(WorkErrorCodes.ParallelOverlap, b.Path, b.Node, $"'{a.Folder}' and '{b.Folder}' are both parallel but their files overlap: {shared}"));
        }
    }

    /// <summary>Whether a path of <paramref name="edges"/> (node to the nodes it waits for) leads from <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal static bool Reaches(string from, string to, IReadOnlyDictionary<string, IReadOnlyList<string>> edges)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { from };
        var queue = new Queue<string>([from]);
        while (queue.Count > 0)
        {
            foreach (var next in edges.GetValueOrDefault(queue.Dequeue(), []))
            {
                if (next == to)
                {
                    return true;
                }

                if (seen.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    /// <summary>The first pair of entries, one of each list, that are equal or one a folder above the other (case-insensitive); null when the lists do not overlap. The validator and <see cref="WorkGraph.MayRunTogether"/> ask it.</summary>
    internal static string? Overlap(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        foreach (var left in a)
        {
            var right = b.FirstOrDefault(candidate => Contains(left, candidate) || Contains(candidate, left));
            if (right is not null)
            {
                return $"'{left}' and '{right}'";
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="outer"/> is <paramref name="inner"/> or a folder above it, compared whole path part by whole path part and without regard to case.</summary>
    private static bool Contains(string outer, string inner)
    {
        var a = Normal(outer);
        var b = Normal(inner);

        return a.Length > 0 && (b == a || b.StartsWith(a + "/", StringComparison.Ordinal));
    }

    private static string Normal(string path)
    {
        var text = path.Trim().Replace('\\', '/').ToLowerInvariant();
        while (text.StartsWith("./", StringComparison.Ordinal))
        {
            text = text[2..];
        }

        return text.TrimEnd('/');
    }
}
