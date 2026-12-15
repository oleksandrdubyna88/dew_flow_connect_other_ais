using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a test may do at the moments of a run: be told of each step, say who is current, and say which workers are dead.</summary>
/// <param name="At">Called with the name of each step AFTER it ends (<c>folder-checked</c>, <c>cleaned</c>, <c>snapshot</c>, <c>listed</c>, <c>planned</c>, <c>partial-made</c>, <c>copied:N</c>, <c>manifest-written</c>, <c>complete-written</c>, <c>publish-start</c> (after the last check, before the rename), <c>renamed</c>). A test throws from it to stop the run there, or waits in it.</param>
/// <param name="IsCurrent">Whether this run is still the current one; the product reads the run id in <c>state.json</c>.</param>
/// <param name="KnownDead">Whether the worker of an earlier run is known dead; the product asks the operating system.</param>
/// <param name="ReadText">How the worker reads <c>state.json</c> when it asks whether it is current; a test makes it refuse like Windows does. The product reads the file.</param>
internal sealed record BackupWorkerSeams(Action<string>? At = null, Func<bool>? IsCurrent = null, Func<BackupRunning?, bool>? KnownDead = null, BackupCopySeams? Copy = null, Func<string, string>? ReadText = null);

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
/// The worker of a backup run (D5, D8 to D11 of <c>research/PLAN_data_folder_backup.md</c>): the only process that calls the backup folder. It checks the folder (D3),
/// tidies what earlier runs left, snapshots the database, lists the set, copies every file with its proof (<see cref="BackupFileCopy"/>), writes the manifest and
/// <c>complete.json</c> last, and renames its folder. Everything it writes goes into its OWN <c>&lt;id&gt;.partial</c>.
/// </summary>
/// <remarks>
/// <para><b>A late worker cannot touch what later runs use.</b> Before each file, before <c>complete.json</c> and before the rename the worker asks whether it is still the
/// current run (<see cref="BackupWorkerSeams.IsCurrent"/>); one that is not stops, <c>superseded</c>. The check and the write are not one step, so a worker that was blocked
/// in a call on the share and resumes after a new run started can still finish the write it was in — into its own folder, which the new run has already renamed to
/// <c>.quarantine</c> (a handle follows the rename; a path no longer finds the folder). The step between the last check and the rename is closed by a FENCE: a later run
/// that finds this run's folder and cannot know its worker is dead makes a file at the dated name before it does anything else (<see cref="BackupPublisher.Fence"/>), so the rename of a worker that
/// was stopped exactly there fails in the file system, in the same step that would publish, and the worker ends <c>superseded</c>. A rename that was already on its way when the fence was made
/// wins or loses by the file system's own order: a restore point it made is complete and verified, and no later run is told otherwise.</para>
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

        return Publish(options, home, run.Partial, run.Entries, run.Skipped, listing, progress, ct);
    }

    private static async Task<BackupWorkerResult?> Stopped(BackupWorkerOptions options, BackupCopyRun run, BackupPlanItem item, CancellationToken ct) =>
        IsCurrent(options, ct) ? await CopyOne(run, item, ct) : Fail(Superseded, "A newer backup run took over, so this one stopped without writing more.");

    private static async Task<BackupWorkerResult?> CopyOne(BackupCopyRun run, BackupPlanItem item, CancellationToken ct)
    {
        var destination = Path.Combine(run.Partial, "data", item.StoredPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var outcome = await BackupFileCopy.CopyAsync(item.SourceFile, destination, item.AppendOnly, run.Throttle, run.Options.Seams.Copy ?? new BackupCopySeams(), run.Options.SourceRoot, ct);
        run.Record(item, outcome);

        return run.FailureOf(outcome);
    }

    private static BackupWorkerResult Publish(
        BackupWorkerOptions options, string home, string partial, List<BackupManifestEntry> entries, List<BackupSkipped> skipped, BackupListing listing, BackupProgressReporter progress, CancellationToken ct)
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

        return IsCurrent(options, ct) ? Completed(options, home, partial, manifest, hash, entries, ct) : Fail(Superseded, "A newer backup run took over, so this one stopped without publishing.");
    }

    /// <summary><c>complete.json</c> LAST, one more check, the rename; each ends the run <c>superseded</c> when a later run has taken over.</summary>
    private static BackupWorkerResult Completed(BackupWorkerOptions options, string home, string partial, BackupManifest manifest, string hash, List<BackupManifestEntry> entries, CancellationToken ct)
    {
        var complete = BackupPublisher.WriteComplete(partial, manifest, hash, options.Clock.GetUtcNow());
        Step(options, "complete-written");
        if (!IsCurrent(options, ct))
        {
            return Fail(Superseded, "A newer backup run took over, so this one stopped without publishing.");
        }

        Step(options, "publish-start");
        if (!Published(home, options.RunId))
        {
            return Fail(Superseded, "A newer backup run fenced this one, so it could not publish.");
        }

        Step(options, "renamed");
        Afterwards(options, home, manifest);

        return new BackupWorkerResult(true, string.Empty, string.Empty, SuccessOf(manifest, complete, entries));
    }

    /// <summary>The rename that publishes the run; false when a later run had fenced the name (<see cref="BackupPublisher.Fence"/>) — any other refusal is a failure of the run.</summary>
    private static bool Published(string home, string runId)
    {
        try
        {
            BackupPublisher.Publish(home, runId);

            return true;
        }
        catch (IOException) when (BackupPublisher.IsFenced(home, runId))
        {
            return false;
        }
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

    /// <summary>
    /// Whether this run is still the one <c>state.json</c> names. A state file that cannot be read for a moment (the supervisor is replacing it; Windows refuses a reader then) is waited for, not
    /// taken as "another run took over": that would end a good backup <c>superseded</c>. One that stays unreadable for <see cref="StateWait"/> is not this run's (closed, as before).
    /// </summary>
    internal static bool IsCurrent(BackupWorkerOptions options, CancellationToken ct = default) =>
        options.Seams.IsCurrent is { } custom
            ? custom()
            : BackupStateStore.ReadStateSettled(options.Layout, StateWait, ct, options.Seams.ReadText)?.Running?.RunId == options.RunId;

    /// <summary>How long a state file that cannot be read is waited for (the window of every move over a held file).</summary>
    internal static readonly TimeSpan StateWait = CoaiMcp.Runners.Files.AtomicFile.SharingRetry;

    private static void Step(BackupWorkerOptions options, string name) => options.Seams.At?.Invoke(name);

    internal static BackupWorkerResult Fail(string reason, string sentence) => new(false, reason, sentence, null);

    private static BackupWorkerResult Fail(BackupRefusal refusal) => Fail(refusal.Reason, refusal.Sentence);

    private static string Shown(string text) => text.Length <= 300 ? text : text[..300] + "…";
}
