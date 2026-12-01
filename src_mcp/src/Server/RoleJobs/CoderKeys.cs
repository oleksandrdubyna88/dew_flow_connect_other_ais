using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.Keys;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// The key pool's folder and the keys file, as every job of the check boundary hides them (epoch 3 E5 s3, E5-M5 of the security verify): ONE function makes the two values, and both a coder job (<see cref="CoderWork"/>) and the checks of a candidate (<c>CandidateChecks</c>) use it — so the units of a candidate's round
/// are never wider than the units of a coder job, and no caller can forget to set them. The folder is always <c>&lt;data&gt;/keys</c>; the file is the one the person named, as a full path, or empty when none is named.
/// </summary>
internal static class CoderKeys
{
    /// <summary>The name of the key folder inside the data folder.</summary>
    public const string FolderName = "keys";

    /// <summary>The key pool's folder under <paramref name="dataDir"/>; empty only when there is no data folder (a caller refuses then).</summary>
    public static string FolderOf(string dataDir) => dataDir.Length == 0 ? string.Empty : Path.Combine(dataDir, FolderName);

    /// <summary>The keys file the person named, as a full path (empty when none): hidden from a keyed coder's unit.</summary>
    public static string FileOf(Func<string, string?> settings) =>
        KeySourceSync.KeysFilePath(settings) is { Length: > 0 } named ? Path.GetFullPath(named) : string.Empty;

    /// <summary><paramref name="job"/> with its key folder and keys file set.</summary>
    public static BoundaryJob Hide(BoundaryJob job, string dataDir, Func<string, string?> settings) =>
        job with { KeysFolder = FolderOf(dataDir), KeysFile = FileOf(settings) };
}
