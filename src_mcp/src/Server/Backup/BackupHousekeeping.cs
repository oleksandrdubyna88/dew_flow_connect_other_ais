using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>
/// What a run does to the folders an earlier run left in the home (D5 of <c>research/PLAN_data_folder_backup.md</c>). It is the worker's job — it is the only
/// process that calls the backup folder — and it runs before the new run writes anything.
/// </summary>
/// <remarks>
/// <para>A <c>.partial</c> folder is removed only when its worker is KNOWN dead: the pid and start time in its run record are gone. A worker that is alive, or that
/// the operating system will not say anything about, may still write into it, so the folder is renamed to <c>&lt;id&gt;.quarantine</c> instead — the late write
/// then lands in a folder nothing reads — or left where it is when the share refuses the rename. A quarantined folder is removed once its worker is known dead, or after
/// <see cref="QuarantineKeeps"/>. Nothing reads or prunes either kind of folder as a backup.</para>
/// <para>A worker that is NOT known dead is also FENCED before its folder is touched: a file is made at its dated name (<see cref="BackupPublisher.Fence"/>), so the rename a stopped worker
/// may still be about to make cannot publish, whether or not the share lets this run rename the folder away. A fence that cannot be made fails the run: nothing is written while an old worker could
/// still publish.</para>
/// <para>Every call here may block on a share: the supervisor's limits end the run, not this unit. A refusal (a share that will not rename) leaves the folder; the next run tries again.</para>
/// </remarks>
internal static class BackupHousekeeping
{
    /// <summary>A quarantined folder whose worker is not known dead goes after this long.</summary>
    public static readonly TimeSpan QuarantineKeeps = TimeSpan.FromDays(7);

    /// <summary>Whether the worker a run record names is gone: its pid is not alive, or the pid now belongs to a process that started at another time.</summary>
    public static bool KnownDead(BackupRunning? run) =>
        run is { WorkerPid: > 0 } && LivenessCheck.Of(new ProcessIdentity(run.WorkerPid, run.WorkerStartedUtc.UtcDateTime)) is Liveness.Gone;

    /// <summary>
    /// Removes the staging folders of OTHER runs, and only a folder whose run is known gone: its worker is known dead, or it was made longer ago than a quarantined folder is
    /// kept (no record, no lease, nobody has claimed it for a week). A worker that is merely slow keeps its folder; each run's snapshot is in a folder of its own, so a late worker can
    /// only ever empty its own.
    /// </summary>
    public static void TidyStaging(BackupLayout layout, string currentRunId, Func<BackupRunning?, bool> knownDead, DateTimeOffset now)
    {
        foreach (var folder in StagingFolders(layout))
        {
            if (IsLeftover(layout, folder, currentRunId, knownDead, now))
            {
                TryDelete(folder);
            }
        }
    }

    /// <summary>The staging folders there are. A staging folder that is not there has none; one that cannot be read is a failure of the run (<c>write-failed</c>), never "none".</summary>
    private static List<string> StagingFolders(BackupLayout layout)
    {
        try
        {
            return [.. Directory.EnumerateDirectories(layout.Staging)];
        }
        catch (DirectoryNotFoundException)
        {
            return [];
        }
    }

    private static bool IsLeftover(BackupLayout layout, string folder, string currentRunId, Func<BackupRunning?, bool> knownDead, DateTimeOffset now)
    {
        var id = Path.GetFileName(folder);

        return id != currentRunId && BackupIds.IsId(id) && (knownDead(BackupStateStore.ReadRun(layout, id)) || Older(id, now, QuarantineKeeps));
    }

    public static void TidyHome(string home, BackupLayout layout, string currentRunId, Func<BackupRunning?, bool> knownDead, DateTimeOffset now)
    {
        TidyFences(home, layout, currentRunId, knownDead, now);
        foreach (var folder in Directory.EnumerateDirectories(home))
        {
            var id = IdToTidy(folder, currentRunId);
            if (id.Length > 0)
            {
                TidyOne(folder, home, id, knownDead(BackupStateStore.ReadRun(layout, id)), currentRunId, now);
            }
        }
    }

    /// <summary>
    /// Removes the fences (D5) of runs that are gone: a fence is a file at a dated name, and it stays while its run's worker may still wake up. It goes when that worker is known dead, or after
    /// <see cref="QuarantineKeeps"/> like a quarantined folder. The fences of THIS pass are made after this sweep, so a fence always lives until the next run.
    /// </summary>
    private static void TidyFences(string home, BackupLayout layout, string currentRunId, Func<BackupRunning?, bool> knownDead, DateTimeOffset now)
    {
        foreach (var file in Directory.EnumerateFiles(home))
        {
            if (IsLeftover(layout, file, currentRunId, knownDead, now))
            {
                TryDeleteFile(file);
            }
        }
    }

    /// <summary>The run id of a folder that is an unfinished or quarantined leftover of another run, or empty for any other folder.</summary>
    private static string IdToTidy(string folder, string currentRunId)
    {
        var name = Path.GetFileName(folder);
        var id = BackupIds.IdOfFolder(name);

        return id.Length == 0 || id == currentRunId || BackupIds.IsId(name) ? string.Empty : id;
    }

    private static void TidyOne(string folder, string home, string id, bool dead, string currentRunId, DateTimeOffset now)
    {
        if (Path.GetFileName(folder).EndsWith(BackupIds.PartialSuffix, StringComparison.Ordinal))
        {
            TidyPartial(folder, home, id, dead, currentRunId);
        }
        else if (dead || Older(id, now, QuarantineKeeps))
        {
            TryDelete(folder);
        }
    }

    private static void TidyPartial(string folder, string home, string id, bool dead, string currentRunId)
    {
        if (dead)
        {
            TryDelete(folder);

            return;
        }

        BackupPublisher.Fence(home, id, currentRunId);
        try
        {
            Directory.Move(folder, Path.Combine(home, BackupIds.Quarantine(id)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The share refuses the rename: the folder stays, and nothing reads it as a backup (it ends in .partial). The next run asks again.
        }
    }

    private static bool Older(string id, DateTimeOffset now, TimeSpan age) => BackupIds.MomentOf(id) is { } moment && now - moment > age;

    private static void TryDeleteFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left for the next run.
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            Runners.Files.GitScratch.DeleteEvenIfReadOnly(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left for the next run.
        }
    }
}
