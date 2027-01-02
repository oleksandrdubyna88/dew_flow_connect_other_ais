namespace CoaiMcp.Runners.Feature;

/// <summary>One file a commit changed: the name it has after, and the name before when the commit moved it.</summary>
internal sealed record LandedFile(string Path, string From);

/// <summary>One commit of the main line and the files it changed.</summary>
internal sealed record LandedCommit(string Commit, IReadOnlyList<LandedFile> Files);

/// <summary>
/// Follows a feature's files along the main line: which ones other work changed after the feature did, under the names they have now. Pure.
/// </summary>
internal static class FeatureFiles
{
    private const char Opens = '\u0001';

    /// <summary>Reads <c>git log --name-status -z --format=%x01%H</c>: after a commit's id, a status and its one or two names.</summary>
    public static IReadOnlyList<LandedCommit> Parse(string log)
    {
        var (commits, fields) = (new List<LandedCommit>(), log.Split('\0'));
        var files = new List<LandedFile>();
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i].Trim('\n');
            if (field.StartsWith(Opens))
            {
                files = [];
                commits.Add(new LandedCommit(field[1..], files));
            }
            else if (field.Length > 0)
            {
                var two = field[0] is 'R' or 'C';
                files.Add(new LandedFile(fields[two ? i + 2 : i + 1], field[0] == 'R' ? fields[i + 1] : string.Empty));
                i += two ? 2 : 1;
            }
        }

        return commits;
    }

    /// <summary>Walks the commits oldest first.</summary>
    public static (IReadOnlyList<string> Touched, IReadOnlyList<string> ChangedLater) Follow(IReadOnlyList<LandedCommit> oldestFirst, IReadOnlySet<string> feature)
    {
        var (touched, later) = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
        foreach (var commit in oldestFirst)
        {
            var own = feature.Contains(commit.Commit);
            foreach (var file in commit.Files.Where(f => own || touched.Contains(f.Path) || touched.Contains(f.From)))
            {
                Renamed(touched, file);
                Renamed(later, file);
                touched.Add(file.Path);
                _ = !own && later.Add(file.Path);
            }
        }

        return (Sorted(touched), Sorted(later));
    }

    private static void Renamed(HashSet<string> names, LandedFile file)
    {
        if (file.From.Length > 0 && names.Remove(file.From))
        {
            names.Add(file.Path);
        }
    }

    private static List<string> Sorted(IEnumerable<string> names) => [.. names.Order(StringComparer.Ordinal)];
}
