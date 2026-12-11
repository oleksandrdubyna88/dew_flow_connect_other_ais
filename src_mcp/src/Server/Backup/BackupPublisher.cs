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

    /// <summary>The rename that makes the folder a restore point. Fails (<see cref="IOException"/>) when the folder is already there or the partial one is gone — a quarantined run cannot publish.</summary>
    public static void Publish(string home, string id) => Directory.Move(Path.Combine(home, BackupIds.Partial(id)), Path.Combine(home, id));
}
