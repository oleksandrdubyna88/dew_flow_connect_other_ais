using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The ONE validator of a manifest (D19 of <c>todo/PLAN_data_folder_backup.md</c>), used by the restore, the prune, the incremental reference check and
/// <c>--adopt-series</c>. A manifest is read from a share that other software can write: every path, id and hash in it is untrusted until this has said yes.
/// One bad entry refuses the whole manifest (<c>bad-manifest</c>) before anything is written or deleted.
/// </summary>
/// <remarks>
/// <para><b>What is checked without a disk.</b> The format; the id (the shape of a dated folder, and equal to the folder the manifest was read from); each path
/// (relative, <c>/</c> only, no empty part, no <c>.</c> or <c>..</c>, no drive, no colon, no NUL, and never <c>keys/</c> or <c>servers/</c>: the rules of the manifest's OWN format,
/// <see cref="BackupManifestRules"/>, never today's inventory, so a restore point made when the set held an entry that a later build dropped still validates and adopts); each <c>in</c> (the shape of a dated folder); each hash
/// (64 hex digits); each size (not negative); an encoding (only <c>gzip</c>, only on the database); no path twice.</para>
/// <para><b>What needs the disk.</b> <see cref="Resolve"/>: the bytes of an entry are at <c>&lt;home&gt;/&lt;in&gt;/data/&lt;stored path&gt;</c>, which must resolve BELOW
/// that <c>data</c> folder by real path — a link or a reparse point on the way is refused (<see cref="RealPath.ResolveBelow"/>).</para>
/// </remarks>
internal static class BackupManifestValidator
{
    public const string BadManifest = "bad-manifest";

    /// <summary>The refusal, or null when every entry passes. <paramref name="expectedId"/> is the id of the folder the manifest was read from; empty when there is none to compare.</summary>
    public static BackupRefusal? Check(BackupManifest manifest, string expectedId)
    {
        if (manifest.Format != BackupManifest.CurrentFormat)
        {
            return Bad($"its format is {manifest.Format}; this build reads format {BackupManifest.CurrentFormat}");
        }

        if (!BackupIds.IsId(manifest.Id) || (expectedId.Length > 0 && manifest.Id != expectedId))
        {
            return Bad($"its id '{Shown(manifest.Id)}' is not the id of the folder it was read from");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in manifest.Files)
        {
            if (EntryProblem(entry, manifest.Format) is { } problem)
            {
                return Bad(problem);
            }

            if (!seen.Add(entry.Path))
            {
                return Bad($"the path '{Shown(entry.Path)}' is listed twice");
            }
        }

        return null;
    }

    /// <summary>The real path of the bytes of <paramref name="entry"/> under <paramref name="home"/>, or the refusal. The one road a restore, a prune and a verify take to a file of a restore point.</summary>
    public static Resolved Resolve(string home, BackupManifestEntry entry)
    {
        if (EntryProblem(entry, BackupManifest.CurrentFormat) is { } problem)
        {
            return new Resolved(null, Bad(problem));
        }

        var data = Path.Combine(home, entry.In, "data");
        var wanted = Path.Combine(data, entry.StoredPath.Replace('/', Path.DirectorySeparatorChar));
        var result = RealPath.ResolveBelow(data, wanted, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        return result.Ok ? new Resolved(result.Path, null) : new Resolved(null, Bad($"the bytes of '{Shown(entry.Path)}' are not below {Shown(data)}: {result.Why}"));
    }

    /// <summary>A path of a manifest placed below <paramref name="root"/> by real path: where a restore writes it. The refusal when it escapes.</summary>
    public static Resolved ResolveBelow(string root, string relativePath)
    {
        if (relativePath.EndsWith('/') || !BackupManifestRules.PathIsStorable(BackupManifest.CurrentFormat, relativePath))
        {
            return new Resolved(null, Bad($"the path '{Shown(relativePath)}' is not a file of the backup set"));
        }

        var wanted = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var result = RealPath.ResolveBelow(root, wanted, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        return result.Ok ? new Resolved(result.Path, null) : new Resolved(null, Bad($"'{Shown(relativePath)}' does not stay below {Shown(root)}: {result.Why}"));
    }

    private static string? EntryProblem(BackupManifestEntry entry, int format)
    {
        if (entry.Path.EndsWith('/') || !BackupManifestRules.PathIsStorable(format, entry.Path))
        {
            return $"the path '{Shown(entry.Path)}' is not a file of the backup set";
        }

        if (!BackupIds.IsId(entry.In))
        {
            return $"the entry '{Shown(entry.Path)}' names a folder '{Shown(entry.In)}' that is not the shape of a dated folder";
        }

        if (entry.Size < 0 || !IsSha256(entry.Sha256))
        {
            return $"the entry '{Shown(entry.Path)}' has a size or a hash that cannot be one";
        }

        return EncodingProblem(entry);
    }

    private static string? EncodingProblem(BackupManifestEntry entry) =>
        entry.Encoding switch
        {
            null => entry.PlainSha256 is null && entry.PlainSize is null ? null : $"the entry '{Shown(entry.Path)}' has a plain hash and no encoding",
            BackupManifestEntry.Gzip when entry.Path == "coai.db" && entry.PlainSha256 is { } plain && IsSha256(plain) && entry.PlainSize is >= 0 => null,
            _ => $"the entry '{Shown(entry.Path)}' has an encoding that only the database may have, or one this build does not know",
        };

    private static bool IsSha256(string text) => text.Length == 64 && text.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    private static BackupRefusal Bad(string why) => new(BadManifest, $"A manifest of the backup was refused: {why}. Nothing was read from it and nothing was changed.");

    private static string Shown(string text) => text.Length <= 120 ? text : text[..120] + "…";

    /// <summary>The answer of <see cref="Resolve"/>: a real path, or the refusal.</summary>
    internal sealed record Resolved(string? Path, BackupRefusal? Refusal)
    {
        public bool Ok => Path is not null;
    }
}
