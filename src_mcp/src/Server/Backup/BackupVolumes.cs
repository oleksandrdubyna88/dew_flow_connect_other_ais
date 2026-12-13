using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// Which volume a folder is on (D3 of <c>research/PLAN_data_folder_backup.md</c>). Linux: the mount point, the file system type and the device the kernel names for it
/// (<see cref="MountLocality.Identify"/> and the mount table). Windows: the drive or share root, the drive's format and its type. Anything else, or any answer that
/// cannot be got, is <see cref="BackupVolume.Unknown"/>, which equals only itself.
/// </summary>
/// <remarks>
/// Known limit: the Windows record carries no volume serial number (that needs a native call this story does not make), so a drive letter that is later given to
/// another disk of the same format and type reads as the same volume. The folder's own marker (<c>coai-backup.json</c>) and its id still decide <c>other-installation</c>.
/// </remarks>
internal static class BackupVolumes
{
    /// <summary>The volume of <paramref name="path"/>, which must exist. Never throws for a reason the disk gave.</summary>
    public static BackupVolume Read(string path)
    {
        try
        {
            return OperatingSystem.IsLinux() ? OfLinux(path) : OperatingSystem.IsWindows() ? OfWindows(path) : BackupVolume.Unknown;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return BackupVolume.Unknown;
        }
    }

    private static BackupVolume OfLinux(string path)
    {
        var real = RealPath.Resolve(path);
        if (!real.Ok)
        {
            return BackupVolume.Unknown;
        }

        var holder = MountTable.Find(MountTable.Parse(File.ReadAllText(MountLocality.MountInfoPath)), real.Path, MountLocality.Identify(real.Path));

        return holder is MountHolder.Found { Entry: var entry }
            ? new BackupVolume("linux", entry.MountPoint, entry.Type, $"{entry.Major}:{entry.Minor}")
            : BackupVolume.Unknown;
    }

    private static BackupVolume OfWindows(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path)) ?? string.Empty;
        var drive = new DriveInfo(root);

        return new BackupVolume("windows", root.ToUpperInvariant(), drive.DriveFormat, drive.DriveType.ToString());
    }
}
