namespace CoaiMcp.Server;

/// <summary>
/// Where a backup keeps its LOCAL files: <c>&lt;data&gt;/backup/</c> (D5, D8, D11, D12 of <c>research/PLAN_data_folder_backup.md</c>). Everything here is on the data
/// folder's own disk; nothing here is ever on the backup folder. Pure: it makes no folder.
/// </summary>
internal sealed record BackupLayout(string DataDir)
{
    public const string FolderName = "backup";

    public string Root => Path.Combine(DataDir, FolderName);

    /// <summary>The state of the last runs (<see cref="BackupState"/>); written by the supervisor only.</summary>
    public string State => Path.Combine(Root, "state.json");

    /// <summary>The file a run holds open with <see cref="FileShare.None"/>; the kernel frees it when the process dies.</summary>
    public string Lease => Path.Combine(Root, "lease");

    /// <summary>The id, the home and the volume of this installation's series (<see cref="BackupIdentity"/>).</summary>
    public string Identity => Path.Combine(Root, "identity.json");

    /// <summary>The database snapshot and its compressed copy, during a run.</summary>
    public string Staging => Path.Combine(Root, "staging");

    /// <summary>The staging folder of one run.</summary>
    public string StagingOf(string runId) => Path.Combine(Staging, runId);

    /// <summary>A local copy of each restore point's manifest, so the last one is not read from the share.</summary>
    public string Manifests => Path.Combine(Root, "manifests");

    /// <summary>What each dated folder of the home still holds (E1.S5).</summary>
    public string Holds => Path.Combine(Root, "holds");

    /// <summary>One progress file for each run, written by its worker and read by its supervisor.</summary>
    public string Progress => Path.Combine(Root, "progress");

    /// <summary>One record for each run: the pids and start times of its supervisor and worker, so a later run can tell whether a worker is known dead.</summary>
    public string Runs => Path.Combine(Root, "runs");

    public string ProgressOf(string runId) => Path.Combine(Progress, runId + ".json");

    public string RunOf(string runId) => Path.Combine(Runs, runId + ".json");

    public string ManifestOf(string id) => Path.Combine(Manifests, id + ".json");

    public string HoldsOf(string id) => Path.Combine(Holds, id + ".json");
}
