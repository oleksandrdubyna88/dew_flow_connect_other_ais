using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// The manifests the next run and the prune work from (D11). A manifest is read from the local copy <c>&lt;data&gt;/backup/manifests/&lt;id&gt;.json</c> when its hash is
/// the one the home's <c>complete.json</c> says; else from the home; and it must pass D19 either way. A restore point that cannot be read this way is none.
/// </summary>
internal static class BackupPrevious
{
    /// <summary>The newest restore point's manifest, or null when the home holds none.</summary>
    public static BackupManifest? Newest(BackupLayout layout, string home) =>
        BackupRestorePoints.Ids(home).Select(id => ManifestOf(layout, home, id)).FirstOrDefault(manifest => manifest is not null);

    /// <summary>The manifest of the restore point <paramref name="id"/>, or null when the folder is none (no complete.json, a hash that does not match, a manifest D19 refuses).</summary>
    public static BackupManifest? ManifestOf(BackupLayout layout, string home, string id)
    {
        var complete = CompleteOf(home, id);
        if (complete is null)
        {
            return null;
        }

        if (LocalCopy(layout, id, complete) is { } local)
        {
            return local;
        }

        return BackupRestorePoints.Read(home, id).Point?.Manifest;
    }

    /// <summary>The <c>complete.json</c> of a dated folder, or null when it has none or it is not one.</summary>
    public static BackupComplete? CompleteOf(string home, string id)
    {
        try
        {
            // The share is not trusted: the file is opened by the no-follow road, and a link in its place is no complete.json.
            return BackupShare.ReadText(BackupShare.Trust(home), $"{id}/{BackupRestorePoints.CompleteFile}") is ShareText.Text text
                && JsonSerializer.Deserialize(text.Value, ServerJsonContext.Default.BackupComplete) is { } complete
                && complete.Id == id
                ? complete
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static BackupManifest? LocalCopy(BackupLayout layout, string id, BackupComplete complete)
    {
        try
        {
            var file = layout.ManifestOf(id);

            return File.Exists(file) ? Verified(File.ReadAllText(file), id, complete) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The manifest in <paramref name="text"/> when its hash is the one <c>complete.json</c> names and it passes D19; else null.</summary>
    private static BackupManifest? Verified(string text, string id, BackupComplete complete)
    {
        var manifest = BackupRestorePoints.HashOf(text) == complete.ManifestSha256 ? BackupStateStore.ParseManifest(text) : null;

        return manifest is not null && BackupManifestValidator.Check(manifest, id) is null ? manifest : null;
    }

    /// <summary>Which of <paramref name="entries"/> (by path) still have their bytes in the home: one look at each dated folder, not one at each file.</summary>
    public static IReadOnlySet<string> PresentInHome(BackupLayout layout, string home, IReadOnlyList<BackupManifestEntry> entries) =>
        BackupHomePresence.Of(layout, home, entries);

    /// <summary>Saves the manifest text a run published, as the local copy of that restore point.</summary>
    public static void SaveLocal(BackupLayout layout, string id, string manifestText)
    {
        Directory.CreateDirectory(layout.Manifests);
        CoaiMcp.Runners.Files.AtomicFile.Write(layout.ManifestOf(id), manifestText, CoaiMcp.Runners.Files.AtomicFile.SharingRetry);
    }

    /// <summary>
    /// Whether the bytes an entry names are still in the home: the folder's holds say so, and the file is there with the size the manifest says. The size is the
    /// check; the bytes were proved by their hash when they were written (D11).
    /// </summary>
    public static bool BytesAreInTheHome(BackupLayout layout, string home, BackupManifestEntry entry)
    {
        if (!BackupHolds.Of(layout, home, entry.In).Contains(entry.StoredPath, StringComparer.Ordinal))
        {
            return false;
        }

        var resolved = BackupManifestValidator.Resolve(home, entry);
        try
        {
            return resolved.Path is { } path && new FileInfo(path) is { Exists: true } info && info.Length == entry.Size;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
