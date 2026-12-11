using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Server;

/// <summary>
/// What a run does to the folders an earlier run left in the home (D5 of <c>todo/PLAN_data_folder_backup.md</c>). It is the worker's job — it is the only
/// process that calls the backup folder — and it runs before the new run writes anything.
/// </summary>
/// <remarks>
/// <para>A <c>.partial</c> folder is removed only when its worker is KNOWN dead: the pid and start time in its run record are gone. A worker that is alive, or that
/// the operating system will not say anything about, may still write into it, so the folder is renamed to <c>&lt;id&gt;.quarantine</c> instead — the late write
/// then lands in a folder nothing reads — or left where it is when the share refuses the rename. A quarantined folder is removed once its worker is known dead, or after
/// <see cref="QuarantineKeeps"/>. Nothing reads or prunes either kind of folder as a backup.</para>
/// <para>Every call here may block on a share: the supervisor's limits end the run, not this unit. A refusal (a share that will not rename) leaves the folder; the next run tries again.</para>
/// </remarks>
internal static class BackupHousekeeping
{
    /// <summary>A quarantined folder whose worker is not known dead goes after this long.</summary>
    public static readonly TimeSpan QuarantineKeeps = TimeSpan.FromDays(7);

    /// <summary>Whether the worker a run record names is gone: its pid is not alive, or the pid now belongs to a process that started at another time.</summary>
    public static bool KnownDead(BackupRunning? run) =>
        run is { WorkerPid: > 0 } && LivenessCheck.Of(new ProcessIdentity(run.WorkerPid, run.WorkerStartedUtc.UtcDateTime)) is Liveness.Gone;

    public static void TidyHome(string home, BackupLayout layout, string currentRunId, Func<BackupRunning?, bool> knownDead, DateTimeOffset now)
    {
        foreach (var folder in Directory.EnumerateDirectories(home))
        {
            var name = Path.GetFileName(folder);
            var id = BackupIds.IdOfFolder(name);
            if (id.Length == 0 || id == currentRunId || BackupIds.IsId(name))
            {
                continue;
            }

            var dead = knownDead(BackupStateStore.ReadRun(layout, id));
            if (name.EndsWith(BackupIds.PartialSuffix, StringComparison.Ordinal))
            {
                TidyPartial(folder, home, id, dead);
            }
            else if (dead || Older(id, now, QuarantineKeeps))
            {
                TryDelete(folder);
            }
        }
    }

    private static void TidyPartial(string folder, string home, string id, bool dead)
    {
        if (dead)
        {
            TryDelete(folder);

            return;
        }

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
