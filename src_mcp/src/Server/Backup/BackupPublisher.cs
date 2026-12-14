using System.Text;

namespace CoaiMcp.Server;

/// <summary>
/// The last steps of a run (D10): <c>manifest.json</c>, then <c>complete.json</c> LAST, then the rename of <c>&lt;id&gt;.partial</c> to <c>&lt;id&gt;</c>. A dated folder is a
/// restore point only with <c>complete.json</c> and only when its manifest hashes to what that file says; so a run that stops anywhere before the rename leaves nothing
/// that is read as a backup.
/// </summary>
internal static class BackupPublisher
{
    private static readonly UTF8Encoding NoBom = new(false);

    /// <summary>Writes a file that is new: whatever stood at its name (a link planted on the share, an old file) is removed first, never written through, and a create that finds one anyway fails.</summary>
    private static void WriteNew(string file, string text)
    {
        File.Delete(file);
        using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(NoBom.GetBytes(text));
    }

    /// <summary>Writes <c>manifest.json</c> into the partial folder; the hash is of the text exactly as written.</summary>
    public static string WriteManifest(string partial, BackupManifest manifest)
    {
        var text = BackupStateStore.ManifestText(manifest);
        WriteNew(Path.Combine(partial, BackupRestorePoints.ManifestFile), text);

        return BackupRestorePoints.HashOf(text);
    }

    public static BackupComplete WriteComplete(string partial, BackupManifest manifest, string manifestSha256, DateTimeOffset ended)
    {
        var copied = manifest.Files.Where(file => file.In == manifest.Id).ToList();
        var complete = new BackupComplete(
            BackupComplete.CurrentFormat,
            manifest.Id,
            manifestSha256,
            manifest.Files.Count,
            manifest.Files.Sum(file => file.Size),
            copied.Count,
            copied.Sum(file => file.Size),
            manifest.StartedUtc,
            ended);
        WriteNew(Path.Combine(partial, BackupRestorePoints.CompleteFile), System.Text.Json.JsonSerializer.Serialize(complete, ServerJsonContext.Default.BackupComplete));

        return complete;
    }

    /// <summary>The rename that makes the folder a restore point. Fails (<see cref="IOException"/>) when the name is taken (a restore point, or a fence: see <see cref="Fence"/>) or the partial folder is gone — a quarantined run cannot publish.</summary>
    public static void Publish(string home, string id) => Directory.Move(Path.Combine(home, BackupIds.Partial(id)), Path.Combine(home, id));

    /// <summary>
    /// Makes sure run <paramref name="id"/> can never publish (D5): a FILE is made at the dated name, so a rename of the run's <c>.partial</c> folder onto it fails in the file system itself, in
    /// the very step that would publish — there is no gap between a check and a rename for a stopped worker to fall into. It is a file and not a folder so that nothing reads it as a restore
    /// point, lists it, prunes it or counts it. A name that is taken already (a fence, or a restore point the worker published first) is left as it is.
    /// </summary>
    public static void Fence(string home, string id, string byRun)
    {
        var path = Path.Combine(home, id);
        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(NoBom.GetBytes($"run {id} was fenced by run {byRun}: it lost its lease and cannot publish"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && IsTaken(path))
        {
            // Fenced already, or published before the fence: either way there is nothing to make.
        }
    }

    /// <summary>Whether a worker's rename onto <paramref name="id"/> was refused because a fence stands at the name.</summary>
    public static bool IsFenced(string home, string id) => File.Exists(Path.Combine(home, id));

    private static bool IsTaken(string path) => File.Exists(path) || Directory.Exists(path);
}
