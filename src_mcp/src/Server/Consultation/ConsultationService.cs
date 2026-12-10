using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Context;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>Whether a new consultation could be had right now, and if not, the sentence the tool refuses with.</summary>
/// <param name="Available">A consultant is configured, resolvable and runnable for this caller.</param>
/// <param name="Reason">Empty when available; otherwise exactly the refusal <c>consult</c> would answer.</param>
public sealed record ConsultPreflight(bool Available, string Reason);

/// <summary>
/// The `consult` tool's whole flow: who is calling, which consultant they get, the record, the caps,
/// the lock, the snapshot, the launch, the snapshot again, the fence — and a sentence for every way it
/// can refuse, decided BEFORE anything is launched wherever the fact is ours to know.
/// </summary>
/// <remarks>
/// A collaborator of <see cref="PanelService"/> rather than three hundred more lines in it: the file
/// was already past the family's ceiling, and a consultation shares none of the round machine.
/// </remarks>
public sealed class ConsultationService(
    PanelSettings settings,
    IProcessLauncher launcher,
    ReviewerExecutor executor,
    ContextAssembler context,
    RolePrompts prompts,
    UsageLedger ledger,
    Serilog.ILogger log,
    Func<string, string?> env,
    Noticing noticing,
    // The vault, for the one kind of consultant that authenticates with a key (ConsultantTurnInputs.TakesAKey).
    VaultKeys keys)
{
    public const string PromptId = "consult";

    private readonly FilesystemInvariant _invariant = new(launcher);
    private readonly ConsultationStore _store = new(
        settings.DataDir,
        problem => log.Warning("consultations: {Problem}", problem),
        // Every state change reaches the log, and none of them can fail because of it: the record
        // file is the source of truth and `Projection` swallows a database that is locked or full.
        // A consultation must never refuse somebody who is stuck over a view of itself.
        record => Project(settings, log, record));
    private readonly ConsultCallCounter _counter = new(settings.DataDir);
    private readonly ConsultHealthStore _health = new(settings.DataDir, problem => log.Warning("{Problem}", problem));
    private readonly ConsultCheckSweeper _checks = new(settings.DataDir, Path.GetTempPath(), DateTime.UtcNow);

    /// <summary>Where a consultant that must not stand in the checkout stands — a conversation's folder and its one snapshot (D6, D17).</summary>
    private readonly ConsultantPlaces _places = new(
        settings.ConsultantHomesRoot, ConversationFolder.StoreOf(settings.DataDir), launcher, note => log.Information("consultations: {Note}", note));

    /// <summary>What the home sweep is given (D20): the homes root, this store as an owner, its records, the clock, the window.</summary>
    private HomeSweepInputs HomeSweep() =>
        new(settings.ConsultantHomesRoot, ConversationFolder.StoreOf(settings.DataDir), _store.Read, DateTime.UtcNow, settings.ConsultIdle);

    /// <summary>
    /// One turn (<see cref="ConsultationTurnRunner"/>) — built on first use, since a primary constructor's field initialisers cannot
    /// reach the store, the counter and the health store above. It ends in a <see cref="TurnOutcome"/>; <see cref="Reply"/> writes the answer.
    /// </summary>
    private ConsultationTurnRunner Turns => field ??= new(
        settings, launcher, executor, prompts, ledger, log, keys, _store, _health, _places, _invariant,
        new ConsultationFailedTurns(_store, _counter, _health, ledger, settings.DataDir, log), () => AnswerSchema);

    /// <summary>
    /// The answer schema, on disk once — the first time a consultation needs it — rather than on every launch.
    /// </summary>
    /// <remarks>
    /// <para>Its own directory, never <c>consultations/</c>: that one holds a file per consultation keyed
    /// by id, and story 2's live check found this schema being read back as a record with no id.</para>
    /// <para><b>Provisioned when first asked, not when this service is built</b> (research/PLAN_paths_per_side.md E5.7, D3):
    /// <c>--providers</c> builds this service only to READ the providers' health, and a field initialiser that wrote
    /// <c>schemas/</c> made a NAMED data directory that was missing — the one condition the extension reports.</para>
    /// </remarks>
    private ConsultSchemaFile.Provisioned AnswerSchema => field ??= Provision(settings, log);

    /// <summary>
    /// The projection, as a static so the field initialiser above can reach it.
    /// </summary>
    /// <remarks>
    /// A primary constructor's parameters are in scope for initialisers, but <c>this</c> is not — so
    /// the store, which is itself a field, cannot be handed a lambda that touches another field. It
    /// opens its own <see cref="Store.Projection"/> per write, which is what that type does anyway:
    /// the database is opened, written and closed per projection, never held.
    /// </remarks>
    private static void Project(PanelSettings settings, Serilog.ILogger log, ConsultationRecord record) =>
        new Store.Projection(settings.DataDir, log)
            .Write(db => db.RecordConsultation(ConsultationRows.From(record)), "the consultation");

    private static ConsultSchemaFile.Provisioned Provision(PanelSettings settings, Serilog.ILogger log)
    {
        var provisioned = ConsultSchemaFile.Ensure(Path.Combine(settings.DataDir, "schemas"));
        if (!provisioned.Ready)
        {
            // Said WHERE it happened, at startup, rather than surfacing minutes later as a child
            // process complaining about a missing file. It does not stop the service: one route of
            // four needs this, and a consultation on codex must not be prevented by a directory the
            // local engine would have used.
            log.Warning("consultations: {Problem}", provisioned.Problem);
        }

        return provisioned;
    }

    public ConsultationStore Store => _store;

    /// <summary>
    /// This caller's consultations still open in a checkout, newest first — what `status` reports.
    /// </summary>
    /// <remarks>
    /// <para>Re-orientation, which is what <c>status</c> is for, pointed at the one thing a compacted
    /// conversation loses that costs money: the <c>consultationId</c> its first reply carried. Without
    /// it a follow-up opens a SECOND consultation — the working tree collected again, a model that has
    /// already answered asked from scratch, the caller's own budget spent twice.</para>
    /// <para>Filtered by CALLER as well as by repository. A consultation another session opened is not
    /// this one's to resume — <see cref="ConsultationRules"/> refuses a follow-up whose caller differs
    /// — so listing it would offer an id that comes back as a refusal. (gemini, plan round.)</para>
    /// <para>Compared as a resolved PATH rather than as text, because the caller's spelling of a
    /// checkout is not the server's: the tool resolves <c>repoPath</c> to the repository's top level
    /// and the record holds that, so a call made from a subdirectory would match nothing.</para>
    /// </remarks>
    public IReadOnlyList<OpenConsultation> OpenIn(string repoPath)
    {
        var caller = CallerOf(repoPath);

        return [.. _store.All()
            .Where(record => !record.IsOver
                && string.Equals(record.Caller, caller, StringComparison.Ordinal)
                && SamePath(record.RepoPath, repoPath))
            .OrderByDescending(record => record.StartedUtc, StringComparer.Ordinal)
            .Select(record => new OpenConsultation(
                record.Id,
                record.Kind,
                record.Vendor,
                record.Model,
                record.Status,
                record.Branch,
                record.Turns.Count,
                record.MaxTurns,
                record.StartedUtc,
                record.Alert))];
    }

    /// <summary>
    /// Records how a consultation ENDED, and answers a sentence either way.
    /// </summary>
    /// <remarks>
    /// <para>The verb the surface never had. Before it, a consultation lapsed: nine tools and none of
    /// them ended one, so it sat at <c>open</c> until a sweep took it, and `Reason` said why it
    /// stopped rather than whether it worked. (issue #309.)</para>
    /// <para><b>Under the same lock as a turn</b>, for the same reason: a close that read the record
    /// outside it could overwrite an answer being written at that moment.</para>
    /// <para><b>A repeat writes nothing.</b> <see cref="ConsultationClosing.Writes"/> decides that
    /// separately from the refusal, because a retry whose reply was lost must succeed — and a second
    /// <c>EndedUtc</c> would move the moment the consultation ended to whenever the network failed.</para>
    /// </remarks>
    /// <param name="byPerson">
    /// The panel's own door, which is not subject to the caller check. It reaches here through a
    /// one-shot CLI mode on the person's own machine against their own data directory — a stronger
    /// position than another AI's, not a weaker one — and the record keeps the difference.
    /// </param>
    public async Task<string> CloseAsync(string repoPath, string consultationId, string outcome, string note, bool byPerson, CancellationToken ct = default)
    {
        var repo = repoPath.Trim();
        var id = consultationId.Trim();
        if (!ConsultationStore.IsWellFormedId(id))
        {
            return Error($"'{id}' is not a consultation id");
        }

        // WHICH consultation, before which lock. This read is outside the lock and nothing is
        // decided from it: it answers one question — which checkout does this consultation belong to
        // — and everything below runs against the re-read under that checkout's own lock.
        var found = _store.Read(id);
        if (found is null)
        {
            return Error($"no consultation {id} — it may have been swept after {ConsultationStore.Retention.TotalDays:0} days");
        }

        // THE SUPPLIED PATH IS CHECKED, NEVER TRUSTED — and it is checked BEFORE any lock is taken.
        // The log lists consultations from every checkout a person has reviewed, so a close can
        // legitimately arrive naming the wrong one; refusing it from the record costs nothing, while
        // refusing it from behind a lock made somebody else's repository wait out this one's whole
        // budget for a question it was never asked. (codex, the second code round.)
        if (!SamePath(found.RepoPath, repo))
        {
            return Error($"consultation {id} belongs to {found.RepoPath} — close it from there");
        }

        // THE LOCK IS THE RECORD'S OWN, not the caller's spelling of it. Taking the supplied path's
        // lock and then comparing the two would rest the whole guarantee on two normalisers agreeing
        // about what one path is, and they do not: SamePath resolves links through
        // DocumentReader.CanonicalRoot, and RepositoryLock.Normalise is GetFullPath and a lowercase.
        // Where those differ — and SamePath's own remarks record that they DO, on macOS, where /var
        // is a link — two spellings of one checkout would pass the comparison above and take two
        // DIFFERENT locks, so this close would write while a turn in the same tree was running,
        // which is the one thing the lock exists to prevent. RepoPath is what git resolved: one
        // spelling, with nothing left for two normalisers to disagree about. (codex, the second
        // code round.)
        using var held = await RepositoryLock.TryTakeAsync(settings.DataDir, found.RepoPath, RepositoryLock.DefaultWait, ct);
        if (held is null)
        {
            return Error($"another consultation is running in {found.RepoPath} right now (waited {RepositoryLock.DefaultWait.TotalSeconds:0} s) — try again in a moment");
        }

        // RE-READ under the lock. The read above happened outside it, so a turn may have answered,
        // failed or been swept in between — and every decision below is about the record as it is
        // NOW. Only the checkout was taken from the earlier read, and a record's repository does
        // not change.
        var record = _store.Read(id);
        if (record is null)
        {
            return Error($"no consultation {id} — it may have been swept after {ConsultationStore.Retention.TotalDays:0} days");
        }

        var word = outcome.Trim();
        if (ConsultationClosing.Refusal(record, CallerOf(repo), word, byPerson) is { } refusal)
        {
            return Error(refusal);
        }
        if (!ConsultationClosing.Writes(record, word))
        {
            // A SUCCESS, not a refusal: the reply to the first attempt was lost, and the caller is
            // asking again with the same word. Nothing is written — a second EndedUtc would move the
            // moment the consultation ended to whenever the network failed.
            return Json(
                new CloseAnswer(id, word, Recorded: false, $"consultation {id} was already recorded as '{word}'"),
                ServerJsonContext.Default.CloseAnswer);
        }

        var nowUtc = ConsultationStore.Stamp(DateTime.UtcNow);
        _store.Write(record with
        {
            Outcome = word,
            OutcomeBy = byPerson ? ConsultationSources.Person : ConsultationSources.Caller,
            Status = ConsultationStatuses.Closed,
            // The REASON is never overwritten: it says why the consultation stopped, and a close says
            // how it ended. A record the sweep closed keeps its sentence about the budget and gains a
            // verdict beside it. Only a record that had none gets this one.
            Reason = record.Reason.Length > 0 ? record.Reason : Ended(word, note, byPerson),
            EndedUtc = record.EndedUtc.Length > 0 ? record.EndedUtc : nowUtc,
            UpdatedUtc = nowUtc,
        });

        // Its coai-owned home goes as it closes (D17, D20) — under the lock, so no turn of it is running.
        ConsultantHomeSweep.RemoveNow(HomeSweep(), id, problem => log.Warning("{Problem}", problem));

        return Json(
            new CloseAnswer(id, word, Recorded: true, $"consultation {id} is recorded as '{word}'"),
            ServerJsonContext.Default.CloseAnswer);
    }

    /// <summary>The sentence a close leaves behind when nothing had closed the consultation before.</summary>
    private static string Ended(string outcome, string note, bool byPerson) =>
        note.Trim().Length > 0
            ? $"{(byPerson ? "closed by hand" : "closed by the caller")} as {outcome}: {note.Trim()}"
            : $"{(byPerson ? "closed by hand" : "closed by the caller")} as {outcome}";

    /// <remarks>
    /// The retention of what a consultation leaves beside its record — orphaned health temporaries, month-old
    /// transcripts — rides the same beat (<see cref="ConsultationRetention"/>); its count is not the
    /// records', so it is logged here rather than returned.
    /// </remarks>
    public int Sweep(Func<int, bool> isAlive)
    {
        // The records FIRST: ending a stranded `asking` record is the sweep's job, and a retention pass
        // that cannot list a directory must never be the reason it did not happen (epic 2's review).
        var swept = _store.Sweep(isAlive, DateTime.UtcNow, settings.ConsultIdle, ConsultationStore.Retention);
        var expired = ConsultationRetention.Sweep(settings.DataDir, DateTime.UtcNow, problem => log.Warning("{Problem}", problem));
        if (expired > 0)
        {
            log.Information("consultations: removed {Count} file(s) past their retention", expired);
        }

        // A conversation's coai-owned home (D20 of todo/PLAN_vibe_and_kimi_runtimes.md): after the records, so a record the
        // pass above just lapsed takes its home with it on this same beat.
        var homes = ConsultantHomeSweep.Sweep(HomeSweep(), problem => log.Warning("{Problem}", problem));
        if (homes > 0)
        {
            log.Information("consultations: removed {Count} consultant home(s) whose conversation is over, unknown or idle", homes);
        }

        // The consultant check's share (E4.4), last and unable to stop the rest: abandoned states, stale scratch.
        var (abandoned, scratch) = _checks.Sweep(DateTime.UtcNow, problem => log.Warning("{Problem}", problem));
        if (abandoned + scratch > 0)
        {
            log.Information("consultant checks: {Abandoned} abandoned state(s) settled, {Scratch} leftover scratch director(y/ies) removed", abandoned, scratch);
        }

        return swept;
    }

    /// <summary>
    /// Re-projects every record the store still holds, and answers how many.
    /// </summary>
    /// <remarks>
    /// <para><b>Because the projection is allowed to fail.</b> A database that is locked or full when
    /// a consultation writes its LAST state leaves that consultation absent from the log for ever —
    /// a terminal record gets no further writes, so nothing would ever carry it across. The records
    /// are the source of truth and this is the pass that lets the view catch up with them.</para>
    /// <para>Cheap and bounded: the store already reads every file for its sweep, and the sweep reaps
    /// a terminal record 7 days after it ended — so this is a handful of upserts of rows that are
    /// almost always identical to what is there. Idempotent by construction, since the row is
    /// recomputed from the record rather than accumulated. (codex, this story's plan round.)</para>
    /// </remarks>
    public int Reproject()
    {
        var records = _store.All();
        if (records.Count == 0)
        {
            return 0;
        }

        // ONE open for the whole pass. A projection per record opened, stepped and closed the file
        // once per consultation — which is what `Projection.Write` is for, but it was being asked the
        // wrong question. (codex and gemini, code round.)
        new Store.Projection(settings.DataDir, log).Write(
            db =>
            {
                foreach (var record in records)
                {
                    db.RecordConsultation(ConsultationRows.From(record));
                }
            },
            "the consultations");

        return records.Count;
    }

    /// <summary>The sentence for a feature a person switched off — one copy, for the tool and the preflight.</summary>
    private const string SwitchedOff =
        "cons is switched off in this installation "
        + "(COAI_CONS_ENABLED) — ConnectOtherAIs > Cons turns it "
        + "back on. Nothing was sent anywhere; carry on with the person instead";

    /// <summary>The sentence for a routing setting that does not parse — one copy, for the tool and the gate.</summary>
    private const string RoutingUnreadable =
        "the cons routing (COAI_CONSULTANTS) could not be read, so this installation "
        + "does not know which vendor you chose — and it will not pick one for you. Fix the "
        + "settings in ConnectOtherAIs > Cons. Nothing was sent anywhere";

    /// <summary>
    /// Whether a NEW consultation could be had by THIS caller right now, and the sentence the tool would
    /// refuse with when it could not.
    /// </summary>
    /// <remarks>
    /// <para>The consultants report asks this before it launches anything: a consultant that cannot be had says
    /// why, and nothing is spent.</para>
    /// <para><b>Every</b> refusal the vendor path makes before the counter and the launch — switched off,
    /// routing unreadable, nothing resolved, no runtime, no answer schema — and in the SAME words, because
    /// each one is built by the method <see cref="AskAsync(string, string, string, string, CancellationToken)"/>
    /// uses. The first design listed three of the five (the epic-1-3 consultation, point 7). Launches
    /// nothing; reads settings and the schema's readiness only.</para>
    /// </remarks>
    public ConsultPreflight Preflight() => Preflight(CallerIdentity.KindFrom(env));

    /// <inheritdoc cref="Preflight()"/>
    public ConsultPreflight Preflight(string callerKind)
    {
        if (!settings.ConsultEnabled)
        {
            return new ConsultPreflight(false, SwitchedOff);
        }
        if (settings.ConsultantsUnreadable)
        {
            return new ConsultPreflight(false, RoutingUnreadable);
        }

        return ConsultantResolver.Resolve(ConsultantRouting.AllFor(settings.Consultants, callerKind)[0], callerKind, settings.Providers) switch
        {
            ResolvedConsultant.Unavailable no => new ConsultPreflight(false, no.Why),
            ResolvedConsultant.Definition definition => VendorRefusal(definition.Vendor) is { Length: > 0 } why
                ? new ConsultPreflight(false, why)
                : new ConsultPreflight(true, string.Empty),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    /// <summary>The two refusals that need the vendor row: no consultant runtime for it, or no answer schema.</summary>
    private string VendorRefusal(ProviderSettings row)
    {
        var runtime = ConsultantResolution.For(row.Identity());
        if (runtime is null)
        {
            return ConsultantResolution.CannotConsult(row.Identity());
        }

        // The one route that needs the schema is refused BY NAME when it is not there, rather than
        // launched to meet a shim's complaint about a file it was handed. Every other route is
        // unaffected by the same failure, which is why this is checked here and not at startup.
        return runtime.NeedsAnswerSchema && !AnswerSchema.Ready ? AnswerSchema.Problem : string.Empty;
    }

    public async Task<string> AskAsync(string repoPath, string problem, string suspectedFilesJson, string consultationId, CancellationToken ct = default, string workItem = "")
    {
        // FIRST, before the shape of the call is examined at all: somebody who switched the feature
        // off is owed the sentence saying so, not a complaint about an empty argument. And it is a
        // named refusal rather than a tool that disappears from the list — a caller that cannot see
        // the tool cannot be told why it is not there. (The Consultant tab of the Settings editor tab writes it.)
        if (!settings.ConsultEnabled)
        {
            return Error(SwitchedOff);
        }

        // And before the arguments too: a routing setting that does not PARSE is a person who meant
        // to choose a consultant and did not manage it. Falling back to the shipped map would send
        // their working tree to a vendor they never picked, which is the one thing
        // `ConsultantRouting`'s own doctrine forbids. (CodeRabbit, on the pull request.)
        if (settings.ConsultantsUnreadable)
        {
            return Error(RoutingUnreadable);
        }

        if (string.IsNullOrWhiteSpace(problem))
        {
            return Error("a problem statement is required — say what is stuck and what already broke");
        }

        var files = SuspectedFiles(suspectedFilesJson);
        if (files is null)
        {
            return Error("suspectedFiles must be a JSON array of repository-relative paths, e.g. [\"src/A.cs\"] — or [] when you do not know");
        }

        var (repo, refusal) = await context.TopLevelAsync(repoPath, ct);
        if (refusal.Length > 0)
        {
            return Error(refusal);
        }

        try
        {
            return await WithConsultantAsync(repo, ConsultantPrompt.BoundedProblem(problem), ConsultantPrompt.BoundedFiles(files), consultationId.Trim(), workItem, ct);
        }
        catch (ContextException e)
        {
            // git refused something — a status, a diff, a rev-parse. Every failure of this tool is a
            // SENTENCE, never an exception up the stdio stack: `PanelService`'s rule, and the one path
            // where the snapshot's own throw would otherwise reach the client as a protocol error.
            // (local, code round.)
            log.Warning("consultation: git refused a command in {Repo}: {Reason}", repo, e.Message);

            return Error($"the working tree at {repo} could not be read: {e.Message} — cons was not launched");
        }
    }

    // ---------- choosing the consultant ----------

    private async Task<string> WithConsultantAsync(string repo, string problem, IReadOnlyList<string> files, string consultationId, string workItem, CancellationToken ct)
    {
        var kind = CallerIdentity.KindFrom(env);
        var caller = CallerOf(repo);

        // THE LOCK IS TAKEN BEFORE THE RECORD IS READ, and that order is the fix for a race the code
        // round found: two follow-ups could both read an `open` record, the second wait for the lock,
        // and then write its turn over the first one's answer from a stale turn list. Nothing about a
        // consultation is decided outside the lock now. (codex, code round.)
        using var held = await RepositoryLock.TryTakeAsync(settings.DataDir, repo, RepositoryLock.DefaultWait, ct);
        if (held is null)
        {
            return Error($"another consultation is running in {repo} right now (waited {RepositoryLock.DefaultWait.TotalSeconds:0} s) — try again in a moment");
        }

        return await UnderTheLockAsync(new TurnCaller(kind, caller, string.Empty), repo, problem, files, consultationId, workItem, ct);
    }

    private async Task<string> UnderTheLockAsync(TurnCaller caller, string repo, string problem, IReadOnlyList<string> files, string consultationId, string workItem, CancellationToken ct)
    {
        var (record, refusal) = consultationId.Length == 0
            ? (null, null)
            : Existing(consultationId, caller.Id, repo, problem);
        if (refusal is not null)
        {
            return Error(refusal);
        }

        // A NEW consultation runs on what the caller's entry RESOLVES to — a definition of its own, or
        // a legacy reference read through the reviewer rows. A RESUMED one runs on the vendor, model
        // and runtime FROZEN on its record, never on what the panel says now: the record claims they
        // are frozen, and a settings change between turns would otherwise hand a conversation opened
        // on one model to another — or hand one vendor's handle to a different vendor entirely.
        // (codex, code round.) Both are ONE rule, `ConsultantResolver`, mirrored from the panel's
        // `resolveConsultant`; the reviewer catalogue is read on the legacy path only, and every way
        // the rule can refuse is a sentence that names the cure.
        // Several consultants may be configured; until they are asked at once (E1.S3) the FIRST is asked and the reply says the others were not.
        var configured = ConsultantRouting.AllFor(settings.Consultants, caller.Kind);
        caller = caller with { NotAsked = record is null ? [.. configured.Skip(1).Select(ConsultantRouting.NameOf)] : [] };
        var resolved = record is null
            ? ConsultantResolver.Resolve(configured[0], caller.Kind, settings.Providers)
            : ConsultantResolver.Resumed(record, settings.Consultants, settings.Providers);

        return resolved switch
        {
            ResolvedConsultant.Unavailable no => Error(no.Why),
            ResolvedConsultant.Definition definition => await OnTheVendorAsync(definition.Vendor, caller, record, repo, problem, files, workItem, ct),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    /// <summary>The checks that need the vendor row — adapter, schema, the cap — and then the launch.</summary>
    /// <remarks>
    /// Its own method since story B3, because <see cref="UnderTheLockAsync"/> was deciding six things
    /// at once and the resolution rule made it seven. Everything here reads the row the resolver built
    /// and nothing about how it was built: the same checks for a definition, a legacy reference and a
    /// resumed record.
    /// </remarks>
    private async Task<string> OnTheVendorAsync(ProviderSettings row, TurnCaller caller, ConsultationRecord? record, string repo, string problem, IReadOnlyList<string> files, string workItem, CancellationToken ct)
    {
        // The same two refusals the preflight gives, from the same method.
        if (VendorRefusal(row) is { Length: > 0 } refused)
        {
            return Error(refused);
        }
        var runtime = ConsultantResolution.For(row.Identity())!;

        // THE CALL IS COUNTED LAST, immediately before a consultant is launched, and that ordering is
        // the whole point: it used to be taken at the top of `WithConsultantAsync`, so every refusal
        // before this line — a lock somebody else held, an id belonging to another checkout, an entry
        // that resolves to nothing, a missing runtime, an absent answer schema — spent one of the
        // caller's calls without a consultant ever running. `ConsultCallCounter` has no refund, so the
        // cap could be exhausted entirely on refusals. Counting here means the number measures what
        // it is named after: consultations. (CodeRabbit, on the pull request.)
        var counted = _counter.TryTake(caller.Id, settings.ConsultCallsPerSession, DateTime.UtcNow);
        if (!counted.Allowed)
        {
            return Error($"this caller session has made {counted.Used} cons calls, the cap (COAI_CONS_CALLS_PER_SESSION = {settings.ConsultCallsPerSession}) — "
                         + $"the window is {ConsultCallCounter.Window.TotalHours:0} hours from the first call; if you are still stuck, this is the moment to ask the person"
                         + (counted.Note.Length > 0 ? $" ({counted.Note})" : string.Empty));
        }

        // The model is already MATERIALISED on the row — the definition's own, the reviewer row's where
        // a legacy reference names none, the record's frozen one on a follow-up — so nothing is decided
        // about it here. The line that used to fall back to the CURRENT row's model on a resumed
        // consultation is the leak the record's "frozen" claim never allowed.
        var consultant = new TurnConsultant(runtime, row, row.Model, caller with { CounterNote = counted.Note, Take = counted.Take });

        var open = record ?? await NewRecordAsync(consultant, repo, DateTime.UtcNow, workItem, ct);

        return Reply(await Turns.RunAsync(consultant, open, repo, problem, files, await StartedAsync(open, repo, ct), ct), consultant.Caller);
    }

    /// <summary>
    /// What a turn is handed before it starts (<see cref="TurnStart"/>): the checkout's first snapshot, then the shaped working tree when
    /// the turn needs one (<see cref="ConsultationTurnRunner.NeedsTheTree"/>).
    /// </summary>
    private async Task<TurnStart> StartedAsync(ConsultationRecord record, string repo, CancellationToken ct) =>
        new(await _invariant.SnapshotAsync(repo, ct), ConsultationTurnRunner.NeedsTheTree(record) ? await ShapedTreeAsync(repo, ct) : string.Empty);

    /// <summary>
    /// The caller's reply for a turn that ended: the advice in its fence with the caller's notes, or the refusal sentence of a failed
    /// turn — through <see cref="Error"/>, the one place the wire shape of a refusal is built.
    /// </summary>
    private string Reply(TurnOutcome outcome, TurnCaller caller)
    {
        if (outcome is TurnOutcome.Failed failed)
        {
            var (sentence, subject) = ConsultationFailedTurns.Answer(failed);

            return Error(sentence, subject);
        }

        var answered = (TurnOutcome.Answered)outcome;
        var withNotes = (caller.CounterNote.Length > 0 ? answered.Fence + "\n(" + caller.CounterNote + ")" : answered.Fence)
            + (caller.NotAsked.Count > 0 ? $"\n(also configured for this caller, and not asked: {string.Join(", ", caller.NotAsked)} — this server asks only the first consultant until asking several at once is built)" : string.Empty);

        return Json(
            new ConsultAnswer(answered.ConsultationId, answered.Turn, answered.MaxTurns, withNotes, answered.CostUsd),
            ServerJsonContext.Default.ConsultAnswer);
    }

    private (ConsultationRecord? Record, string? Refusal) Existing(string consultationId, string caller, string repo, string problem)
    {
        var record = _store.Read(consultationId);
        if (record is null)
        {
            return (null, $"no consultation {consultationId} is known to this server — the id is misspelt, it belongs to another machine's data directory, or its file expired; start a new consultation");
        }

        // The id names a conversation about ONE working tree. Resuming it against another repository
        // would launch that vendor thread in a checkout it has never seen while the record went on
        // describing the first one's branch and commit — advice about a mixture of two. Two reviewers,
        // independently, on the code round.
        if (!SamePath(record.RepoPath, repo))
        {
            return (null, $"consultation {consultationId} belongs to {record.RepoPath}, not to {repo} — a consultation is about ONE working tree; start a new consultation here");
        }

        return ConsultationRules.Refusal(record, caller, DateTime.UtcNow, settings.ConsultIdle, problem) is { } refusal
            ? (null, refusal)
            : (record, null);
    }

    private async Task<ConsultationRecord> NewRecordAsync(TurnConsultant consultant, string repo, DateTime now, string workItem, CancellationToken ct)
    {
        var (sha, branch) = await context.HeadAsync(repo, ct);

        return new ConsultationRecord(
            ConsultationStore.NewId(),
            consultant.Caller.Id,
            consultant.Caller.Kind,
            "no-session",
            repo,
            branch,
            sha,
            consultant.Row.Provider,
            consultant.Model,
            RuntimeResolution.NameOf(consultant.Row.Identity()),
            consultant.Runtime.Memory is ConsultantMemory.VendorRemembers
                ? ConsultationMemories.VendorRemembers
                : ConsultationMemories.WeRemember,
            settings.ConsultTurns,
            ConsultationStore.Stamp(now))
        {
            // Frozen with the rest: the budget the adapter declared when this conversation opened is
            // what every turn of it carries, whatever a later build declares.
            CarryBudget = consultant.Runtime.Memory is ConsultantMemory.WeRemember carried ? carried.CarryBudget : 0,
            // Frozen with the model: the row's own instruction as it stands now, for every turn of this conversation (C2).
            RowInstruction = consultant.Row.SystemPrompt,
            // Frozen with the first turn: a follow-up that names another item does not move the conversation to it (schema step 25, E3.S8).
            WorkItem = workItem,
        };
    }

    // ---------- plumbing ----------

    private string AnswersDir => ConsultHealthPaths.AnswersDirectory(settings.DataDir);

    private async Task<string> ShapedTreeAsync(string repo, CancellationToken ct)
    {
        Directory.CreateDirectory(AnswersDir);

        return await ConsultantTurnInputs.ShapedTreeAsync(context, repo, ct);
    }

    /// <summary>
    /// Two spellings of one checkout, or not.
    /// </summary>
    /// <remarks>
    /// Guarded since it gained a second caller in story 4: this compares a path out of a RECORD —
    /// written by a server that may have run on another machine — against one the tool resolved here,
    /// and `GetFullPath` throws on a string no filesystem here can make sense of. A `status` call must
    /// not fail over somebody else's record, and a path this machine cannot resolve is not the one
    /// being asked about.
    /// </remarks>
    /// <remarks>
    /// <para><b>Links are followed, because the two sides come from different places.</b> The record
    /// holds git's answer — <c>TopLevelAsync</c>, which reports the REAL path — and the query holds
    /// whatever the session was opened with. On macOS those are routinely two spellings of one
    /// directory: a checkout under <c>/var/folders/…</c> is <c>/private/var/folders/…</c> to git,
    /// because <c>/var</c> is a link. <c>GetFullPath</c> normalises separators and <c>..</c> and
    /// stops there, so <c>status</c> answered "nothing open" about a consultation that was open —
    /// and the next call, not knowing better, opened a SECOND one: the tree collected again, a model
    /// that had already answered asked from scratch, the caller's budget spent twice. That is the
    /// exact loss this method exists to prevent, so it has to resolve what git resolved.</para>
    /// </remarks>
    /// <summary>
    /// Who owns a consultation — the calling session, or the CHECKOUT when no session names itself.
    /// </summary>
    /// <remarks>
    /// <para>The ID rather than the whole <see cref="CallerIdentity"/>, since the VENDOR half is a
    /// display fact and a consultation is owned by a session rather than by a brand.</para>
    /// <para><b>One function because two copies of this were the bug.</b> Writing a consultation and
    /// listing one had a line each, and they were not the same line: the write had already resolved
    /// the repository to its top level through git, the read used whatever the session was opened
    /// with. The same directory therefore produced two owners, so <c>status</c> filtered out the
    /// consultation it was asked about — on macOS, where <c>/var</c> is a link and those two
    /// spellings always differ. The fix for one such pair is not a second careful line; it is one
    /// line with no twin.</para>
    /// <para>The path is canonicalised for the same reason <see cref="SamePath"/> canonicalises:
    /// whoever calls this may hold either spelling, and an identity that depends on which one is
    /// not an identity.</para>
    /// </remarks>
    private string CallerOf(string repoPath) => CallerOf(env, repoPath);

    /// <summary>The same owner rule, for the question consultant (S2) — one line with no twin, as the remark above says.</summary>
    internal static string CallerOf(Func<string, string?> env, string repoPath) =>
        CallerIdentity.From(env).Id is { Length: > 0 } id ? id : RepoIdentity(repoPath);

    /// <summary>The owner a checkout is, told the same way from either spelling of it.</summary>
    internal static string RepoIdentity(string repoPath, EntryReader? read = null)
    {
        var root = DocumentReader.CanonicalRoot(repoPath, read);

        // A path this machine cannot resolve (a loop, a NUL) still has to name SOMETHING, and naming it after
        // itself keeps the two sides agreeing — which is the whole job here. The ONE place the spelling stands in for a real
        // path, on purpose: this is an owner label for filtering a caller's own consultations, not an access decision (SECURITY.md).
        return root.Ok ? $"repo:{Path.TrimEndingDirectorySeparator(root.Path)}" : $"repo:{repoPath}";
    }

    /// <summary>Whether two spellings name one checkout. A path that cannot be resolved is not the place being asked about: false, never "equal because spelled alike".</summary>
    internal static bool SamePath(string one, string other, EntryReader? read = null)
    {
        if (one.Length == 0 || other.Length == 0)
        {
            return false;
        }

        var first = DocumentReader.CanonicalRoot(one, read);
        var second = DocumentReader.CanonicalRoot(other, read);

        return first.Ok && second.Ok
            && string.Equals(
                Path.TrimEndingDirectorySeparator(first.Path),
                Path.TrimEndingDirectorySeparator(second.Path),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static IReadOnlyList<string>? SuspectedFiles(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize(json, ServerJsonContext.Default.ListString) ?? [];
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Json<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) => JsonSerializer.Serialize(value, type);

    /// <summary>A refusal, through the ONE place the wire shape is built. See <see cref="Refusal"/>.</summary>
    /// <remarks>
    /// <para>It used to build its own <c>ErrorAnswer</c>, and so did the other service — two
    /// boundaries for one promise. Story 2.1 made it one; story 2.2 writes the notice there, so this
    /// is a two-line wrapper in front of the instrumented point rather than a road past it.</para>
    /// <para><b>It is an instance method and takes a caller name, and neither cost a call site.</b>
    /// The logger is what says a notice was LOST — <c>Append</c> answers false for anything the disk
    /// gave, and a run where that happens otherwise looks exactly like one where it did not. The
    /// caller name becomes the notice's <c>subject</c>: the extension keys repeats on
    /// <c>(code, subject)</c>, so one <c>refused</c> code for every site would collapse every reason
    /// into a single row. The compiler fills it at each site, so nothing below changed.</para>
    /// </remarks>
    private string Error(string sentence, [CallerMemberName] string from = "") =>
        Refusal.Answer(sentence, noticing, from);
}
