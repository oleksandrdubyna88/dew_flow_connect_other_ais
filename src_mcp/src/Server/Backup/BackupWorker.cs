using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a test may do at the moments of a run: be told of each step, say who is current, and say which workers are dead.</summary>
/// <param name="At">Called with the name of each step AFTER it ends (<c>folder-checked</c>, <c>cleaned</c>, <c>snapshot</c>, <c>listed</c>, <c>planned</c>, <c>partial-made</c>, <c>copied:N</c>, <c>manifest-written</c>, <c>complete-written</c>, <c>renamed</c>). A test throws from it to stop the run there, or waits in it.</param>
/// <param name="IsCurrent">Whether this run is still the current one; the product reads the run id in <c>state.json</c>.</param>
/// <param name="KnownDead">Whether the worker of an earlier run is known dead; the product asks the operating system.</param>
internal sealed record BackupWorkerSeams(Action<string>? At = null, Func<bool>? IsCurrent = null, Func<BackupRunning?, bool>? KnownDead = null, BackupCopySeams? Copy = null);

/// <summary>What a worker needs: the settings, the run id, a clock and the folder seams.</summary>
internal sealed record BackupWorkerOptions(BackupSettings Settings, string RunId, TimeProvider Clock, BackupFolderSeams Folder, TimeSpan BeatEvery)
{
    public BackupWorkerSeams Seams { get; init; } = new();

    public BackupLayout Layout => new(Settings.DataDir);

    private readonly Lazy<ReadRoot> _sourceRoot = new(() => HandleRead.Trust(Settings.DataDir));

    /// <summary>The data folder as it is when the run first asks (at its start): every file the run reads must be shown to be below THIS real path (code gate, fix 3).</summary>
    public ReadRoot SourceRoot => _sourceRoot.Value;
}

/// <summary>
/// The worker of a backup run (D5, D8 to D11 of <c>todo/PLAN_data_folder_backup.md</c>): the only process that calls the backup folder. It checks the folder (D3),
/// tidies what earlier runs left, snapshots the database, lists the set, copies every file with its proof (<see cref="BackupFileCopy"/>), writes the manifest and
/// <c>complete.json</c> last, and renames its folder. Everything it writes goes into its OWN <c>&lt;id&gt;.partial</c>.
/// </summary>
/// <remarks>
/// <para><b>A late worker cannot touch what later runs use.</b> Before each file, before <c>complete.json</c> and before the rename the worker asks whether it is still the
/// current run (<see cref="BackupWorkerSeams.IsCurrent"/>); one that is not stops, <c>superseded</c>. The check and the write are not one step, so a worker that was blocked
/// in a call on the share and resumes after a new run started can still finish the write it was in — into its own folder, which the new run has already renamed to
/// <c>.quarantine</c> (a handle follows the rename; a path no longer finds the folder). The one window that remains is the rename of <c>.partial</c> to the id itself:
/// a worker that passed its last check, was stopped there, and resumes before the next run quarantined its folder publishes a COMPLETE, verified restore point of its own
/// state, which is harmless (known limit, <c>module_server.md</c>).</para>
/// <para><b>Failures are values.</b> A refused folder, a copy that would not read back, a disk that refused a write: each is a <see cref="BackupWorkerResult"/> with one of D14's words.
/// Cancellation is not a result: the supervisor that cancelled has its own answer.</para>
/// </remarks>
internal static class BackupWorker
{
    public const string WriteFailed = "write-failed";

    public const string Superseded = "superseded";

    public static async Task<BackupWorkerResult> RunAsync(BackupWorkerOptions options, CancellationToken ct)
    {
        using var progress = new BackupProgressReporter(options.Layout, options.RunId, options.Clock, options.BeatEvery);
        progress.Begin();
        BackupWorkerResult result;
        try
        {
            result = await Guarded(options, progress, ct);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = Fail(WriteFailed, $"The backup could not be written: {Shown(e.Message)}. Nothing was marked complete; the next backup tries again.");
        }
        finally
        {
            BackupDatabasePack.Discard(options.Layout.StagingOf(options.RunId));
        }

        progress.Finish(result);

        return result;
    }

