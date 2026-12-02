namespace CoaiMcp.Runners.Collecting;

public sealed partial class GitHistory
{
    /// <summary>
    /// The tree id of a commit — <c>git rev-parse --verify --quiet &lt;commit&gt;^{tree}</c> in the object store of <paramref name="repoPath"/>, never a working tree (epoch 3 E5 s4 t1: the code round's answer names the tree it read). The commit goes through
    /// <see cref="IsCommitish"/>: a name, a short id or an option is refused before any process starts.
    /// </summary>
    public Task<GitAnswer> TreeOfAsync(string repoPath, string commit, CancellationToken ct = default) =>
        IsCommitish(commit)
            ? RunAsync(repoPath, ["rev-parse", "--verify", "--quiet", $"{commit}^{{tree}}"], ct)
            : Refused;
}
