using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using CoaiMcp.Runners.Files;
using Microsoft.Win32.SafeHandles;

namespace CoaiMcp.Runners.Slots;

/// <summary>Which of the three places of section C the folder is: named by <c>COAI_SLOTS_DIR</c>, the shared folder of the host (made by the install), or the one of this user.</summary>
public enum SlotPlaceKind
{
    Explicit,
    Shared,
    PerUser,
}

/// <summary>Where the slot folder is, or the sentence that says why no place can be named. A closed union.</summary>
public abstract record SlotPlace
{
    private SlotPlace()
    {
    }

    public sealed record Chosen(string Path, SlotPlaceKind Kind) : SlotPlace;

    public sealed record Refused(string Sentence) : SlotPlace;
}

/// <summary>The slot folder, judged and ready, or the refusal (the path and the cure). A closed union.</summary>
public abstract record SlotOpened
{
    private SlotOpened()
    {
    }

    public sealed record Ready(SlotDirectory Directory) : SlotOpened;

    public sealed record Refused(string Sentence) : SlotOpened;
}

/// <summary>A file of the slot folder, opened with no link followed: its stream, nothing there, or the refusal. A closed union.</summary>
public abstract record SlotFile
{
    private SlotFile()
    {
    }

    /// <summary>The caller owns the stream and closes it; <paramref name="Created"/> says this open made the file (with its mode set, whatever the umask).</summary>
    public sealed record Opened(FileStream Stream, bool Created) : SlotFile;

    public sealed record Missing : SlotFile;

    public sealed record Refused(string Sentence) : SlotFile;
}

/// <summary>
/// The host-level slot folder (epoch 3 E5 section C, task s2 t3, <c>security: true</c>): ONE place for the host, never one for a data folder, and the only road to a file in it. The folder is not trusted: it may be shared by several users and
/// data folders, so a name in it can be a link somebody planted and a file in it can be written by another user.
/// </summary>
/// <remarks>
/// <para><b>The place</b>: <c>COAI_SLOTS_DIR</c> when set (an absolute path, else refused); else <c>/var/lib/coai/slots</c> when that folder is there; else <c>$XDG_STATE_HOME/coai/slots</c>, or <c>~/.local/state/coai/slots</c>, made here with the mode
/// 0700. The shared folder is made by the install of epoch 2 E2, never here.</para>
/// <para><b>The folder</b> must be a real folder and not a link (judged by <c>statx</c> without following), not writable by others (nor by the group, outside the shared folder), and, outside the shared folder, owned by this user. Each refusal names the path and the cure.</para>
/// <para><b>A file</b> (<c>heavy-0</c> to <c>heavy-2</c>, <c>slots.lock</c>, <c>reservations.json</c>, and the ledger's own temporary name inside <see cref="SlotLedger"/>) is opened with <c>O_NOFOLLOW</c> and must be a regular file (asked of the OPEN descriptor, so there is no window between the judgement and
/// the use), owned by this user and not writable by others outside the shared folder. A file this class makes has the mode 0600, and 0660 in the shared folder — set on the descriptor, so the umask does not decide it. Nothing read from the folder is ever used as a path, a program or an argument. No
/// other file name is made.</para>
/// <para><b>What a check by path cannot close, said where it is read.</b> The folder is judged by its own path, once, when it is opened. A parent of it that is a link is the person's own business (the home folder, a shared parent made by the install); the final component is the one this class judges. A user who can replace the folder itself can
/// replace its parent, and is the user or an administrator.</para>
/// </remarks>
public sealed partial class SlotDirectory
{
    public const string SettingKey = "COAI_SLOTS_DIR";

    /// <summary>The folder of the host, made by the install of epoch 2 E2; used when it is there.</summary>
    public const string SharedFolder = "/var/lib/coai/slots";

    public const string LockName = "slots.lock";

    public const string LedgerName = "reservations.json";

    /// <summary>The name of the temporary file of a ledger write: made and renamed over <see cref="LedgerName"/> under <see cref="LockName"/>, never a name any other code makes.</summary>
    internal const string LedgerTempName = "reservations.json.tmp";

    private const string StateHomeKey = "XDG_STATE_HOME";

