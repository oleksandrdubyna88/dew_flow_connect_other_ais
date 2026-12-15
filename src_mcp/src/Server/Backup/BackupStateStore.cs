using System.Text.Json;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The local JSON files of a backup (state, identity, progress, run records, the manifest copies). Every write goes through <see cref="AtomicFile"/>: whole or
/// not at all. Every read answers a value: a file that is missing, unreadable or not the shape is "none", never a throw — a damaged state file must not stop a backup.
/// </summary>
internal static class BackupStateStore
{
    public static BackupState ReadState(BackupLayout layout) => Read(layout.State, ServerJsonContext.Default.BackupState) ?? BackupState.Empty;

    public static void WriteState(BackupLayout layout, BackupState state) => Write(layout.State, state, ServerJsonContext.Default.BackupState);

    public static BackupIdentity? ReadIdentity(BackupLayout layout) => Read(layout.Identity, ServerJsonContext.Default.BackupIdentity);

    public static void WriteIdentity(BackupLayout layout, BackupIdentity identity) => Write(layout.Identity, identity, ServerJsonContext.Default.BackupIdentity);

    public static BackupProgress? ReadProgress(BackupLayout layout, string runId) => Read(layout.ProgressOf(runId), ServerJsonContext.Default.BackupProgress);

    public static void WriteProgress(BackupLayout layout, BackupProgress progress) => Write(layout.ProgressOf(progress.RunId), progress, ServerJsonContext.Default.BackupProgress);

    public static BackupRunning? ReadRun(BackupLayout layout, string runId) => Read(layout.RunOf(runId), ServerJsonContext.Default.BackupRunning);

    public static void WriteRun(BackupLayout layout, BackupRunning run) => Write(layout.RunOf(run.RunId), run, ServerJsonContext.Default.BackupRunning);

    /// <summary>Reads one JSON file; null when it is not there, cannot be read, or is not the shape.</summary>
    public static T? Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
        where T : class
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize(File.ReadAllText(file), info) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes one JSON file whole or not at all; the folder above it is made.</summary>
    public static void Write<T>(string file, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        AtomicFile.Write(file, JsonSerializer.Serialize(value, info), AtomicFile.SharingRetry);
    }

    /// <summary>The JSON text a manifest is stored and hashed as — the one spelling, so the hash in <c>complete.json</c> is the hash of the file.</summary>
    public static string ManifestText(BackupManifest manifest) => JsonSerializer.Serialize(manifest, ServerJsonContext.Default.BackupManifest);

    public static BackupManifest? ParseManifest(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, ServerJsonContext.Default.BackupManifest);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
