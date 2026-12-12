using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>
/// The staging folder of a restore (D16). For a target that does not exist it is <c>&lt;parent&gt;/.coai-restore-&lt;random&gt;/</c> beside it, renamed into the target's place on success. For a target
/// that EXISTS (an empty folder, which is what a folder picker returns, often inside a parent the person may not write to, or a mount point that cannot be renamed or removed) it is
/// <c>&lt;target&gt;/.coai-restore-&lt;random&gt;/</c> INSIDE it, and on success its entries are moved up one by one: the target itself is never renamed, replaced or removed. Ended any
/// other way the staging folder is removed and what was moved up is removed again, so the target is as it was — empty, and still there — and a second try works.
/// </summary>
internal sealed class BackupRestoreStaging : IDisposable
{
    public const string Prefix = ".coai-restore-";

    private readonly bool _inside;

    private bool _published;

    private BackupRestoreStaging(string path, bool inside)
    {
        Path = path;
        _inside = inside;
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

            return (new BackupRestoreStaging(path, inside), string.Empty);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return (null, $"coai cannot make a staging folder in {root} ({e.Message}). Restore into an existing empty folder that you can write to, or into a new folder in a parent that you can write to. Nothing was changed.");
        }
    }

    /// <summary>Puts what was restored in the place of <paramref name="target"/>. The sentence when it could not be; the target is then as it was.</summary>
    public string? Publish(string target, Action<string>? at = null)
    {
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
