using System.Diagnostics;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;

namespace CoaiMcp.Server;

/// <summary>
/// ONE consultation turn: the place the consultant stands, the prompt, the launch, the comparison of the checkout, the
/// record, the ledger and the health file — ending in a <see cref="TurnOutcome"/> rather than in a reply.
/// </summary>
/// <remarks>
/// <para>Moved out of <see cref="ConsultationService"/> by E1.S2 of the "cons asks several consultants" plan, with no
/// change of behaviour: the service wrote the reply from inside the turn, and a call that asks several consultants needs the
/// turn as a unit that returns a value (the service now writes today's reply from it). Two things the turn used to do for
/// itself are handed in by its caller instead (<see cref="TurnStart"/>): the first snapshot of the checkout and the shaped tree.</para>
/// <para>The failure half is <see cref="ConsultationFailedTurns"/>: it applies a failed turn (record, give-back, ledger, health)
/// and the answer to the caller is built from the value it returns.</para>
/// </remarks>
internal sealed class ConsultationTurnRunner(
    PanelSettings settings,
    IProcessLauncher launcher,
    ReviewerExecutor executor,
    RolePrompts prompts,
    UsageLedger ledger,
    Serilog.ILogger log,
    VaultKeys keys,
    ConsultationStore store,
    ConsultHealthStore health,
    ConsultantPlaces places,
    FilesystemInvariant invariant,
    ConsultationFailedTurns failedTurns,
    Func<ConsultSchemaFile.Provisioned> answerSchema)
{
    /// <summary>Whether a turn of this record is sent the shaped working tree: a vendor that keeps the conversation is not re-sent it on a follow-up.</summary>
    /// <remarks>
    /// The RECORD's frozen mode, not the runtime's current one. An upgrade that changed an adapter's memory mode would otherwise
    /// make an open consultation stop carrying its transcript — or start carrying one to a vendor that already holds it.
    /// </remarks>
    public static bool NeedsTheTree(ConsultationRecord record) => !(Resuming(record) && Remembers(record));

    private static bool Resuming(ConsultationRecord record) =>
        record.Turns.Count > 0 || record.Status == ConsultationStatuses.Interrupted;

    private static bool Remembers(ConsultationRecord record) => !record.WeCarryTheConversation;

    /// <summary>Runs one turn to its end. Only the caller's own cancellation leaves as an exception.</summary>
    public async Task<TurnOutcome> RunAsync(TurnConsultant consultant, ConsultationRecord record, string repo, string problem, IReadOnlyList<string> files, TurnStart start, CancellationToken ct)
    {
        var nonce = Guid.NewGuid().ToString("N")[..8];
        // An antigravity consultant cannot list or search in plan mode: coai does it for it, read-only, inside this
        // checkout (S3) — the prompt then teaches the block, the turn serves it.
        consultant = consultant.Runtime is AntigravityConsultant agy ? consultant with { Runtime = agy.With(new WorkspaceLookup([repo])) } : consultant;
        // A consultant that must not stand in the checkout (Vibe, D6) stands in the conversation's ONE snapshot of the live
        // tree, refreshed now, on its own coai-owned home (D17) — held until the turn is read; every other one: the checkout.
        using var place = await places.ForConversationAsync(
            consultant.Runtime, record.Id, repo, ConsultationDeadline.For(ConsultantTurnInputs.TurnTimeout(consultant.Row, settings.ReviewerTimeout)), ct);
        // Prepared before it is built: the adapter learns what the INSTALLED CLI accepts (claude: --restricted or
        // not), every turn, so Build stays pure — and may REFUSE when it could not learn it (IConsultantRuntime.PrepareAsync).
        // A place that was refused is that refusal, before anything is asked of the CLI.
        var prepared = await PreparedAsync(consultant, place, new PromptParts(record, problem, files, nonce, repo, start.Tree, consultant.Caller.Trace.Ask), ct);
        if (prepared is ConsultantPreparation.Refused refused)
        {
            return failedTurns.RefusedBeforeTheLaunch(record, consultant, refused.Failure);
        }

        var ready = (ConsultantPreparation.Ready)prepared;
        // The row's system prompt is redacted from what the child says, as a reviewer's is: a CLI echoes its prompt, and a
        // failing one quotes it into the reason that reaches the record and the reply (C2).
        var launch = RowLaunchOptions.Answering(consultant.Runtime.Build(ready.Launch), consultant.Row, ready.Launch.Settings) with { Redact = ConsultantTurnInputs.Redacted(record.RowInstruction) };
        // From here the turn is BILLED and fenced under the model that ran: a row that names none runs on its adapter's default (decision 75),
        // and says what it ran with.
        consultant = consultant with { Model = ModelRan.Of(launch.Model, consultant.Model), RanWith = launch.RanWith };
        // What the turn is SENT rides the record from here on, so every ending — answered or failed — carries it.
        var asking = record with { Status = ConsultationStatuses.Asking, RunnerPid = Environment.ProcessId, UpdatedUtc = ConsultationStore.Stamp(DateTime.UtcNow), Confinement = ready.Confinement };
        if (ready.Note.Length > 0)
        {
            log.Information("{Kind} consultation {Id}: {Vendor} launches {Note}", record.Kind, record.Id, consultant.Row.Provider, ready.Note);
        }
        store.Write(asking);
        log.Information("{Kind} consultation {Id}: turn {Turn}/{Cap} on {Vendor} in {Repo}", record.Kind, record.Id, record.Budget.Turn, record.MaxTurns, consultant.Row.Provider, repo);

        // ONE deadline over everything after the record says `asking` — the launch, both snapshots and
        // the record write alike. It is a BACKSTOP longer than the launcher's own child timeout, so an
        // ordinary hung child is killed by the launcher (which yields the resumable `interrupted` path
        // below) and this fires only for a wait the launcher does not bound: a snapshot, the settle
        // write, or a launch that ignores its own timeout. Every exit from here on settles the record,
        // so the turn can no longer leave it stuck at `asking`. (The 2026-09-26 incident: the answer
        // arrived, the record write threw, and nothing after the launch was guarded — so the turn left
        // `asking` naming its own live pid, `close_consult` refused it as running, and the pid sweep
        // kept it for ever.)
        // The whole turn's deadline, derived from the launch's own budget the way a round's is
        // (ConsultationDeadline / RoundBudget). Longer than the launch, so the launcher's own kill of a
        // hung child wins and that turn stays resumable; this fires only for what the launcher does not
        // bound.
        var deadline = ConsultationDeadline.For(ConsultantTurnInputs.TurnTimeout(consultant.Row, settings.ReviewerTimeout));
        using var turn = CancellationTokenSource.CreateLinkedTokenSource(ct);
        turn.CancelAfter(deadline);

        var started = Stopwatch.StartNew();
        List<ReviewerLaunch> launched = [];
        // The failure this turn DECIDED, once it has — so a record write that throws while applying it
        // does not get the turn classified a second time (epic 2's review: a second classification gave a
        // second refund, made a breach refundable and made an ending resumable). Null until then: absence
        // is the fact, "nothing decided yet".
        ConsultationFailed? decided = null;
        try
        {
            // One launch, or two: a follow-up in the SAME conversation when the first answered nothing in
            // a way the vendor can cure by being told (ConsultantTurn — the consultation's half of #504).
            // Each launch lands in `launched` the moment it returns, so the failure path below reads the
            // handle and the usage of whatever exists. The tree is asked once more before a follow-up;
            // a turn that stopped there reports THOSE changes, any other takes the final comparison —
            // which is what sees a write by the LAST launch.
            var looked = await ConsultationLookups.RunAsync(executor, consultant.Runtime, ready.Launch, launch, t => ChangesSinceAsync(start, repo, t), launched.Add, turn.Token);
            var result = looked.Result;
            consultant = consultant with { RanWith = consultant.RanWith.VersionedBy(result.Final.CliVersion) };
            var changes = await ChangesOverTheTurnAsync(result, () => ChangesSinceAsync(start, repo, turn.Token));
            decided = failedTurns.Decided(asking, consultant, result, changes, ConsultationFailing.KilledAs(ct.IsCancellationRequested, turn.IsCancellationRequested, deadline), record.Status);

            return decided is null
                ? Settle(asking, consultant, looked, problem, nonce, started.Elapsed)
                : failedTurns.Failing(consultant, started.Elapsed, decided);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The CALLER withdrew the job — not a failure of the consultant, and told apart from our
            // own deadline by the token's STATE, never the exception's type (reliability.md). Settle so
            // the record cannot stick at `asking`, then let the cancellation fly as it always did.
            failedTurns.Quietly(() => store.Write(ConsultationFailing.Withdrawn(
                ConsultationFailedTurns.Facts(asking, consultant, ConsultantTurn.SurvivingHandle(consultant.Runtime, launched), Usage.None))));

            throw;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return failedTurns.AfterTheLaunch(consultant, started.Elapsed, decided ?? ConsultationFailedTurns.Undecided(asking, consultant, launched, e,
                ConsultationFailing.KilledAs(ct.IsCancellationRequested, turn.IsCancellationRequested, deadline), record.Status), decided is null ? string.Empty : e.Message);
        }
    }

    /// <summary>The turn's prompt, composed from the RECORD alone.</summary>
    /// <remarks>
    /// It took a <c>Consultant</c> and never read it — residue from the fix the comment below
    /// describes, when the memory mode moved off the runtime adapter and onto the record. Its
    /// absence is now the statement: nothing about the vendor as it is configured TODAY may
    /// reach a conversation that was opened yesterday. (SonarCloud, Major, on the pull request.)
    /// </remarks>
    /// <param name="shows">
    /// What the adapter says its launch can read with (<see cref="IConsultantRuntime.Toolbox"/>) — the one
    /// fact about the vendor this method is handed, and it is the FROZEN runtime's: on a follow-up the
    /// consultant was resolved by <c>ConsultantResolver.Resumed</c>, which refuses unless today's
    /// definition runs on the runtime the record froze, so the adapter asked here is the one the
    /// conversation was opened on — never whatever the panel now names. And WHERE it reads: the checkout, or the
    /// conversation's snapshot of it for a consultant that stands in one (D6) — the path the prompt names.
    /// </param>
    private string Prompt(PromptParts parts, PromptShows shows)
    {
        var record = parts.Record;
        var resuming = Resuming(record);
        // The RECORD's frozen mode, not the runtime's current one (see NeedsTheTree).
        var remembers = Remembers(record);

        return ConsultantPrompt.Compose(new ConsultantPromptInput(
            // The consultant is told what it is for: being stuck, a group of epics, or a risky piece.
            parts.Ask is { } ask ? ask.Instruction : prompts.For(ConsultKinds.PromptId(record.Kind)),
            record.Budget,
            parts.Nonce,
            parts.Problem,
            parts.Files,
            record.Branch,
            record.HeadSha,
            // A vendor that keeps the conversation is not re-sent the tree; one that keeps none is. The tree itself is the caller's.
            WorkingTree: NeedsTheTree(record) ? parts.Tree : string.Empty,
            TreeUnchangedSinceTurnOne: resuming,
            // The arm that had a shape and no behaviour until the code round asked for it: without
            // this, the first forgetful vendor would answer every follow-up with no memory of the one
            // before, and nothing would say so.
            CarriedTranscript: resuming && !remembers
                ? ConsultantPrompt.Transcript([.. record.Turns.Select(t => (t.Problem, t.Advice))], record.CarryBudget)
                : string.Empty,
            PreviousAnswerLost: record.Status == ConsultationStatuses.Interrupted,
            Toolbox: shows.Toolbox,
            // The consultant's row's own instruction, FROZEN when the consultation opened (C2) — from the record, like the rest.
            RowInstruction: record.RowInstruction,
            // By its path: an antigravity consultant does not run from the checkout,
            // and a Vibe one reads the conversation's snapshot, never the checkout it cannot reach (M-V11).
            Checkout: shows.Checkout)
        {
            MaterialName = parts.Ask?.MaterialName ?? string.Empty,
            Material = parts.Ask?.Material ?? string.Empty,
        });
    }

    /// <summary>What a turn's prompt says the consultant has: its tools, and the path it reads.</summary>
    private sealed record PromptShows(string Toolbox, string Checkout);

    /// <summary>What a turn's prompt is composed from, beside the consultant and its place — the shaped tree is the caller's (<see cref="TurnStart"/>).</summary>
    private sealed record PromptParts(ConsultationRecord Record, string Problem, IReadOnlyList<string> Files, string Nonce, string Repo, string Tree, StepAsk? Ask);

    /// <summary>
    /// The turn's launch, prepared by its adapter — or the refusal of its place: a consultant that must not stand in the
    /// checkout and has no copy to stand in is refused before anything is asked of its CLI (D6).
    /// </summary>
    private async Task<ConsultantPreparation> PreparedAsync(TurnConsultant consultant, ConsultantPlace place, PromptParts parts, CancellationToken ct)
    {
        if (place.Refusal.Length > 0)
        {
            return new ConsultantPreparation.Refused(new ConsultFailure.VendorRefused(place.Refusal, ConsultantPlaces.Cure));
        }

        var shows = new PromptShows(consultant.Runtime.Toolbox, place.Workdir.Length > 0 ? place.Workdir : parts.Repo);
        var launch = new ConsultantLaunch(
            parts.Repo,
            Prompt(parts, shows),
            parts.Record.Handle,
            ConsultHealthPaths.AnswersDirectory(settings.DataDir),
            ConsultantTurnInputs.Settings(consultant.Row, consultant.Model, settings.ReviewerTimeout, settings, keys) with { OwnedScratch = place.Folder },
            answerSchema().Path)
        {
            Workdir = place.Workdir,
        };

        return await consultant.Runtime.PrepareAsync(launch, launcher, ct);
    }

    private TurnOutcome Settle(ConsultationRecord record, TurnConsultant consultant, ConsultationLookups.Looked looked, string problem, string nonce, TimeSpan elapsed)
    {
        var turned = looked.Result;
        var handle = HandleOf(turned.SurvivingHandle, record.Handle);
        var launched = turned.Final;

        // The ADAPTER reads its own shape: prose for every CLI, an envelope for the one schema-bound
        // route. Unwrapping every answer here mangled a CLI's prose that happened to be JSON with an
        // `answer` property, which a consultant asked about a configuration file could return. When the
        // lookups decided the advice (a capped block's prose), that is the answer, with why they stopped.
        var advised = (looked.Advice.Length > 0 ? looked.Advice : consultant.Runtime.ReadAdvice(launched.Answer ?? string.Empty)).Trim()
            + (looked.Note.Length > 0 && looked.Advice != looked.Note ? $"\n\n({looked.Note})" : string.Empty);
        var bill = consultant.BillOf(record, turned.TurnUsage);
        var spent = bill.Share;
        var turn = new ConsultationTurn(ConsultationStore.Stamp(DateTime.UtcNow), problem, advised, Math.Round(elapsed.TotalSeconds, 1), spent.TokensIn, spent.TokensOut, spent.CostUsd, turned.FollowedUp, record.Confinement);
        store.Write(ConsultationAnswering.Answered(ConsultationBilling.Billing(record, bill), turn, handle));
        ConsultantTurnBooks.Billed(ledger, consultant.Row, consultant.Model, ConsultantRoles.Consult, "ok", elapsed, spent, consultant.RanWith, consultation: record.Id);
        // Through the call's gate when it asks several (E1.S3, T6): the health file and the survey's whole-file refresh are a read-modify-write.
        CallGate.Serialize(consultant.Caller.Gate, () => health.Answered(ConsultHealth.AnswerOf(record, turn.Utc), ConsultHealthKeys.OfRecord(settings.Consultants, record)));
        log.Information("{Kind} consultation {Id}: answered turn {Turn} in {Seconds}s ({TokensIn}/{TokensOut} tokens)", record.Kind, record.Id, record.Budget.Turn, turn.Seconds, turn.TokensIn, turn.TokensOut);

        return new TurnOutcome.Answered(
            record.Id,
            record.Budget.Turn,
            record.MaxTurns,
            ConsultationFence.Advice(consultant.Row.Provider, consultant.Model, record.Budget, nonce, advised),
            consultant.ReplyCost(record, turned))
        {
            Model = consultant.Model,
            Advice = advised,
            Spent = spent,
        };
    }

    /// <summary>
    /// The working tree's changes since the call's first snapshot — the filesystem invariant, asked once — as the call's watch makes of them when
    /// it has one (<see cref="TreeWatch.Observe"/>): the first change any member's comparison saw stays seen for every comparison after it.
    /// </summary>
    /// <remarks>The ONE place a turn compares, so the follow-up check and the final check cannot decide by two rules.</remarks>
    private async Task<IReadOnlyList<TreeChange>> ChangesSinceAsync(TurnStart start, string repo, CancellationToken ct)
    {
        var found = FilesystemSnapshot.Compare(start.Before, await invariant.SnapshotAsync(repo, ct));

        return start.Watch is { } watch ? watch.Observe(found) : found;
    }

    /// <summary>
    /// What changed over the whole turn: the changes that stopped its follow-up, or else the final comparison.
    /// </summary>
    /// <remarks>
    /// A turn stopped at the tree check already holds the changes that stopped it, and a second snapshot could
    /// only disagree by losing one that was reverted in between — so it is not taken. Every other turn asks
    /// once more, because its last launch ran after anything was asked.
    /// </remarks>
    private static async Task<IReadOnlyList<TreeChange>> ChangesOverTheTurnAsync(ConsultantTurnResult turned, Func<Task<IReadOnlyList<TreeChange>>> finalComparison) =>
        turned.Breached ? turned.ChangesBeforeFollowUp : await finalComparison();

    /// <summary>The handle the turn's launches left (<see cref="ConsultantTurn.SurvivingHandle"/>), else the one already known.</summary>
    private static string HandleOf(string surviving, string known) =>
        surviving.Length > 0 ? surviving : known;
}
