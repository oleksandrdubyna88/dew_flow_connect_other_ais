namespace CoaiMcp.Server;

/// <summary>The lister's notebook for one listing: the files found, what was left out and why, and the first place it could not look into.</summary>
internal sealed class BackupListingBuilder(string dataDir)
{
    private readonly List<BackupListed> files = [];

    private readonly List<BackupLeftOut> left = [];

    private BackupListProblem? problem;

    public string DataDir => dataDir;

    public string PathOf(string relative) => Path.Combine(dataDir, relative.Replace('/', Path.DirectorySeparatorChar));

    public void Found(string relative, long size, bool appendOnly) => files.Add(new BackupListed(relative, size, appendOnly));

    public void LeftOut(string relative, string reason) => left.Add(new BackupLeftOut(relative, reason));

    /// <summary>A place that is there but could not be looked into (no permission, an I/O error). Only the first is kept: it is enough to fail the run with a name.</summary>
    public void CouldNotLook(string relative, string fault) =>
        problem ??= new BackupListProblem(relative, $"The backup could not look into {relative} ({fault}), so it was not made: a folder it cannot read would be missing from the restore point. Fix its permissions or the disk and try again.");

    public BackupListing Done() => new(
        [.. files.OrderBy(file => file.Path, StringComparer.Ordinal)],
        [.. left.OrderBy(item => item.Path, StringComparer.Ordinal)],
        problem);
}
