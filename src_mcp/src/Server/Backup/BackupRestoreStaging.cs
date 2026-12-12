namespace CoaiMcp.Server;

/// <summary>
/// The staging folder of a restore (D16): <c>&lt;parent&gt;/.coai-restore-&lt;random&gt;/</c> beside the target, so the rename into place is on one volume. It is renamed into the
/// target's place on success only; ended any other way it is removed, and the target is as it was, so a second try works.
/// </summary>
internal sealed class BackupRestoreStaging : IDisposable
{
    public const string Prefix = ".coai-restore-";

    private bool _published;

    private BackupRestoreStaging(string path)
    {
        Path = path;
    }

    public string Path { get; }

    /// <summary>A new, empty staging folder beside <paramref name="target"/>.</summary>
    public static BackupRestoreStaging Make(string target)
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(target)!, Prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);

        return new BackupRestoreStaging(path);
    }

    /// <summary>Puts the staging folder in the place of <paramref name="target"/>: a new name, or an empty folder that is replaced. The sentence when it could not be.</summary>
    public string? Publish(string target)
    {
        try
        {
            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: false);
            }

            Directory.Move(Path, target);
            _published = true;

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"The restored folder could not be put in the place of {target}: {e.Message}. Nothing was restored there.";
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
            CoaiMcp.Runners.Files.GitScratch.DeleteEvenIfReadOnly(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover staging folder is named by its prefix; the next restore beside it does not touch it.
        }
    }
}
