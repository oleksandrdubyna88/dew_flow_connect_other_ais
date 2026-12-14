using System.Text.Json;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server;

/// <summary>
/// The rule of <c>roles/jobs/</c> in the backup set: only the folders of jobs that are over, and at the top of such a folder never the files that mean something only while its runner
/// lives. A job id has the role jobs' own shape (<see cref="RoleJobIds"/>) and a job is over by the role jobs' own decision (<see cref="RoleJobStates.IsTerminal"/>) — no copy of either here.
/// </summary>
internal static class BackupJobRule
{
    /// <summary><c>roles/jobs/&lt;job&gt;/&lt;file&gt;</c>: a file at the top of a job folder, where the entry's <c>Leave</c> list applies.</summary>
    public static bool IsTopOfJob(BackupEntry entry, string relative) =>
        relative.Count(c => c == '/') == entry.Path.TrimEnd('/').Count(c => c == '/') + 2;

    /// <summary>The child of the entry's own folder: <c>roles/jobs/&lt;job&gt;</c>, where the "only finished" rule applies.</summary>
    public static bool IsJobFolder(BackupEntry entry, string relative) =>
        relative.Count(c => c == '/') == entry.Path.TrimEnd('/').Count(c => c == '/') + 1;

    /// <summary>The reason a FILE of an "only finished" entry is left out, or empty: a file where a job's folder should be, or a runner-only file at the top of a job's folder.</summary>
    public static string FileReason(BackupEntry entry, string relative)
    {
        if (!entry.OnlyFinished)
        {
            return string.Empty;
        }

        return IsJobFolder(entry, relative) ? BackupFileLister.JobNotOver : RunnerOnly(entry, relative);
    }

    /// <summary>Whether a folder of an "only finished" entry is a job's that is not over.</summary>
    public static bool NotOver(string dataDir, BackupEntry entry, string relative) =>
        entry.OnlyFinished && IsJobFolder(entry, relative) && !IsFinished(dataDir, relative);

    private static string RunnerOnly(BackupEntry entry, string relative) =>
        IsTopOfJob(entry, relative) && entry.Left.Contains(NameOf(relative), StringComparer.Ordinal) ? BackupFileLister.RunnerOnly : string.Empty;

    public static string NameOf(string relative) => relative[(relative.LastIndexOf('/') + 1)..];

    private static bool IsFinished(string dataDir, string relativeJob) =>
        RoleJobIds.IsValid(NameOf(relativeJob))
        && StateOf(Path.Combine(dataDir, relativeJob.Replace('/', Path.DirectorySeparatorChar), "job.json")) is { } state
        && RoleJobStates.IsTerminal(state);

    private static string? StateOf(string record)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(record));

            return StateIn(document.RootElement);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // a record that cannot be read is a job that is not known to be over
        }
    }

    private static string? StateIn(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.String ? state.GetString() : null;
}
