using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>A dated folder that is a restore point (D10): it has a <c>complete.json</c>, and the <c>manifest.json</c> beside it hashes to what that says and passes D19.</summary>
internal sealed record BackupRestorePoint(string Id, BackupManifest Manifest, BackupComplete Complete);

/// <summary>What reading a dated folder came to: a restore point, or the reason it is none.</summary>
internal sealed record BackupRestorePointRead(BackupRestorePoint? Point, string Why);

/// <summary>
/// Reading the restore points of a home. A folder is a restore point only with <c>complete.json</c> whose manifest hash matches (D10); anything else — a
/// <c>.partial</c> folder, a quarantined one, an expired one, one with a manifest that fails D19 — is never read as a backup. The reads here touch the backup
/// folder: callers run them in the worker, and bound them as every other look at the folder.
/// </summary>
internal static class BackupRestorePoints
{
    public const string ManifestFile = "manifest.json";

    public const string CompleteFile = "complete.json";

    /// <summary>The ids of the dated folders of <paramref name="home"/> (no suffix), newest first. A name that is not exactly an id is not one.</summary>
    public static IReadOnlyList<string> Ids(string home) =>
    [
        .. Directory.EnumerateDirectories(home)
            .Select(folder => Path.GetFileName(folder))
            .Where(BackupIds.IsId)
            .OrderByDescending(id => id, StringComparer.Ordinal),
    ];

    /// <summary>The restore point in <c>&lt;home&gt;/&lt;id&gt;</c>, or why it is none.</summary>
    public static BackupRestorePointRead Read(string home, string id)
    {
        try
        {
            return ReadFolder(Path.Combine(home, id), id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return Not($"it could not be read: {e.Message}");
        }
    }

    private static BackupRestorePointRead ReadFolder(string folder, string id)
    {
        var completeFile = Path.Combine(folder, CompleteFile);
        if (!File.Exists(completeFile))
        {
            return Not("it has no complete.json");
        }

        var complete = JsonSerializer.Deserialize(File.ReadAllText(completeFile), ServerJsonContext.Default.BackupComplete);
        var manifestText = File.ReadAllText(Path.Combine(folder, ManifestFile));

        return IsOfThisFolder(complete, id) ? Judged(id, complete!, manifestText) : Not("its complete.json is not a complete.json of this folder");
    }

    private static bool IsOfThisFolder(BackupComplete? complete, string id) => complete is not null && complete.Id == id && complete.Format == BackupComplete.CurrentFormat;

    private static BackupRestorePointRead Judged(string id, BackupComplete complete, string manifestText)
    {
        if (!string.Equals(HashOf(manifestText), complete.ManifestSha256, StringComparison.Ordinal))
        {
            return Not("its manifest.json does not hash to what complete.json says");
        }

        var manifest = BackupStateStore.ParseManifest(manifestText);
        if (manifest is null)
        {
            return Not("its manifest.json is not a manifest");
        }

        return BackupManifestValidator.Check(manifest, id) is { } refused
            ? Not(refused.Sentence)
            : new BackupRestorePointRead(new BackupRestorePoint(id, manifest, complete), string.Empty);
    }

    /// <summary>The newest restore point of the home, or none. Folders that are not restore points are passed over.</summary>
    public static BackupRestorePoint? Newest(string home) =>
        Ids(home).Select(id => Read(home, id).Point).FirstOrDefault(point => point is not null);

    /// <summary>The SHA-256 of a text as UTF-8 bytes, lower-case hex: how a manifest is hashed (<see cref="BackupStateStore.ManifestText"/> is what is written).</summary>
    public static string HashOf(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static BackupRestorePointRead Not(string why) => new(null, why);
}