    private static async Task<BackupWorkerResult> Guarded(BackupWorkerOptions options, BackupProgressReporter progress, CancellationToken ct)
    {
        var settings = options.Settings;
        var layout = options.Layout;
        _ = options.SourceRoot;
        progress.Phase("checking");
        var guarded = await BackupHomeGuard.CheckAsync(settings, layout, options.Folder, ct);
        if (guarded is not BackupGuarded.Ready ready)
        {
            return Fail(((BackupGuarded.Refused)guarded).Refusal);
        }

        Step(options, "folder-checked");
        progress.Phase("tidying");
        BackupHousekeeping.TidyHome(ready.Home, layout, options.RunId, options.Seams.KnownDead ?? BackupHousekeeping.KnownDead, options.Clock.GetUtcNow());
        BackupHousekeeping.TidyStaging(layout, options.RunId, options.Seams.KnownDead ?? BackupHousekeeping.KnownDead, options.Clock.GetUtcNow());
        Step(options, "cleaned");

        progress.Phase("snapshot");
        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(settings.DataDir, BackupDatabasePack.PlainName), layout.StagingOf(options.RunId), progress.AddBytes);
        if (refusal is not null)
        {
            return Fail(refusal.Reason, refusal.Sentence);
        }

        Step(options, "snapshot");
        progress.Phase("listing");
        var listing = BackupFileLister.List(settings.DataDir);
        Step(options, "listed");
        var previous = BackupPrevious.Newest(layout, ready.Home);
        var plan = BackupPlanner.Make(settings.DataDir, options.SourceRoot, listing, packed, previous, entry => BackupPrevious.BytesAreInTheHome(layout, ready.Home, entry), progress.AddBytes);
        Step(options, "planned");