    private SlotDirectory(string path, SlotPlaceKind kind)
    {
        Path = path;
        Kind = kind;
    }

    /// <summary>The names of the slot files, in order.</summary>
    public static IReadOnlyList<string> SlotNames { get; } = ["heavy-0", "heavy-1", "heavy-2"];

    /// <summary>Where the folder is.</summary>
    public string Path { get; }

    public SlotPlaceKind Kind { get; }

    /// <summary>Whether this is the shared folder of the host: its files are 0660, and a folder owned by another user is the point of it.</summary>
    public bool Shared => Kind == SlotPlaceKind.Shared;

    /// <summary>The mode of a file made here.</summary>
    public UnixFileMode FileMode => Shared ? (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite) : (UnixFileMode.UserRead | UnixFileMode.UserWrite);

    /// <summary>Whether <paramref name="name"/> is a slot file name — exactly one of <see cref="SlotNames"/>, nothing folded and nothing trimmed.</summary>
    public static bool IsSlotName(string? name) => name is not null && SlotNames.Contains(name, StringComparer.Ordinal);

    // ---------- the place ----------

    /// <summary>The place by the rules of section C. <paramref name="settings"/> answers <c>COAI_SLOTS_DIR</c> and <c>XDG_STATE_HOME</c>; <paramref name="home"/> is the person's home (a test names its own); <paramref name="sharedFolder"/> is a seam for the shared folder's path.</summary>
    public static SlotPlace Place(Func<string, string?> settings, string home, string sharedFolder = SharedFolder)
    {
        if (!OperatingSystem.IsLinux())
        {
            return new SlotPlace.Refused("the host-level slots need Linux: they are files held with flock, and no other host has them here");
        }

        if (settings(SettingKey) is { } named && !string.IsNullOrWhiteSpace(named))
        {
            return Named(named.Trim(), sharedFolder);
        }

        if (Directory.Exists(sharedFolder) || OwnedPaths.IsLinkIfThere(sharedFolder))
        {
            return new SlotPlace.Chosen(sharedFolder, SlotPlaceKind.Shared);
        }

        return PerUser(settings(StateHomeKey), home);
    }

    private static SlotPlace Named(string named, string sharedFolder)
    {
        if (!System.IO.Path.IsPathRooted(named))
        {
            return new SlotPlace.Refused($"{SettingKey} is '{Shown(named)}'; it must be an absolute path. Set it to a full path such as /var/lib/coai/slots, or unset it");
        }

        var full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(named));

