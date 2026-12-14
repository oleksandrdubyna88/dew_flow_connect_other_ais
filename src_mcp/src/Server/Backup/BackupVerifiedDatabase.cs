using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// <c>coai.db</c> opened the way every other source file of a run is (<see cref="HandleRead.Open"/>: no link at the file, a regular file, the handle's own real path checked), and
/// held open while SQLite opens the same path for itself, so what SQLite reads can be shown to be the file that was verified (code gate of E2, fix 7). SQLite opens by path and follows
/// a link; without this a <c>coai.db</c> swapped for a link to another valid database passes the snapshot's own integrity check and is copied.
/// </summary>
/// <remarks>
/// <para><b>Linux.</b> After SQLite has opened its connection, a second descriptor of this process must name the verified handle's final path (<see cref="HandleRead.DescriptorsNaming"/>).
/// A file replaced after the check leaves the verified handle naming a path that is now gone or moved, so no second descriptor names it and the run refuses
/// <see cref="BackupReasons.SourceRedirected"/>.</para>
/// <para><b>macOS.</b> A descriptor cannot be named there, so after SQLite has opened its connection the path is looked at once more, without following a link, and must still be the file the verified handle holds
/// (device and inode, <see cref="HandleRead.NamesTheHeldFile"/>): a path swapped for a link to another database names that database's identity and the run refuses <see cref="BackupReasons.SourceRedirected"/>.</para>
/// <para><b>Windows: a known limit.</b> The check there is the open before SQLite's (a link at the file or a folder above it is refused), and a swap in the instant between that open
/// and SQLite's is not detected: SQLite takes a path and its own handle cannot be named from here. The snapshot's integrity check and the manifest's plain hash still cover a file that is no database.</para>
/// </remarks>
internal sealed class BackupVerifiedDatabase : IDisposable
{
    private readonly FileStream handle;

    private readonly string finalPath;

    private readonly string databaseFile;

    private BackupVerifiedDatabase(FileStream handle, string databaseFile)
    {
        this.handle = handle;
        this.databaseFile = databaseFile;
        finalPath = HandleRead.FinalPathOf(handle.SafeFileHandle);
    }

    public static BackupSnapshotRefusal Redirected(string detail) =>
        new(BackupReasons.SourceRedirected, $"The database was not backed up: coai.db is not the file that was checked ({detail}). The next backup tries again.");

    /// <summary>The held, verified file; null when there is no database; a refusal when a link or a non-file stands in its place.</summary>
    public static (BackupVerifiedDatabase? Held, BackupSnapshotRefusal? Refusal) Open(string databaseFile)
    {
        var root = HandleRead.Trust(Path.GetDirectoryName(databaseFile)!);

        return HandleRead.Open(root, Path.GetFileName(databaseFile), StringComparison.Ordinal, FileShare.ReadWrite | FileShare.Delete) switch
        {
            HandleOpen.Opened opened => (new BackupVerifiedDatabase(opened.Stream, databaseFile), null),
            HandleOpen.Refused refused => (null, Redirected(refused.Reason)),
            _ => (null, null),
        };
    }

    /// <summary>Whether the connection SQLite opened is on the file that was verified. True where this platform cannot say (Windows; see the remarks).</summary>
    public bool SqliteHasIt() =>
        OperatingSystem.IsLinux() ? finalPath.Length > 0 && HandleRead.DescriptorsNaming(finalPath) >= 2
        : !OperatingSystem.IsMacOS() || HandleRead.NamesTheHeldFile(handle.SafeFileHandle, databaseFile);

    public void Dispose() => handle.Dispose();
}
