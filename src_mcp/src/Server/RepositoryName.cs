namespace CoaiMcp.Server;

/// <summary>
/// The name of the repository of a checkout, for the lists a person reads: the folder of a worktree does not say which repository it is. The last part of the address of
/// <c>origin</c>, else the folder of the main checkout, else the folder itself. Never the owner and never an address. Read from the files git keeps: no git is started.
/// </summary>
internal static class RepositoryName
{
    private const long MostConfigBytes = 1024 * 1024;

    public static string Of(string repoPath)
    {
        var common = GitFolders.CommonDir(repoPath);
        var named = new[] { LastPart(PathOf(OriginOf(common))), MainFolderOf(common), LastPart(repoPath) }.FirstOrDefault(name => name.Length > 0);

        return named ?? string.Empty;
    }

    /// <summary>The folder that holds <c>.git</c>; of a bare repository its own folder.</summary>
    private static string MainFolderOf(string? common) =>
        common is null ? string.Empty
        : Path.GetFileName(common) == ".git" ? LastPart(Path.GetDirectoryName(common) ?? string.Empty)
        : LastPart(common);

    /// <summary>A URL without what follows its path, which can hold a token.</summary>
    private static string PathOf(string address) => address.Contains("://", StringComparison.Ordinal) ? address.Split('?', '#')[0] : address;

    /// <summary>The last part of an address or a path, without <c>.git</c>; empty when that leaves nothing a name can be.</summary>
    private static string LastPart(string address)
    {
        var last = address.Trim().TrimEnd('/', '\\').Split('/', '\\', ':')[^1];
        var name = last.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? last[..^4] : last;

        return name.Length is > 0 and <= 100 && !name.Any(char.IsControl) && !name.Contains('@') ? name : string.Empty;
    }

    /// <summary>The <c>url</c> of <c>[remote "origin"]</c> in the config of the repository; empty without one.</summary>
    private static string OriginOf(string? common)
    {
        var inOrigin = false;
        foreach (var line in LinesOf(common).Select(line => line.Trim()))
        {
            if (line.StartsWith('['))
            {
                inOrigin = line == "[remote \"origin\"]";
            }
            else if (inOrigin && line.Split('=', 2) is [var key, var value] && key.Trim().Equals("url", StringComparison.OrdinalIgnoreCase))
            {
                return value.Trim().Trim('"');
            }
        }

        return string.Empty;
    }

    private static IReadOnlyList<string> LinesOf(string? common)
    {
        try
        {
            var config = common is null ? null : new FileInfo(Path.Combine(common, "config"));

            return config is { Exists: true, Length: <= MostConfigBytes } ? File.ReadAllLines(config.FullName) : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