        return new SlotPlace.Chosen(full, full == sharedFolder ? SlotPlaceKind.Shared : SlotPlaceKind.Explicit);
    }

    private static SlotPlace PerUser(string? stateHome, string home)
    {
        if (!string.IsNullOrWhiteSpace(stateHome) && System.IO.Path.IsPathRooted(stateHome.Trim()))
        {
            return new SlotPlace.Chosen(System.IO.Path.Combine(System.IO.Path.GetFullPath(stateHome.Trim()), "coai", "slots"), SlotPlaceKind.PerUser);
        }

        return string.IsNullOrWhiteSpace(home) || !System.IO.Path.IsPathRooted(home)
            ? new SlotPlace.Refused($"there is no home folder to keep the slot folder in; set {SettingKey} to an absolute path, or {StateHomeKey}")
            : new SlotPlace.Chosen(System.IO.Path.Combine(System.IO.Path.GetFullPath(home), ".local", "state", "coai", "slots"), SlotPlaceKind.PerUser);
    }

    /// <summary>The place and then the folder, judged: <see cref="Place"/> and <see cref="Prepare"/>.</summary>
    public static SlotOpened Open(Func<string, string?> settings, string home, string sharedFolder = SharedFolder) =>
        Place(settings, home, sharedFolder) switch
        {
            SlotPlace.Chosen chosen => Prepare(chosen),
            SlotPlace.Refused refused => new SlotOpened.Refused(refused.Sentence),
            _ => new SlotOpened.Refused("no place"),
        };

    // ---------- the folder ----------

    /// <summary>Makes the per-user or named folder when it is not there (mode 0700, and for each missing parent), then judges it: a real folder, not a link, owned by this user unless it is the shared folder, and not writable by others.</summary>
    public static SlotOpened Prepare(SlotPlace.Chosen place)
    {
        if (!OperatingSystem.IsLinux())
        {
            return new SlotOpened.Refused("the host-level slots need Linux");
        }

        if (place.Kind != SlotPlaceKind.Shared && Made(place.Path) is { Length: > 0 } cannotMake)
        {
            return new SlotOpened.Refused(cannotMake);
        }

        return FolderProblem(place.Path, place.Kind) is { Length: > 0 } problem
            ? new SlotOpened.Refused(problem)
            : new SlotOpened.Ready(new SlotDirectory(place.Path, place.Kind));
    }

    [SupportedOSPlatform("linux")]
    /// <summary>Makes the folder when no entry of that name is there at all (a link, even a dangling one, is an entry: it is judged, never made through).</summary>
    private static string Made(string path)
    {
        try
        {
            // Each missing folder is made with its own mode 0700: the mode of CreateDirectory is the umask's for the folders it makes above the last one.
            foreach (var missing in MissingFrom(path))
            {
                Directory.CreateDirectory(missing, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"{path} cannot be made ({e.GetType().Name}); make it yourself with mode 0700, or set {SettingKey} to a folder you can write";
        }
    }

    /// <summary>The folders to make, the highest first: from the first one of <paramref name="path"/> that is not there. Nothing when an entry of that name is there (a file, a link — even a dangling one — or a folder): it is judged, never made through.</summary>
    private static IEnumerable<string> MissingFrom(string path)
    {
        var missing = new List<string>();
        for (var at = path; at is { Length: > 0 } && !System.IO.Path.Exists(at) && !OwnedPaths.IsLinkIfThere(at); at = System.IO.Path.GetDirectoryName(at))
        {
            missing.Insert(0, at);
        }

        return missing.Count > 0 && (System.IO.Path.Exists(path) || OwnedPaths.IsLinkIfThere(path)) ? [] : missing;
    }

    [SupportedOSPlatform("linux")]
    private static string FolderProblem(string path, SlotPlaceKind kind)
    {
        var read = LinuxStatx.OfPath(path, LinuxStatx.AtSymlinkNoFollow, LinuxStatx.StatxType | LinuxStatx.StatxMode | LinuxStatx.StatxUid);
        if (read is not StatxRead.Read { Status: var status })
        {
            return $"{path} cannot be read (errno {(read as StatxRead.Failed)?.Errno}); make the folder with mode 0700, or set {SettingKey} to one that is there";
        }

        if (status.IsSymbolicLink)
        {
            return $"{path} is a symbolic link; coai never follows one in the slot folder. Remove the link, or set {SettingKey} to a real folder";
        }

        return !status.IsDirectory
            ? $"{path} is not a folder; remove it, or set {SettingKey} to a real folder"
            : OwnerProblem(path, status, kind) is { Length: > 0 } owner ? owner : WritableProblem(path, status, kind);
    }

    private static string OwnerProblem(string path, FileStatus status, SlotPlaceKind kind)
    {
        var me = RegularFiles.EffectiveUid();

        return kind == SlotPlaceKind.Shared || status.OwnerUid == me
            ? string.Empty
            : $"{path} is owned by uid {status.OwnerUid}, not by you (uid {me}); set {SettingKey} to a folder you own, or use {SharedFolder}, which the install makes for every user";
    }

    private static string WritableProblem(string path, FileStatus status, SlotPlaceKind kind)
    {
        var shared = kind == SlotPlaceKind.Shared;
        var forbidden = shared ? 0x2 : 0x12;

        return (status.Permissions & forbidden) == 0
            ? string.Empty
            : $"{path} is writable by {(shared ? "others" : "its group or others")} (mode {Convert.ToString(status.Permissions, 8)}); run chmod {(shared ? "o-w" : "go-w")} on it, so nobody else can put a link or a file in it";
    }

    // ---------- the files ----------

    /// <summary>
    /// A file of the folder, opened without following a link and judged on its descriptor (regular, owned by this user unless the folder is shared, not writable by others). <paramref name="create"/> makes it with the exact mode when it is not there.
    /// A name that is not one of the five is refused, and nothing is made.
    /// </summary>
    public SlotFile OpenFile(string name, bool create)
    {
        if (!IsOwnName(name))
        {
            return new SlotFile.Refused($"'{Shown(name)}' is not a file of the slot folder {Path}; they are heavy-0 to heavy-2, {LockName} and {LedgerName}");
        }

        return OperatingSystem.IsLinux() ? OpenNamed(name, create ? FileOpen.Create : FileOpen.Existing) : new SlotFile.Refused("the host-level slots need Linux");
    }

    internal static bool IsOwnName(string? name) => IsSlotName(name) || name is LockName or LedgerName;

    /// <summary>How <see cref="OpenNamed"/> opens: an existing file only, the file made when it is not there, or a file of a fresh inode (an old one at the name is unlinked first — the ledger's temporary file).</summary>
    internal enum FileOpen
    {
        Existing,
        Create,
        Fresh,
    }

    [SupportedOSPlatform("linux")]
    internal SlotFile OpenNamed(string name, FileOpen how)
    {
        var path = System.IO.Path.Combine(Path, name);
        if (how == FileOpen.Fresh)
        {
            return FreshFile(path);
        }

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var made = how == FileOpen.Existing ? null : Created(path);
            if (made is not null)
            {
                return made;
            }

            var existing = Existing(path);
            if (existing is not SlotFile.Missing || how == FileOpen.Existing)
            {
                return existing;
            }
        }

        return new SlotFile.Refused($"{path} kept appearing and disappearing while it was opened; remove whatever else uses {Path} and try again");
    }

    /// <summary>
    /// A file that is NEW: the old one at the name is unlinked, then the name is made with <c>O_CREAT | O_EXCL</c>. When the name is there again (<c>EEXIST</c>: somebody put a file, or a hard link to a file outside the folder, between the unlink and the create) that file is NEVER opened — it is unlinked
    /// again and the create is tried again, three times in all, then the open is refused (verify E5-M2). A file that was opened by name in that moment could be a file outside the folder, written into without a cut.
    /// </summary>
    [SupportedOSPlatform("linux")]
    private SlotFile FreshFile(string path)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (Unlinked(path) is { Length: > 0 } stuck)
            {
                return new SlotFile.Refused(stuck);
            }

            if (Created(path) is { } made)
            {
                return made;
            }
        }

        return new SlotFile.Refused($"{path} kept being put back while a new file was made at it, so nothing was written; check who else may write in {Path} and remove {path} by hand");
    }

    [SupportedOSPlatform("linux")]
    private static string Unlinked(string path)
    {
        try
        {
            File.Delete(path);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"{path} is left over and cannot be removed ({e.GetType().Name}); remove it by hand";
        }
    }

    /// <summary><c>open(O_CREAT | O_EXCL | O_NOFOLLOW)</c>: made by this open (then its mode is set on the descriptor), or null when a name is there already — a link, even a dangling one, counts as there and is never made through.</summary>
    [SupportedOSPlatform("linux")]
    private SlotFile? Created(string path)
    {
        var fd = Native.Open(path, Native.ReadWrite | Native.Create | Native.Exclusive | Native.OpenFlags, Native.CreateMode);
        if (fd < 0)
        {
            var errno = Marshal.GetLastPInvokeError();

            return errno == Native.Exists ? null
                : errno == Native.NoEntry ? new SlotFile.Refused($"{path} cannot be made: the slot folder {Path} is gone; open it again")
                : Refused(path, errno);
        }

        var handle = new SafeFileHandle(fd, ownsHandle: true);
        try
        {
            File.SetUnixFileMode(handle, FileMode);

            return Judged(path, handle, created: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            handle.Dispose();

            return new SlotFile.Refused($"{path} was made but its mode could not be set ({e.GetType().Name}); remove it and check who may write {Path}");
        }
    }

    [SupportedOSPlatform("linux")]
    private SlotFile Existing(string path)
    {
        var fd = Native.Open(path, Native.ReadWrite | Native.OpenFlags, 0);

        return fd < 0 ? Refused(path, Marshal.GetLastPInvokeError()) : Judged(path, new SafeFileHandle(fd, ownsHandle: true), created: false);
    }

    [SupportedOSPlatform("linux")]
    private SlotFile Judged(string path, SafeFileHandle handle, bool created)
    {
        var problem = DescriptorProblem(path, handle);
        if (problem.Length > 0)
        {
            handle.Dispose();

            return new SlotFile.Refused(problem);
        }

        return new SlotFile.Opened(new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0), created);
    }

    [SupportedOSPlatform("linux")]
    private string DescriptorProblem(string path, SafeFileHandle handle)
    {
        if (LinuxStatx.OfHandle(handle, LinuxStatx.StatxType | LinuxStatx.StatxMode | LinuxStatx.StatxUid | LinuxStatx.StatxNlink) is not StatxRead.Read { Status: var status })
        {
            return $"{path} cannot be judged; remove it and let coai make it again";
        }

        if (!status.IsRegular)
        {
            return $"{path} is not a regular file; remove it and let coai make it again";
        }

        // O_NOFOLLOW does not see a hard link: the file would have another name outside the folder, and the lock, the read and the write would use that file. A file of this folder has one name (verify E5-S3).
        if (status.LinkCount != 1)
        {
            return $"{path} has more than one name ({status.LinkCount} links, a hard link); coai never uses a file that is also somewhere else. Remove it and let coai make it again";
        }

        var me = RegularFiles.EffectiveUid();
        if (!Shared && status.OwnerUid != me)
        {
            return $"{path} is owned by uid {status.OwnerUid}, not by you (uid {me}); remove it, or set {SettingKey} to a folder of your own";
        }

        var who = Shared ? "others" : "its group or others";
        if ((status.Permissions & (Shared ? 0x2 : 0x12)) != 0)
        {
            return $"{path} is writable by {who} (mode {Convert.ToString(status.Permissions, 8)}); remove it and let coai make it again";
        }

        // A lock needs only a descriptor, and a read-only one is enough: a file that others may READ can be held by any local user with no group at all (verify E5-S6). Every group and other bit is refused outside the shared folder, every other bit inside it.
        return (status.Permissions & (Shared ? 0x7 : 0x3F)) == 0
            ? string.Empty
            : $"{path} is readable by {who} (mode {Convert.ToString(status.Permissions, 8)}), and a file that can be opened can be locked, so another user could hold this slot; remove it and let coai make it again";
    }

    /// <summary>What a failed <c>open</c> means. <c>ENOENT</c> is a file that is not there (a missing directory above it is the folder's own refusal); <c>ELOOP</c> is a final link, never followed.</summary>
    private static SlotFile Refused(string path, int errno) => errno switch
    {
        Native.NoEntry => new SlotFile.Missing(),
        Native.TooManyLinks => new SlotFile.Refused($"{path} is a symbolic link, never followed; remove the link and let coai make the file"),
        Native.AccessDenied or Native.NotPermitted => new SlotFile.Refused($"{path} cannot be opened for reading and writing (errno {errno}); it belongs to another user or has the wrong mode, so remove it or set {SettingKey} to a folder of your own"),
        _ => new SlotFile.Refused($"{path} cannot be opened (errno {errno}); remove it and let coai make it again"),
    };

    // ---------- the hold ----------

    /// <summary>
    /// Takes one file exclusively with <c>flock</c> — a slot file, or <c>slots.lock</c> — made if it is not there and opened with no link followed: <see cref="Hold.Taken"/> (the caller closes the stream to let go; the kernel lets go when the holder dies),
    /// <see cref="Hold.Busy"/> when somebody holds it, <see cref="Hold.Unusable"/> (with the refusal in its message) when the file may not be used. It is the take of <see cref="HeldFile"/> on a file this class opened, because <see cref="HeldFile"/> opens by name and
    /// follows a final link — a planted link at a slot name would be opened, and created, outside the folder.
    /// </summary>
    public Hold Take(string name)
    {
        if (name == LedgerName || !IsOwnName(name))
        {
            return new Hold.Unusable(new IOException($"'{Shown(name)}' is not a file that is held; they are heavy-0 to heavy-2 and {LockName}"));
        }

        return OpenFile(name, create: true) switch
        {
            SlotFile.Opened opened => Locked(opened.Stream),
            SlotFile.Refused refused => new Hold.Unusable(new IOException(refused.Sentence)),
            _ => new Hold.Unusable(new IOException($"{System.IO.Path.Combine(Path, name)} is not there and could not be made")),
        };
    }

    /// <summary>What a try of the lock says without keeping it: free, held, or this reader cannot tell. A file that is not there is free.</summary>
    public LockProbe Probe(string name) => Probe(name, out _);

    /// <summary>As <see cref="Probe(string)"/>, and the refusal of the file (the path and the cure) when it may not be used — empty otherwise — so an answer can name it (verify E5-S2).</summary>
    public LockProbe Probe(string name, out string refusal)
    {
        refusal = string.Empty;
        if (name == LedgerName || !IsOwnName(name) || !OperatingSystem.IsLinux())
        {
            return LockProbe.Unknown;
        }

        switch (OpenFile(name, create: false))
        {
            case SlotFile.Refused refused:
                refusal = refused.Sentence;

                return LockProbe.Unknown;
            case SlotFile.Missing:
                return LockProbe.Free;
            case SlotFile.Opened opened:
                using (opened.Stream)
                {
                    return Native.TryLock(opened.Stream.SafeFileHandle) switch
                    {
                        0 => LockProbe.Free,
                        Native.WouldBlock => LockProbe.Held,
                        _ => LockProbe.Unknown,
                    };
                }

            default:
                return LockProbe.Unknown;
        }
    }

    private static Hold Locked(FileStream stream)
    {
        var errno = Native.TryLock(stream.SafeFileHandle);
        if (errno == 0)
        {
            return new Hold.Taken(stream);
        }

        stream.Dispose();

        return errno == Native.WouldBlock ? new Hold.Busy() : new Hold.Unusable(new IOException($"the lock could not be taken (errno {errno})"));
    }

    private static string Shown(string? text) => text is null ? string.Empty : text.Length <= 40 ? text : text[..40] + "…";

    /// <summary>
    /// glibc by coai's one spelling (<c>"libc"</c>). The flags are the Linux ones: <c>O_RDWR</c> 2, <c>O_CREAT</c> 0x40, <c>O_EXCL</c> 0x80, <c>O_NOCTTY</c> 0x100, <c>O_NONBLOCK</c> 0x800, <c>O_CLOEXEC</c> 0x80000 and <c>O_NOFOLLOW</c> 0x20000 on x86-64 (0x8000 on arm64);
    /// <c>LOCK_EX</c> 2, <c>LOCK_NB</c> 4; <c>EPERM</c> 1, <c>ENOENT</c> 2, <c>EACCES</c> 13, <c>EEXIST</c> 17, <c>EWOULDBLOCK</c> 11, <c>ELOOP</c> 40. <c>O_NONBLOCK</c> so that a FIFO planted at a name is not waited on; it is refused by its type.
    /// </summary>
    private static partial class Native
    {
        public const int ReadWrite = 0x2;
        public const int Create = 0x40;
        public const int Exclusive = 0x80;
        public const int CreateMode = 0x180;
        public const int NotPermitted = 1;
        public const int NoEntry = 2;
        public const int WouldBlock = 11;
        public const int AccessDenied = 13;
        public const int Exists = 17;
        public const int TooManyLinks = 40;

        private const int NoCtty = 0x100;
        private const int NonBlock = 0x800;
        private const int CloseOnExec = 0x80000;
        private const int LockExclusive = 2;
        private const int LockNonBlocking = 4;

        /// <summary>No link followed, no controlling terminal, no wait on a FIFO, and the descriptor is not inherited by a child.</summary>
        public static int OpenFlags => NoCtty | NonBlock | CloseOnExec | NoFollow;

        public static int NoFollow => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? 0x8000 : 0x20000;

        /// <summary><c>flock(LOCK_EX | LOCK_NB)</c>: 0 when taken, else the errno.</summary>
        public static int TryLock(SafeFileHandle handle) => Flock(handle, LockExclusive | LockNonBlocking) == 0 ? 0 : Marshal.GetLastPInvokeError();

        [LibraryImport("libc", EntryPoint = "open", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
        internal static partial int Open(string path, int flags, int mode);

        [LibraryImport("libc", EntryPoint = "flock", SetLastError = true)]
        private static partial int Flock(SafeFileHandle handle, int operation);
    }
}