        return await Copying(options, ready.Home, plan, listing, progress, ct);
    }

    private static async Task<BackupWorkerResult> Copying(
        BackupWorkerOptions options, string home, BackupPlan plan, BackupListing listing, BackupProgressReporter progress, CancellationToken ct)
    {
        var partial = Path.Combine(home, BackupIds.Partial(options.RunId));
        progress.Phase("copying");
        Directory.CreateDirectory(Path.Combine(partial, "data"));
        Step(options, "partial-made");
        var throttle = new BackupThrottle(options.Settings.MaxKbps, options.Clock, progress.AddBytes);
        var entries = new List<BackupManifestEntry>(plan.Carried);
        var skipped = new List<BackupSkipped>();
        for (var at = 0; at < plan.ToCopy.Count; at++)
        {
            ct.ThrowIfCancellationRequested();
            if (!IsCurrent(options))
            {
                return Fail(Superseded, "A newer backup run took over, so this one stopped without writing more.");
            }

            var failure = await CopyOne(options, partial, plan.ToCopy[at], plan.Fallbacks, throttle, entries, skipped, progress, ct);
            if (failure is not null)
            {
                return failure;
            }

            Step(options, $"copied:{at + 1}");
        }

        return Publish(options, home, partial, entries, skipped, listing, progress);
    }

    private static async Task<BackupWorkerResult?> CopyOne(
        BackupWorkerOptions options, string partial, BackupPlanItem item, IReadOnlyDictionary<string, BackupManifestEntry> fallbacks, BackupThrottle throttle, List<BackupManifestEntry> entries, List<BackupSkipped> skipped, BackupProgressReporter progress, CancellationToken ct)
    {
        var destination = Path.Combine(partial, "data", item.StoredPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var outcome = await BackupFileCopy.CopyAsync(item.SourceFile, destination, item.AppendOnly, throttle, options.Seams.Copy ?? new BackupCopySeams(), options.SourceRoot, ct);
        switch (outcome)
        {
            case FileCopyOutcome.Stored stored:
                entries.Add(EntryOf(item, stored, options.RunId));
                progress.FileDone();

                return null;
            case FileCopyOutcome.NotStored notStored:
                if (fallbacks.TryGetValue(item.Path, out var earlier))
                {
                    entries.Add(earlier); // it never held still this time: the restore point keeps the copy it had
                }
                else
                {
                    skipped.Add(new BackupSkipped(item.Path, notStored.Reason));
                }

                return null;
            case FileCopyOutcome.VerifyFailed failed:
                return Fail(failed.Reason, failed.Sentence);
            case FileCopyOutcome.Redirected redirected:
                return Fail(redirected.Reason, redirected.Sentence);
            default:
                return null; // vanished since the list was made: not in this restore point, and no failure
        }
    }

    private static BackupManifestEntry EntryOf(BackupPlanItem item, FileCopyOutcome.Stored stored, string runId) =>
        item.Database is { Encoding: not null } database
            ? new BackupManifestEntry(item.Path, stored.Bytes, stored.Sha256, runId, database.Encoding, database.PlainSha256, database.PlainSize)
            : new BackupManifestEntry(item.Path, stored.Bytes, stored.Sha256, runId, ChangedWhileRead: stored.ChangedWhileRead);

    private static BackupWorkerResult Publish(
        BackupWorkerOptions options, string home, string partial, List<BackupManifestEntry> entries, List<BackupSkipped> skipped, BackupListing listing, BackupProgressReporter progress)
    {
        progress.Phase("publishing");
        var started = BackupIds.MomentOf(options.RunId) ?? options.Clock.GetUtcNow();
        var manifest = new BackupManifest(
            BackupManifest.CurrentFormat,
            options.RunId,
            started,
            [.. entries.OrderBy(entry => entry.Path, StringComparer.Ordinal)],
            skipped,
            listing.LeftOut);
        var hash = BackupPublisher.WriteManifest(partial, manifest);
        Step(options, "manifest-written");
        if (!IsCurrent(options))
        {
            return Fail(Superseded, "A newer backup run took over, so this one stopped without publishing.");
        }

        var complete = BackupPublisher.WriteComplete(partial, manifest, hash, options.Clock.GetUtcNow());
        Step(options, "complete-written");
        if (!IsCurrent(options))
        {
            return Fail(Superseded, "A newer backup run took over, so this one stopped without publishing.");
        }

        BackupPublisher.Publish(home, options.RunId);
        Step(options, "renamed");
        Afterwards(options, home, manifest);

        return new BackupWorkerResult(true, string.Empty, string.Empty, SuccessOf(manifest, complete, entries));
    }

    /// <summary>
    /// After the rename the restore point exists whatever happens next: the local copy of its manifest and its holds file (D11, D12), then the prune (D12). A local disk or a
    /// share that refuses any of it does not turn a complete backup into a failed one; the next run does it again.
    /// </summary>
    private static void Afterwards(BackupWorkerOptions options, string home, BackupManifest manifest)
    {
        var layout = options.Layout;
        try
        {
            BackupPrevious.SaveLocal(layout, manifest.Id, BackupStateStore.ManifestText(manifest));
            BackupHolds.Write(layout, manifest.Id, BackupHolds.OfManifest(manifest, manifest.Id));
            Step(options, "local-saved");
            BackupRetention.Prune(layout, home, options.Clock, name => Step(options, name));
            Step(options, "pruned");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The restore point is complete; a later run saves and prunes again.
        }
    }

    private static BackupSuccess SuccessOf(BackupManifest manifest, BackupComplete complete, List<BackupManifestEntry> entries) =>
        new(manifest.Id, manifest.StartedUtc, complete.EndedUtc, complete.Files, complete.Bytes, complete.CopiedFiles, complete.CopiedBytes, entries.FirstOrDefault(e => e.Path == "coai.db")?.Encoding ?? "none");

    private static bool IsCurrent(BackupWorkerOptions options) =>
        options.Seams.IsCurrent is { } custom
            ? custom()
            : BackupStateStore.ReadState(options.Layout).Running?.RunId == options.RunId;

    private static void Step(BackupWorkerOptions options, string name) => options.Seams.At?.Invoke(name);

    private static BackupWorkerResult Fail(string reason, string sentence) => new(false, reason, sentence, null);

    private static BackupWorkerResult Fail(BackupRefusal refusal) => Fail(refusal.Reason, refusal.Sentence);

    private static string Shown(string text) => text.Length <= 300 ? text : text[..300] + "…";
}
