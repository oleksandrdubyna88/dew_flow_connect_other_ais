namespace CoaiMcp.Runners.Feature;

/// <summary>One file a commit changed: the name it has after, and the name before when the commit moved it.</summary>
/// <param name="IsNew">The commit made the file, and did not move it there.</param>
internal sealed record LandedFile(string Path, string From, bool IsNew = false);

/// <summary>One commit of the main line and the files it changed.</summary>
internal sealed record LandedCommit(string Commit, IReadOnlyList<LandedFile> Files);

/// <summary>What became of a feature's files.</summary>
/// <param name="Touched">Every file the feature changed, by the name it has now.</param>
/// <param name="ChangedLater">Those that other work changed after the feature.</param>
/// <param name="Reused">Names that a file of the feature had until it was moved, and that other work gave to a new file since.</param>
internal sealed record FeatureWalk(IReadOnlyList<string> Touched, IReadOnlyList<string> ChangedLater, IReadOnlyList<string> Reused);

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
                files.Add(FileAt(fields, i, field[0]));
                i += NamesOf(field[0]);
            }
        }

        return commits;
    }

    /// <summary>A move and a copy have two names, the old one first.</summary>
    private static int NamesOf(char status) => status is 'R' or 'C' ? 2 : 1;

    private static LandedFile FileAt(string[] fields, int at, char status) =>
        new(fields[at + NamesOf(status)], status == 'R' ? fields[at + 1] : string.Empty, status == 'A');

    /// <summary>Walks the commits oldest first.</summary>
    public static FeatureWalk Follow(IReadOnlyList<LandedCommit> oldestFirst, IReadOnlySet<string> feature)
    {
        var names = new Names();
        foreach (var commit in oldestFirst)
        {
            var own = feature.Contains(commit.Commit);
            foreach (var file in commit.Files)
            {
                names.Land(file, own);
            }
        }

        return new FeatureWalk(Sorted(names.Touched), Sorted(names.Later), Sorted(names.Reused));
    }

    /// <summary>The names while the history is walked.</summary>
    private sealed class Names
    {
        private readonly HashSet<string> _left = new(StringComparer.Ordinal);

        public HashSet<string> Touched { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Later { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Reused { get; } = new(StringComparer.Ordinal);

        public void Land(LandedFile file, bool own)
        {
            if (own || IsTheFeatures(file))
            {
                Follow(file);
                Touched.Add(file.Path);
                Reused.Remove(file.Path);
                _ = !own && Later.Add(file.Path);
            }
            else if (file.IsNew && _left.Contains(file.Path))
            {
                Reused.Add(file.Path);
            }
        }

        private bool IsTheFeatures(LandedFile file) => Touched.Contains(file.Path) || Touched.Contains(file.From);

        private void Follow(LandedFile file)
        {
            if (Touched.Contains(file.From))
            {
                _left.Add(file.From);
            }

            Renamed(Touched, file);
            Renamed(Later, file);
        }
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
