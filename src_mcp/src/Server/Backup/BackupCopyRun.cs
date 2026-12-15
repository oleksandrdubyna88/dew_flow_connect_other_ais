namespace CoaiMcp.Server;

/// <summary>
/// What one run collects while it copies: the entries of its manifest, the files it skipped, and the folders and counters it copies with. The worker asks it to record what each copy
/// came to, so the decision of what a copy's end means is made here once.
/// </summary>
internal sealed class BackupCopyRun
{
    private readonly string home;

    private readonly IReadOnlyDictionary<string, BackupManifestEntry> fallbacks;

    private readonly BackupProgressReporter progress;

    private BackupCopyRun(BackupWorkerOptions options, string home, string partial, BackupPlan plan, BackupProgressReporter progress)
    {
        Options = options;
        Partial = partial;
        this.home = home;
        this.progress = progress;
        fallbacks = plan.Fallbacks;
        Throttle = new BackupThrottle(options.Settings.MaxKbps, options.Clock, progress.AddBytes);
        Entries = [.. plan.Carried];
    }

    public BackupWorkerOptions Options { get; }

    public string Partial { get; }

    public BackupThrottle Throttle { get; }

    public List<BackupManifestEntry> Entries { get; }

    public List<BackupSkipped> Skipped { get; } = [];

    public static BackupCopyRun Begin(BackupWorkerOptions options, string home, BackupPlan plan, BackupProgressReporter progress)
    {
        var partial = Path.Combine(home, BackupIds.Partial(options.RunId));
        progress.Phase("copying");
        Directory.CreateDirectory(Path.Combine(partial, "data"));

        return new BackupCopyRun(options, home, partial, plan, progress);
    }

    /// <summary>Puts the end of one copy where it belongs: a stored file is an entry; one that never held still keeps the copy it had, if the home still holds that, else is skipped by name.</summary>
    public void Record(BackupPlanItem item, FileCopyOutcome outcome)
    {
        if (outcome is FileCopyOutcome.Stored stored)
        {
            Entries.Add(EntryOf(item, stored));
            progress.FileDone();
        }
        else if (outcome is FileCopyOutcome.NotStored notStored)
        {
            NeverSettled(item, notStored);
        }
    }

    /// <summary>The failure a copy's end is, or null: a file that would not read back, or one that was not the listed file. A file that vanished is no failure.</summary>
    public BackupWorkerResult? FailureOf(FileCopyOutcome outcome) =>
        outcome is FileCopyOutcome.VerifyFailed failed ? BackupWorker.Fail(failed.Reason, failed.Sentence)
        : outcome is FileCopyOutcome.Redirected redirected ? BackupWorker.Fail(redirected.Reason, redirected.Sentence)
        : null;

    private void NeverSettled(BackupPlanItem item, FileCopyOutcome.NotStored notStored)
    {
        if (fallbacks.TryGetValue(item.Path, out var earlier) && BackupPrevious.BytesAreInTheHome(Options.Layout, home, earlier))
        {
            Entries.Add(earlier); // it never held still this time: the restore point keeps the copy it had
        }
        else
        {
            Skipped.Add(new BackupSkipped(item.Path, notStored.Reason));
        }
    }

    private BackupManifestEntry EntryOf(BackupPlanItem item, FileCopyOutcome.Stored stored) =>
        item.Database is { Encoding: not null } database
            ? new BackupManifestEntry(item.Path, stored.Bytes, stored.Sha256, Options.RunId, database.Encoding, database.PlainSha256, database.PlainSize)
            : new BackupManifestEntry(item.Path, stored.Bytes, stored.Sha256, Options.RunId, ChangedWhileRead: stored.ChangedWhileRead);
}
