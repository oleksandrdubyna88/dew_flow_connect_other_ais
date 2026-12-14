using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>A dated folder that is a restore point (D10): it has a <c>complete.json</c>, and the <c>manifest.json</c> beside it hashes to what that says and passes D19.</summary>
internal sealed record BackupRestorePoint(string Id, BackupManifest Manifest, BackupComplete Complete);

/// <summary>What reading a dated folder came to: a restore point, or the reason it is none.</summary>
internal sealed record BackupRestorePointRead(BackupRestorePoint? Point, string Why, string Reason = "");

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

    /// <summary>What a read says of a dated folder that has no <c>complete.json</c>: it is a restore point that expired (D12), not a damaged one.</summary>
    public const string NoComplete = "it has no complete.json";

    /// <summary>The restore point in <c>&lt;home&gt;/&lt;id&gt;</c>, or why it is none. Every file is opened by the no-follow road (<see cref="BackupShare"/>): the share is not trusted.</summary>
    public static BackupRestorePointRead Read(string home, string id)
    {
        try
        {
            return ReadFolder(BackupShare.Trust(home), id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return Not($"it could not be read: {e.Message}");
        }
    }

    private static BackupRestorePointRead ReadFolder(ReadRoot root, string id) => BackupShare.ReadText(root, $"{id}/{CompleteFile}") switch
    {
        ShareText.Text text => WithComplete(root, id, text.Value),
        ShareText.Missing => Not(NoComplete),
        var other => Not($"its complete.json was refused: {Refusal(other)}"),
    };

    private static BackupRestorePointRead WithComplete(ReadRoot root, string id, string completeText)
    {
        var complete = JsonSerializer.Deserialize(completeText, ServerJsonContext.Default.BackupComplete);
        if (!IsOfThisFolder(complete, id))
        {
            return Not("its complete.json is not a complete.json of this folder");
        }

        return BackupShare.ReadText(root, $"{id}/{ManifestFile}") switch
        {
            ShareText.Text text => Judged(id, complete!, text.Value),
            ShareText.Missing => Not("it has a complete.json but no manifest.json"),
            var other => Not($"its manifest.json was refused: {Refusal(other)}"),
        };
    }

    private static string Refusal(ShareText text) => text is ShareText.Refused refused ? refused.Why : string.Empty;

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
            ? new BackupRestorePointRead(null, refused.Sentence, refused.Reason)
            : new BackupRestorePointRead(new BackupRestorePoint(id, manifest, complete), string.Empty);
    }

    /// <summary>The newest restore point of the home, or none. Folders that are not restore points are passed over.</summary>
    public static BackupRestorePoint? Newest(string home) =>
        Ids(home).Select(id => Read(home, id).Point).FirstOrDefault(point => point is not null);

    /// <summary>The SHA-256 of a text as UTF-8 bytes, lower-case hex: how a manifest is hashed (<see cref="BackupStateStore.ManifestText"/> is what is written).</summary>
    public static string HashOf(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static BackupRestorePointRead Not(string why) => new(null, why);
}
