using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The staging folder of a restore (D16). For a target that does not exist it is <c>&lt;parent&gt;/.coai-restore-&lt;random&gt;/</c> beside it, renamed into the target's place on success. For a target
/// that EXISTS (an empty folder, which is what a folder picker returns, often inside a parent the person may not write to, or a mount point that cannot be renamed or removed) it is
/// <c>&lt;target&gt;/.coai-restore-&lt;random&gt;/</c> INSIDE it, and on success its entries are moved up one by one: the target itself is never renamed, replaced or removed. Ended any
/// other way the staging folder is removed and what was moved up is removed again, so the target is as it was — empty, and still there — and a second try works.
/// </summary>
/// <remarks>
/// A restore that is KILLED (a closed window, a power cut, a kill -9) runs no cleanup, so the staging folder holds a marker the run keeps open and locked for as long as it lives
/// (<see cref="OwnerFile"/>). The next restore into that folder (or beside it) finds the leftover, takes the lock of the marker — which only a dead run has let go — and removes the folder
/// (<see cref="SweepDead"/>); a folder whose marker is still locked belongs to a live run and is left alone, and a folder with no marker was not made by this program and is never touched.
/// </remarks>
internal sealed class BackupRestoreStaging : IDisposable
{
    public const string Prefix = ".coai-restore-";

    /// <summary>The file inside a staging folder that its run holds open and locked while it lives; gone before the folder is put in place.</summary>
    public const string OwnerFile = ".coai-restore-owner";

    private readonly bool _inside;

    private bool _published;

    private FileStream? _owner;

    private BackupRestoreStaging(string path, bool inside, FileStream owner)
    {
        Path = path;
        _inside = inside;
        _owner = owner;
    }

    public string Path { get; }

    /// <summary>A new, empty staging folder for <paramref name="target"/> (inside it when it exists, beside it when it does not), or the sentence that says why none could be made. Nothing is left behind on a refusal.</summary>
    public static (BackupRestoreStaging? Staging, string Why) TryMake(string target)
    {
        var inside = Directory.Exists(target);
        var root = inside ? target : System.IO.Path.GetDirectoryName(target)!;
        try
        {
            var path = System.IO.Path.Combine(root, Prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);

            return (new BackupRestoreStaging(path, inside, Owned(path)), string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"coai cannot make a staging folder in {root} ({e.Message}). Restore into an existing empty folder that you can write to, or into a new folder in a parent that you can write to. Nothing was changed.");
        }
    }

    /// <summary>The marker of a run that lives: created here and kept open with no sharing; a folder is made only together with it, and removed again when the marker cannot be.</summary>
    private static FileStream Owned(string folder)
    {
        try
        {
            return new FileStream(System.IO.Path.Combine(folder, OwnerFile), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GitScratch.DeleteEvenIfReadOnly(folder);

            throw;
        }
    }

    /// <summary>Removes the staging folders that earlier restores left in <paramref name="root"/> and no run holds any more; answers their names. A live run's folder and a folder that is not ours are never touched.</summary>
    public static IReadOnlyList<string> SweepDead(string root)
    {
        List<string> removed = [];
        try
        {
            foreach (var folder in Directory.EnumerateDirectories(root, Prefix + "*").ToList())
            {
                if (IsDead(folder))
                {
                    GitScratch.DeleteEvenIfReadOnly(folder);
                    removed.Add(System.IO.Path.GetFileName(folder));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // What cannot be listed or removed stays; the restore that follows says the folder is not empty.
        }

        return removed;
    }

    /// <summary>Whether the run that made <paramref name="folder"/> is gone: its marker is there and can be locked by us. No marker, or one that is locked, is not dead.</summary>
    private static bool IsDead(string folder)
    {
        var marker = System.IO.Path.Combine(folder, OwnerFile);
        if (!File.Exists(marker))
        {
            return false;
        }

        try
        {
            using var taken = new FileStream(marker, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private void ReleaseOwner()
    {
        var owner = _owner;
        _owner = null;
        if (owner is null)
        {
            return;
        }

        owner.Dispose();
        try
        {
            File.Delete(System.IO.Path.Combine(Path, OwnerFile));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The folder is removed whole by Dispose.
        }
    }

    /// <summary>Puts what was restored in the place of <paramref name="target"/>. The sentence when it could not be; the target is then as it was.</summary>
    public string? Publish(string target, Action<string>? at = null)
    {
        ReleaseOwner();
        try
        {
            if (_inside)
            {
                MoveUp(target, at);
            }
            else
            {
                Directory.Move(Path, target);
            }

            _published = true;

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"The restored folder could not be put in the place of {target}: {e.Message}. Nothing was restored there.";
        }
    }

    /// <summary>Moves each entry of the staging folder into the target; when one cannot be moved, the ones already moved are removed again and the failure goes on.</summary>
    private void MoveUp(string target, Action<string>? at)
    {
        List<string> moved = [];
        try
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(Path).ToList())
            {
                var name = System.IO.Path.GetFileName(entry);
                var destination = System.IO.Path.Combine(target, name);
                Move(entry, destination);
                moved.Add(destination);
                at?.Invoke($"moved:{name}");
            }

            Directory.Delete(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Undo(moved);

            throw;
        }
    }

    private static void Move(string entry, string destination)
    {
        if (Directory.Exists(entry))
        {
            Directory.Move(entry, destination);
        }
        else
        {
            File.Move(entry, destination);
        }
    }

    private static void Undo(List<string> moved)
    {
        foreach (var destination in moved)
        {
            try
            {
                GitScratch.DeleteEntry(destination);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Left for the person to see: the next restore into this folder is refused as not empty, with the folder named.
            }
        }
    }

    public void Dispose()
    {
        ReleaseOwner();
        if (_published)
        {
            return;
        }

        try
        {
            GitScratch.DeleteEvenIfReadOnly(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover staging folder is named by its prefix; the next restore does not touch it.
        }
    }
}
