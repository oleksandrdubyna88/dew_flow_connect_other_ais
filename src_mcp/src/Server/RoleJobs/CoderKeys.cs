using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.Keys;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// What every job of the check boundary hides from its units besides the host (epoch 3 E5 s3, E5-M5 of the security verify and E5-M8 of the s2 re-check): the key pool's folder, the keys file and the slot folder. ONE function makes the values, and both a coder job (<see cref="CoderWork"/>) and the checks of a candidate (<c>CandidateChecks</c>) use it — so the units of a candidate's round
/// are never wider than the units of a coder job, and no caller can forget to set them. The key folder is always <c>&lt;data&gt;/keys</c>; the file is the one the person named, as a full path, or empty when none is named; the slot folder is the one the settings name (<see cref="HeavyRoles.SlotFolderOf"/>).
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

    /// <summary>The slot folder these settings name; empty when none can be named (a caller refuses then).</summary>
    public static string SlotsOf(Func<string, string?> settings) => HeavyRoles.SlotFolderOf(settings);

    /// <summary><paramref name="job"/> with its key folder, keys file and slot folder set.</summary>
    public static BoundaryJob Hide(BoundaryJob job, string dataDir, Func<string, string?> settings) =>
        job with { KeysFolder = FolderOf(dataDir), KeysFile = FileOf(settings), SlotsFolder = SlotsOf(settings) };
}
