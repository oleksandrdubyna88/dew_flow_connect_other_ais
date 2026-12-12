namespace CoaiMcp.Server;

/// <summary>
/// Which of the bytes earlier entries name are still in the home (D11), asked about once for all the entries a run might carry: the folder's holds say which stored paths it has, then
/// each folder of stored files is proved and listed ONCE, so the share is asked for one directory listing per folder and not for the state of every file (code gate of E2, fix 9).
/// The size is the check; the bytes were proved by their hash when they were written.
/// </summary>
internal static class BackupHomePresence
{
    private static StringComparer Names => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>The paths (of the entries) whose stored file is in the home with the size the manifest says.</summary>
    public static IReadOnlySet<string> Of(BackupLayout layout, string home, IReadOnlyList<BackupManifestEntry> entries)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var dated in entries.GroupBy(entry => entry.In, StringComparer.Ordinal))
        {
            var holds = BackupHolds.Of(layout, home, dated.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var folder in dated.Where(entry => holds.Contains(entry.StoredPath)).GroupBy(entry => FolderOf(entry.StoredPath), StringComparer.Ordinal))
            {
                present.UnionWith(InFolder(home, folder.ToList()));
            }
        }

        return present;
    }

    private static string FolderOf(string storedPath) => storedPath.Contains('/') ? storedPath[..storedPath.LastIndexOf('/')] : string.Empty;

    private static string NameOf(string storedPath) => storedPath[(storedPath.LastIndexOf('/') + 1)..];

    /// <summary>The entries of one stored folder that are there. The first one is resolved below the folder's <c>data</c> by real path (no link on the way), and the folder it names is listed once.</summary>
    private static IEnumerable<string> InFolder(string home, List<BackupManifestEntry> entries)
    {
        var sizes = SizesIn(BackupManifestValidator.Resolve(home, entries[0]));

        return entries.Where(entry => sizes.TryGetValue(NameOf(entry.StoredPath), out var length) && length == entry.Size).Select(entry => entry.Path);
    }

    private static Dictionary<string, long> SizesIn(BackupManifestValidator.Resolved resolved)
    {
        var sizes = new Dictionary<string, long>(Names);
        try
        {
            var folder = resolved.Path is { } file ? Path.GetDirectoryName(file) : null;
            foreach (var info in folder is null ? [] : new DirectoryInfo(folder).EnumerateFiles().Where(info => !info.Attributes.HasFlag(FileAttributes.ReparsePoint)))
            {
                sizes[info.Name] = info.Length;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            sizes.Clear(); // a folder that cannot be listed holds nothing that can be carried
        }

        return sizes;
    }
}
