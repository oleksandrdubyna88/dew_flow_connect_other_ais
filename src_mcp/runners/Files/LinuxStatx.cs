using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace CoaiMcp.Runners.Files;

// Ported from wsl_care (MIT, same owner) RegularFiles.cs:238-244 (`Status`) and :327-383 (the `Native` constants and the `statx` import, only what `statx`
// needs). glibc by its short name "libc" — the spelling of src_mcp/service_defaults/AppendOnlyFile.cs:374-383 — not wsl_care's "libc.so.6".

/// <summary>What asking the kernel with <c>statx</c> produced — a closed union, so "the call failed" is never a status.</summary>
public abstract record StatxRead
{
    private StatxRead()
    {
    }

    /// <summary>The kernel answered, and filled in every field the request asked for that this reader trusts.</summary>
    public sealed record Read(FileStatus Status) : StatxRead;

    /// <summary>The call failed with this <c>errno</c> (<see cref="LinuxStatx.NoEntry"/>: the path names nothing), or answered without a trusted field it was asked for — type, owner, inode or mount id (errno 0).</summary>
    public sealed record Failed(int Errno) : StatxRead;
}

/// <summary>What asking the kernel for a file's size and times produced — a closed union, like <see cref="StatxRead"/>.</summary>
public abstract record StampRead
{
    private StampRead()
    {
    }

    /// <summary>The kernel filled in every field that was asked for: the size, and the modification and change times in nanoseconds since the epoch.</summary>
    public sealed record Read(long Size, long ModifiedNs, long ChangedNs) : StampRead;

    /// <summary>The call failed with this <c>errno</c> (<see cref="LinuxStatx.NoEntry"/>: the path names nothing), or answered without a field it was asked for (errno 0).</summary>
    public sealed record Failed(int Errno) : StampRead;
}

/// <summary>
/// The ONE <c>statx</c> import and decoder for the runners. <c>struct statx</c> has one layout on every Linux architecture (unlike <c>struct stat</c>), so
/// the same offsets read it on x86-64 and arm64. The constants are the same on both: <c>AT_FDCWD</c> -100, <c>AT_EMPTY_PATH</c> 0x1000,
/// <c>AT_SYMLINK_NOFOLLOW</c> 0x100, <c>STATX_TYPE</c> 1, <c>STATX_MODE</c> 2, <c>STATX_UID</c> 8, <c>STATX_INO</c> 0x100, <c>STATX_BASIC_STATS</c> 0x7ff, <c>STATX_MNT_ID</c> 0x1000, <c>ENOENT</c> 2.
/// </summary>
[SupportedOSPlatform("linux")]
internal static partial class LinuxStatx
{
    public const int AtFdCwd = -100;
    public const int AtEmptyPath = 0x1000;
    public const int AtSymlinkNoFollow = 0x100;
    public const uint StatxType = 1;
    public const uint StatxMode = 2;
    public const uint StatxNlink = 4;
    public const uint StatxUid = 8;
    public const uint StatxIno = 0x100;
    public const uint StatxBasic = 0x7FF;

    /// <summary><c>STATX_MNT_ID</c> (Linux 5.8 and later): the id of the mount the path lies on — the first field of that mount's <c>/proc/self/mountinfo</c> line.</summary>
    public const uint StatxMntId = 0x1000;
    public const int StatxSize = 256;

    /// <summary><c>STATX_MTIME</c>, <c>STATX_CTIME</c> and <c>STATX_SIZE</c>: the three fields a backup compares before and after it reads a file.</summary>
    public const uint StatxMtime = 0x40;
    public const uint StatxCtime = 0x80;
    public const uint StatxSizeBit = 0x200;

    /// <summary><c>ENOTDIR</c>: a parent on the way is a file, so the path names nothing either.</summary>
    public const int NotADirectory = 20;

    /// <summary><c>ENOENT</c>.</summary>
    public const int NoEntry = 2;

    private const int MaskOffset = 0;
    private const int NlinkOffset = 16;
    private const int UidOffset = 20;
    private const int ModeOffset = 28;
    private const int InodeOffset = 32;
    private const int DeviceMajorOffset = 136;
    private const int DeviceMinorOffset = 140;
    private const int MountIdOffset = 144;
    private const int FileSizeOffset = 40;
    private const int ChangeTimeOffset = 96;
    private const int ModifiedTimeOffset = 112;
    private const int TypeMask = 0xF000;

