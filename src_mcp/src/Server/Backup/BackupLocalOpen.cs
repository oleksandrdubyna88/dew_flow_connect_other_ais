using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// How the backup opens a file of its OWN local folders (<c>backup/staging</c>, the local manifests) for reading: never through a link at the final component (<c>O_NOFOLLOW</c>
/// and a regular-file check on Linux and macOS, <see cref="RegularFiles.OpenRegularNoFollow"/>). The files of the data folder that are copied go through
/// <see cref="HandleRead.Open"/> instead, which also proves the folders above them (code gate of E1, fix 3).
/// </summary>
internal static class BackupLocalOpen
{
    public static FileStream Read(string path) =>
        OperatingSystem.IsWindows()
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 80 * 1024, FileOptions.SequentialScan)
            : RegularFiles.OpenRegularNoFollow(path);
}
