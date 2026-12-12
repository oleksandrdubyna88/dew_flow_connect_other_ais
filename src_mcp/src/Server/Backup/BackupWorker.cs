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

    /// <summary>A folder of the data folder that is there but could not be looked into: the run fails with this word instead of leaving it out of the restore point.</summary>
    public const string SourceUnreadable = "source-unreadable";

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
        _ = options.SourceRoot;
        progress.Phase("checking");
        var guarded = await BackupHomeGuard.CheckAsync(options.Settings, options.Layout, options.Folder, ct);
        if (guarded is not BackupGuarded.Ready ready)
        {
            return Fail(((BackupGuarded.Refused)guarded).Refusal);
        }

        Step(options, "folder-checked");
        Tidy(options, progress, ready.Home);
        var prepared = Prepare(options, progress, ready.Home);

        return prepared.Failure ?? await Copying(options, ready.Home, prepared.Plan!, prepared.Listing!, progress, ct);
    }

    private static void Tidy(BackupWorkerOptions options, BackupProgressReporter progress, string home)
    {
        progress.Phase("tidying");
        var dead = options.Seams.KnownDead ?? BackupHousekeeping.KnownDead;
        BackupHousekeeping.TidyHome(home, options.Layout, options.RunId, dead, options.Clock.GetUtcNow());
        BackupHousekeeping.TidyStaging(options.Layout, options.RunId, dead, options.Clock.GetUtcNow());
        Step(options, "cleaned");
    }

    /// <summary>What the run goes on with after the checks: the plan and the listing it came from, or the failure that ended it (the snapshot refused, or a folder of the set that could not be looked into).</summary>
    private sealed record Prepared(BackupPlan? Plan, BackupListing? Listing, BackupWorkerResult? Failure);

    private static Prepared Prepare(BackupWorkerOptions options, BackupProgressReporter progress, string home)
    {
        var settings = options.Settings;
        var layout = options.Layout;
        progress.Phase("snapshot");
        var (packed, refusal) = BackupDatabasePack.Pack(Path.Combine(settings.DataDir, BackupDatabasePack.PlainName), layout.StagingOf(options.RunId), progress.AddBytes);
        if (refusal is not null)
        {
            return new Prepared(null, null, Fail(refusal.Reason, refusal.Sentence));
        }

        Step(options, "snapshot");
        progress.Phase("listing");
        var listing = BackupFileLister.List(settings.DataDir);
        if (listing.Problem is { } problem)
        {
            return new Prepared(null, null, Fail(SourceUnreadable, problem.Sentence));
        }

        Step(options, "listed");
        var previous = BackupPrevious.Newest(layout, home);
        var plan = BackupPlanner.Make(settings.DataDir, options.SourceRoot, listing, packed, previous, entries => BackupPrevious.PresentInHome(layout, home, entries), progress.AddBytes);
        Step(options, "planned");

        return new Prepared(plan, listing, null);
    }

    private static async Task<BackupWorkerResult> Copying(
        BackupWorkerOptions options, string home, BackupPlan plan, BackupListing listing, BackupProgressReporter progress, CancellationToken ct)
    {
        var run = BackupCopyRun.Begin(options, home, plan, progress);
        Step(options, "partial-made");
        for (var at = 0; at < plan.ToCopy.Count; at++)
        {
            ct.ThrowIfCancellationRequested();
            if (await Stopped(options, run, plan.ToCopy[at], ct) is { } failure)
            {
                return failure;
            }

            Step(options, $"copied:{at + 1}");
        }

        return Publish(options, home, run.Partial, run.Entries, run.Skipped, listing, progress);
    }

    private static async Task<BackupWorkerResult?> Stopped(BackupWorkerOptions options, BackupCopyRun run, BackupPlanItem item, CancellationToken ct) =>
        IsCurrent(options) ? await CopyOne(run, item, ct) : Fail(Superseded, "A newer backup run took over, so this one stopped without writing more.");

    private static async Task<BackupWorkerResult?> CopyOne(BackupCopyRun run, BackupPlanItem item, CancellationToken ct)
    {
        var destination = Path.Combine(run.Partial, "data", item.StoredPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var outcome = await BackupFileCopy.CopyAsync(item.SourceFile, destination, item.AppendOnly, run.Throttle, run.Options.Seams.Copy ?? new BackupCopySeams(), run.Options.SourceRoot, ct);
        run.Record(item, outcome);

        return run.FailureOf(outcome);
    }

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

    internal static BackupWorkerResult Fail(string reason, string sentence) => new(false, reason, sentence, null);

    private static BackupWorkerResult Fail(BackupRefusal refusal) => Fail(refusal.Reason, refusal.Sentence);

    private static string Shown(string text) => text.Length <= 300 ? text : text[..300] + "…";
}