    /// <summary><c>statx</c> of a PATH (a final link followed unless <paramref name="flags"/> say otherwise): the status, or the errno.</summary>
    public static StatxRead OfPath(string path, int flags, uint mask)
    {
        var buffer = new byte[StatxSize];

        return Statx(AtFdCwd, path, flags, mask, buffer) == 0 ? Answered(buffer, mask) : new StatxRead.Failed(Marshal.GetLastPInvokeError());
    }

    /// <summary>
    /// <c>statx</c> of a PATH, for what a backup compares around a read: <c>stx_size</c> (u64 at 40), <c>stx_ctime</c> (a <c>statx_timestamp</c> at 96) and
    /// <c>stx_mtime</c> (at 112) — a timestamp is an s64 of seconds then a u32 of nanoseconds. The change time moves on every write, including a write that
    /// puts the old size and the old modification time back; the kernel does not let a program set it.
    /// </summary>
    public static StampRead StampOfPath(string path)
    {
        const uint asked = StatxType | StatxSizeBit | StatxMtime | StatxCtime;
        var buffer = new byte[StatxSize];
        if (Statx(AtFdCwd, path, 0, asked, buffer) != 0)
        {
            return new StampRead.Failed(Marshal.GetLastPInvokeError());
        }

        return (asked & ~BitConverter.ToUInt32(buffer, MaskOffset)) != 0
            ? new StampRead.Failed(0)
            : new StampRead.Read((long)BitConverter.ToUInt64(buffer, FileSizeOffset), Nanoseconds(buffer, ModifiedTimeOffset), Nanoseconds(buffer, ChangeTimeOffset));
    }

    private static long Nanoseconds(byte[] statx, int at) => (BitConverter.ToInt64(statx, at) * 1_000_000_000L) + BitConverter.ToUInt32(statx, at + 8);

    /// <summary><c>statx</c> of an OPEN descriptor (<c>AT_EMPTY_PATH</c>): the status, or the errno. A reference is held across the call so the number cannot be closed and reused under it.</summary>
    public static StatxRead OfHandle(SafeFileHandle handle, uint mask)
    {
        var held = false;
        try
        {
            handle.DangerousAddRef(ref held);
            var buffer = new byte[StatxSize];
#pragma warning disable S3869 // the descriptor's NUMBER is what statx takes; the reference above keeps it ours for the call
            var answered = Statx((int)handle.DangerousGetHandle(), string.Empty, AtEmptyPath, mask, buffer);
#pragma warning restore S3869

            return answered == 0 ? Answered(buffer, mask) : new StatxRead.Failed(Marshal.GetLastPInvokeError());
        }
        finally
        {
            if (held)
            {
                handle.DangerousRelease();
            }
        }
    }

    /// <summary>The fields this reader decodes and trusts only when the kernel says it filled them: a field that was not filled reads as zero, and a zero inode, owner or mount id is not an identity.</summary>
    private const uint Trusted = StatxType | StatxNlink | StatxUid | StatxIno | StatxMntId;

    /// <summary>The answer, unless the kernel did not fill ANY trusted field it was asked for (the first u32 of the struct is the mask of what it filled): a missing type, owner, inode or mount id is
    /// a failure (errno 0), never a zero that reads as a value.</summary>
    internal static StatxRead Answered(byte[] statx, uint asked) =>
        (asked & Trusted & ~BitConverter.ToUInt32(statx, MaskOffset)) != 0
            ? new StatxRead.Failed(0)
            : new StatxRead.Read(Status(statx) with { MountId = (asked & StatxMntId) != 0 ? BitConverter.ToUInt64(statx, MountIdOffset) : 0, LinkCount = (asked & StatxNlink) != 0 ? BitConverter.ToUInt32(statx, NlinkOffset) : 0 });

    /// <summary><c>stx_mode</c> (u16 at 28: type and permission bits), <c>stx_uid</c> (u32 at 20), <c>stx_ino</c> (u64 at 32), <c>stx_dev_major</c> / <c>stx_dev_minor</c> (u32 at 136 / 140),
    /// in the machine's own byte order, as the kernel wrote them.</summary>
    internal static FileStatus Status(byte[] statx)
    {
        var mode = BitConverter.ToUInt16(statx, ModeOffset);

        return new FileStatus(mode & TypeMask, mode & 0xFFF, BitConverter.ToUInt32(statx, UidOffset), BitConverter.ToUInt64(statx, InodeOffset), BitConverter.ToUInt32(statx, DeviceMajorOffset), BitConverter.ToUInt32(statx, DeviceMinorOffset));
    }

    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Statx(int dirfd, string path, int flags, uint mask, [Out] byte[] buffer);
}
