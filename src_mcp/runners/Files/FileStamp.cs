using System.Runtime.Versioning;

namespace CoaiMcp.Runners.Files;

/// <summary>
/// What a file looked like at one moment: its size, its modification time and — where the platform will say — its change time. Two stamps of one path
/// that are equal mean nothing was written between them, as far as the platform can tell (E1.S3.T4 of <c>research/PLAN_data_folder_backup.md</c>, D9).
/// </summary>
/// <param name="Size">Bytes.</param>
/// <param name="ModifiedTicks">The modification time in 100 ns units — on Linux since the epoch, elsewhere as <see cref="DateTime.Ticks"/>. Compared only with another stamp of the same path.</param>
/// <param name="HasChangeTime">Whether the platform gave a change time. Linux does (<c>statx</c>); the other platforms are compared by size and modification time alone.</param>
/// <param name="ChangedNs">The change time in nanoseconds since the epoch, or zero when <paramref name="HasChangeTime"/> is false.</param>
public sealed record FileStamp(long Size, long ModifiedTicks, bool HasChangeTime, long ChangedNs);

/// <summary>A stamp, or the fact that there is no such file.</summary>
public abstract record FileStampRead
{
    private FileStampRead()
    {
    }

    public sealed record Stamped(FileStamp Stamp) : FileStampRead;

    public sealed record Missing : FileStampRead;
}

/// <summary>Reads <see cref="FileStamp"/>s. One road: Linux asks the kernel for all three fields; everything else, and a kernel that did not fill them, uses <see cref="FileInfo"/>.</summary>
public static class FileStamps
{
    public static FileStampRead Of(string path) => OperatingSystem.IsLinux() ? OfLinux(path) : FromFileInfo(path);

    [SupportedOSPlatform("linux")]
    private static FileStampRead OfLinux(string path) =>
        LinuxStatx.StampOfPath(path) switch
        {
            StampRead.Read read => new FileStampRead.Stamped(new FileStamp(read.Size, read.ModifiedNs / 100, true, read.ChangedNs)),
            StampRead.Failed { Errno: LinuxStatx.NoEntry or LinuxStatx.NotADirectory } => new FileStampRead.Missing(),
            _ => FromFileInfo(path),
        };

    private static FileStampRead FromFileInfo(string path)
    {
        var info = new FileInfo(path);

        return info.Exists ? new FileStampRead.Stamped(new FileStamp(info.Length, info.LastWriteTimeUtc.Ticks, false, 0)) : new FileStampRead.Missing();
    }
}
