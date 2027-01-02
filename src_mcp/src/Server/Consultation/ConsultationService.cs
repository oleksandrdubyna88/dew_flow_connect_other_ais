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
    VaultKeys keys,
    // The clock the group's counter and records read; the machine's own unless a test pins it.
    TimeProvider? clock = null,
    // The store, when a test needs to see or fail its reads and writes; the data directory's own otherwise.
    ConsultationStore? store = null)
{
    public const string PromptId = "consult";

    private readonly FilesystemInvariant _invariant = new(launcher);
    private readonly ConsultationStore _store = store ?? new(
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
        settings, launcher, executor, prompts, ledger, log, keys, _store, _health, _places, _invariant, Failed, () => AnswerSchema);

    private ConsultationFailedTurns Failed => field ??= new(_store, _counter, _health, ledger, settings.DataDir, log, record => ConsultHealthKeys.OfRecord(settings.Consultants, record));

    /// <summary>The close — either id, one conversation's or a whole call's (E1.S4, D9) — in its own unit, so this file does not grow.</summary>
    private ConsultationCloser Closer => field ??= new(settings, _store, HomeSweep, repo => CallerOf(repo), Error, log, clock ?? TimeProvider.System);

    /// <summary>
    /// A call that asks SEVERAL consultants at once (<see cref="ConsultationFanOut"/>) —
    /// the same turn run for each, in its own unit so this file does not grow. Its refusals go through <see cref="Error"/>, the one boundary.
    /// </summary>
    private ConsultationFanOut FanOut => field ??= new(
        settings, Turns, Failed, _store, _counter, context, _invariant, VendorRefusal, ShapedTreeAsync, Error, log, clock ?? TimeProvider.System, Hello);

    /// <summary>
    /// The answer schema, on disk once — the first time a consultation needs it — rather than on every launch.
    /// </summary>
    /// <remarks>
    /// <para>Its own directory, never <c>consultations/</c>: that one holds a file per consultation keyed
    /// by id, and story 2's live check found this schema being read back as a record with no id.</para>
    /// <para><b>Provisioned when first asked, not when this service is built</b> (the "paths per side" plan E5.7, D3):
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

    /// <summary>Who answers now: the remembered hellos of these consultants, and the asking of a new one (issue #1266).</summary>
    internal HelloDesk Hello => field ??= new(settings, launcher, executor, ledger, keys, log, clock);

    /// <summary>Whether this installation asks its consultants in the background whether they answer.</summary>
    internal bool SaysHello => settings.ConsultEnabled && !settings.ConsultantsUnreadable && Hello.On;

    internal string CallerKind => CallerIdentity.KindFrom(env);

    internal IReadOnlyList<HelloSeat> HelloSeats() => HelloDesk.Seats(settings, CallerKind);

    /// <summary>Whether a consultation is using this vendor's sign-in now: two launches of one sign-in can refuse each other, and the real one goes first.</summary>
    internal bool IsAsking(string vendor) =>
        _store.All().Any(record => record.Status == ConsultationStatuses.Asking && record.Vendor == vendor && ProcessLiveness.IsAlive(record.RunnerPid));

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
                record.Alert)
            {
                Consultant = record.Consultant.Length > 0 ? record.Consultant : null,
                Group = record.Group.Length > 0 ? record.Group : null,
            })];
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
    public Task<string> CloseAsync(string repoPath, string consultationId, string outcome, string note, bool byPerson, CancellationToken ct = default) =>
        Closer.CloseAsync(repoPath, consultationId, outcome, note, byPerson, ct);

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
        var expired = ConsultationRetention.Sweep(settings.DataDir, DateTime.UtcNow, problem => log.Warning("{Problem}", problem))
            // A further consultant no longer configured has its health and check files removed after seven days (E1.S5) — never on a setting that
            // could not be read: then NOBODY is known to be configured, and a week of a typing mistake must not take every further consultant's health.
            + (settings.ConsultantsUnreadable ? 0 : ConsultationRetention.SweepFurtherHealth(settings.DataDir, DateTime.UtcNow, ConsultHealthKeys.Configured(settings.Consultants), problem => log.Warning("{Problem}", problem)));
        if (expired > 0)
        {
            log.Information("consultations: removed {Count} file(s) past their retention", expired);
        }

        // A conversation's coai-owned home: after the records, so a record the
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
    public ConsultPreflight Preflight(string callerKind) =>
        Preflight(callerKind, ConsultantRouting.AllFor(settings.Consultants, callerKind));

    /// <summary>
    /// The same question about ONE consultant of the caller (E1.S5, D13) — what each row of the survey and each check asks. The row of a caller that
    /// has several is that consultant's, not "some consultant of the caller": <see cref="Preflight(string)"/> asks it of all of them at once.
    /// </summary>
    public ConsultPreflight Preflight(string callerKind, ConsultantChoice consultant) => Preflight(callerKind, [consultant]);

    private ConsultPreflight Preflight(string callerKind, IReadOnlyList<ConsultantChoice> asked) =>
        !settings.ConsultEnabled ? new ConsultPreflight(false, SwitchedOff)
        : settings.ConsultantsUnreadable ? new ConsultPreflight(false, RoutingUnreadable)
        : FanOut.Availability(asked, callerKind);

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

    internal async Task<string> AskAsync(string repoPath, string problem, string suspectedFilesJson, string consultationId, CancellationToken ct = default, string workItem = "", CallTrace? trace = null)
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
            return await WithConsultantAsync(repo, ConsultantPrompt.BoundedProblem(problem), ConsultantPrompt.BoundedFiles(files), consultationId.Trim(), workItem, trace ?? new CallTrace(), ct);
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

    private async Task<string> WithConsultantAsync(string repo, string problem, IReadOnlyList<string> files, string consultationId, string workItem, CallTrace trace, CancellationToken ct)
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

        return await UnderTheLockAsync(new TurnCaller(kind, caller, string.Empty) { Trace = trace }, repo, problem, files, consultationId, workItem, ct);
    }

    private async Task<string> UnderTheLockAsync(TurnCaller caller, string repo, string problem, IReadOnlyList<string> files, string consultationId, string workItem, CancellationToken ct)
    {
        // The id of a call that asked several: the follow-up goes to every member that can still answer (E1.S4, D8).
        if (consultationId.Length > 0 && FanOut.Holds(consultationId))
        {
            return await FanOut.FollowUpAsync(new GroupFollowUp(caller, consultationId, repo, problem, files), ct);
        }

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
        // A NEW consultation of a caller with several consultants asks them all at once (E1.S3): its own unit, its own reply. A follow-up on one
        // conversation's own id is today's single path; so is a caller with one consultant, whose reply is byte for byte what it was.
        var configured = ConsultantRouting.AllFor(settings.Consultants, caller.Kind);
        if (record is null && configured.Count > 1)
        {
            return await FanOut.AskAsync(new GroupCall(caller, configured, repo, problem, files, workItem), ct);
        }

        var resolved = record is null
            ? ConsultantResolver.Resolve(configured[0], caller.Kind, settings.Providers)
            : ConsultantResolver.Resumed(record, settings.Consultants, settings.Providers);

        return resolved switch
        {
            ResolvedConsultant.Unavailable no => NobodyAsked(caller, NameOf(record, configured[0]), no.Why),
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
            return NobodyAsked(caller, row.Provider, refused);
        }

        if (HelloDesk.SeatOf(row.Provider, row) is { } seat && await Hello.RefusedAsync(seat, ct) is { } silent)
        {
            return NobodyAsked(caller, row.Provider, HelloDesk.Sentence(silent), silent);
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
            caller.Trace.Ended(string.Empty, []);

            return Error(counted.CapSentence(settings.ConsultCallsPerSession, settings.SettingsSource.Sentence()));
        }

        // The model is already MATERIALISED on the row — the definition's own, the reviewer row's where
        // a legacy reference names none, the record's frozen one on a follow-up — so nothing is decided
        // about it here. The line that used to fall back to the CURRENT row's model on a resumed
        // consultation is the leak the record's "frozen" claim never allowed.
        var consultant = new TurnConsultant(runtime, row, row.Model, caller with { CounterNote = counted.Note, Take = counted.Take });

        var open = record ?? await NewRecordAsync(consultant, repo, DateTime.UtcNow, workItem, ct);

        caller.Trace.Asking(open.Id, [CallTrace.Begun(row.Provider, row.Model, open)]);
        var outcome = await Turns.RunAsync(consultant, open, repo, problem, files, await StartedAsync(open, repo, ct), ct);
        caller.Trace.Ended(open.Id, [ConsultationGroup.MemberOf(row.Provider, row.Provider, outcome)]);

        return Reply(outcome, consultant.Caller);
    }

    /// <summary>The one consultant of this call was not asked: said to the caller and told to the log.</summary>
    private string NobodyAsked(TurnCaller caller, string consultant, string why, HelloState? hello = null)
    {
        caller.Trace.Ended(string.Empty,
        [
            new GroupMember(consultant, string.Empty, consultant, hello?.Model ?? string.Empty, ConsultantStatuses.Refused)
            {
                Reason = why,
                Launched = false,
                Why = hello?.Reason ?? string.Empty,
                SinceUtc = hello?.SinceUtc ?? string.Empty,
                ResetUtc = hello?.ResetUtc ?? string.Empty,
            },
        ]);

        return Error(why);
    }

    private static string NameOf(ConsultationRecord? record, ConsultantChoice configured) => record?.Vendor ?? ConsultantRouting.NameOf(configured);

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
        var withNotes = caller.CounterNote.Length > 0 ? answered.Fence + "\n(" + caller.CounterNote + ")" : answered.Fence;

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

        return NewConsultation.Record(consultant, new NewConsultation.Opening(repo, sha, branch, now, workItem, settings.ConsultTurns));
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
