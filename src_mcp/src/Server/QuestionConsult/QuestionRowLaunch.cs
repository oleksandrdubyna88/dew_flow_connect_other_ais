using System.Diagnostics;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;

namespace CoaiMcp.Server;

/// <summary>What one row's launch is handed beside its admission: the prompt, the launch settings, the directory the record lives in.</summary>
/// <param name="Budget">The row's own deadline (<c>COAI_CONSASK_ROW_MINUTES</c>): the launcher kills the child at it, and the turn is bounded a grace past it.</param>
public sealed record RowLaunchInput(
    RowAdmission.Admitted Row,
    string Prompt,
    ReviewerSettings Settings,
    string Repo,
    string AnswersDir,
    string SchemaFile,
    TimeSpan Budget)
{
    /// <summary>
    /// What has changed in the question's WATCHED roots since before any row launched — asked by
    /// <see cref="ConsultantTurn"/> before it continues a silent launch, so a row after which a root changed is not given
    /// a second chance. The fan-out hands its own comparison, over the roots it watches (none watched is no change).
    /// Required, so no caller can launch a row whose follow-up never asks.
    /// </summary>
    public required Func<CancellationToken, Task<IReadOnlyList<TreeChange>>> ChangesSoFar { get; init; }

    /// <summary>
    /// The prompt naming the folders a row whose plan stands in a COPY of its roots (<see cref="CwdKind.Snapshot"/>, D6 of
    /// the "vibe and kimi runtimes" plan) actually reads — the copies' paths, known only once the launch has made them.
    /// Every other row's prompt is <see cref="Prompt"/> as composed, and this is never asked.
    /// </summary>
    public Func<CopiedRoots, string> PromptNaming { get; init; } = NamesNoCopies;

    /// <summary>The default: a row that stands in copies and was given no way to name them is a contract violation, never a prompt naming the originals.</summary>
    public static string NamesNoCopies(CopiedRoots copies) =>
        throw new ArgumentException("a question row standing in a copy of its roots needs a prompt that names the copies (RowLaunchInput.PromptNaming)", nameof(copies));
}

/// <summary>The copies a row stands in, as the prompt that names them needs them: where they are, and what they do not hold.</summary>
/// <param name="Paths">The absolute root of each copy, in the order of the granted roots they were made from.</param>
/// <param name="Limitations">What the copies left out (D9 of the "vibe reads a folder of repositories" plan: the linked worktrees whose main checkouts are copied) — sentences the model reads too.</param>
public sealed record CopiedRoots(IReadOnlyList<string> Paths, IReadOnlyList<string> Limitations)
{
    /// <summary>Nothing copied yet — what a prompt composed before the launch has made its copies names.</summary>
    public static CopiedRoots None { get; } = new([], []);

    /// <summary>Roots a row reads as they are: no copy, so nothing left out.</summary>
    public static CopiedRoots Of(IReadOnlyList<string> paths) => new(paths, []);
}

/// <summary>One turn of a row: the launches it made — one, or a launch and its follow-up — and what stopped a follow-up.</summary>
/// <param name="Launches">Never empty; the last is the one the turn's answer stands on.</param>
/// <param name="ChangesBeforeFollowUp">The watched roots' changes that stopped a follow-up; empty when none did.</param>
/// <param name="Usage">This turn's SHARE of the row's bill — for a cumulative vendor its report less the vendor's counter as it last reported it.</param>
/// <param name="Handle">The vendor's conversation id the turn left — what a lookup continuation resumes.</param>
/// <param name="Invocation">The invocation the turn launched — what a lookup continuation is built from.</param>
internal sealed record RowTurn(IReadOnlyList<ReviewerLaunch> Launches, IReadOnlyList<TreeChange> ChangesBeforeFollowUp, Usage Usage, string Handle, ReviewerInvocation Invocation)
{
    /// <summary>The vendor's counter after this turn — what the row's next turn is measured against (E5.4 deviation 31).</summary>
    public ConsultationBilled Counter { get; init; } = new();

    public ReviewerLaunch Final => Launches[^1];

    public bool FollowedUp => Launches.Count > 1;
}

/// <summary>The ledger's three words for a launch of this kind.</summary>
internal sealed record RowBooks(string Role, string Kind, string Stage)
{
    public static RowBooks Question { get; } = new(ConsultantRoles.Question, UsageKinds.Question, "Question");
}

/// <summary>
/// One row of a question, launched: the planned confinement composed by the row's own adapter, one shot — continued
/// ONCE when it exited cleanly and said nothing in a way its adapter can cure, through <see cref="ConsultantTurn"/>, the
/// stuck consultant's own rule — or, on an <c>api</c> row, the turns <see cref="IAnsweringFollowUps"/> asks for — under
/// the row's deadline, every turn on the ledger, the scratch directory gone afterwards.
/// </summary>
/// <remarks>
/// <para>A row is a <see cref="QuestionRowRecord"/> when it ends, whatever ended it (A1): the launcher's
/// own kill at the budget is <c>timed_out</c>; our backstop deadline firing is <c>timed_out</c> too, told
/// apart from the caller's cancellation by the token's STATE, never the exception's type; a contract
/// violation in <c>Build</c> — a plan this adapter cannot take — is <c>failed</c> with the sentence, so a
/// misconfigured row never takes the fan-out down.</para>
/// <para><b>The follow-up</b>: an antigravity <c>question-disk</c>
/// row reaches for <c>run_command</c> first, headless agy auto-denies it and the turn ends empty — measured 3 of 3 on
/// 2026-10-07, and 3 of 3 answered when continued with the adapter's follow-up. The conditions, "never a third launch"
/// and the lesser timeout are <see cref="ConsultantTurn"/>'s, not a second copy here.</para>
/// <para>The scratch directory is the row's own and is removed in <c>finally</c>: <c>coai-question-</c>
/// is in <c>shared/temp-sweep.json</c>'s never-swept list so a test sweep leaves a live row's alone.</para>
/// </remarks>
/// <param name="launcher">What a codex row's release is asked through before it launches (<see cref="TierProbedAsync"/>).</param>
/// <param name="homesRoot">Where a home-keeping row's one-shot home is reserved (<c>PanelSettings.ConsultantHomesRoot</c>, D1 of
/// the "vibe live round fixes" plan); empty — settings built by hand — keeps the home in the row's own scratch folder.</param>
public sealed class QuestionRowLaunch(ReviewerExecutor executor, UsageLedger ledger, Serilog.ILogger log, Runners.Processes.IProcessLauncher launcher, string homesRoot = "")
{
    public const string ScratchPrefix = "coai-question-";

    /// <summary>The lock file a row holds in its scratch folder for its whole life — what tells the scratch sweep the row is alive.</summary>
    public const string LockName = ".coai-question.lock";

    /// <summary>Makes a row's scratch folder; a test's seam for a folder that cannot be made.</summary>
    internal Func<string> MakeScratch { get; init; } = static () => Directory.CreateTempSubdirectory(ScratchPrefix).FullName;

    /// <summary>Told of every turn's last launch: a hello reads the failure's kind and the named reset off it, which the record keeps only as a sentence.</summary>
    internal Action<ReviewerLaunch>? Landed { get; init; }

    /// <summary>A last word on the launch before it starts; nothing for a question row.</summary>
    internal Func<ReviewerInvocation, IConsultantRuntime, ReviewerInvocation>? AsSent { get; init; }

    /// <summary>How the ledger names these launches.</summary>
    internal RowBooks Books { get; init; } = RowBooks.Question;

    /// <summary>The empty folder every scratch-cwd row stands in, beside its home when it keeps one, inside the row's folder.</summary>
    private const string EmptyName = "cwd";

    /// <summary>A question row's copies are one-shot: no conversation folder, so no homes root.</summary>
    private readonly ConsultantPlaces _places = new(string.Empty, string.Empty, launcher, note => log.Information("question row: {Note}", note));

    /// <remarks>
    /// <para><b>A question row is one-shot</b>, so a runtime that keeps a
    /// coai-owned home (<see cref="IConsultantRuntime.HomesFolder"/>, Vibe) keeps it in the ROW's own <c>coai-question-*</c>
    /// folder, and a plan that stands in a copy of its roots (<see cref="CwdKind.Snapshot"/>) has the copies made there:
    /// one per granted root, through git, the prompt naming those copies' paths. Both go with the folder in
    /// <c>finally</c> — on an answer, a refusal and a cancellation alike.</para>
    /// </remarks>
    public async Task<QuestionRowRecord> RunAsync(RowLaunchInput input, QuestionRowRecord start, CancellationToken ct)
    {
        var started = Stopwatch.StartNew();
        var homes = KeepsAHome(input.Row) ? VibeHomes.ReserveOneShot(homesRoot, note => log.Information("question row: {Note}", note)) : OneShotReservation.None.Instance;
        if (homes is OneShotReservation.Refused refusedHome)
        {
            return Ended(start, RowOutcomes.Refused, refusedHome.Sentence, started.Elapsed, Usage.None);
        }

        // Made INSIDE the try: when making it throws, the one-shot reservation above is still given back in `finally`.
        var scratch = string.Empty;
        var skipped = string.Empty;
        IDisposable scratchLock = Stream.Null;
        using var row = CancellationTokenSource.CreateLinkedTokenSource(ct);
        row.CancelAfter(ConsultationDeadline.For(input.Budget));
        try
        {
            scratch = NeedsAFolder(input.Row) ? MakeScratch() : string.Empty;
            scratchLock = HoldTheLockOf(scratch);
            using var place = await PlaceAsync(input.Row, scratch, input.Budget, row.Token);

            // Held in a variable declared before the try, so the timed-out and the failed arm below carry it too: a row that ends any way at all says what its place skipped.
            skipped = PlaceNotes(place);
            if (place.Refusal.Length > 0)
            {
                return Ended(start, RowOutcomes.Refused, place.Refusal, started.Elapsed, Usage.None, skipped);
            }

            return await TurnsAsync(input, await TierProbedAsync(input.Row.Runtime, Launch(input, scratch, HomeFolderOf(homes, scratch), place), row.Token), start, started, skipped, row.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // OUR deadline, not the caller's — a wait the launcher did not bound (reliability.md).
            return Ended(start, RowOutcomes.TimedOut, $"the row ran past its {input.Budget.TotalMinutes:0.#}-minute budget and its grace", started.Elapsed, Usage.Unknown, skipped);
        }
        catch (ArgumentException e)
        {
            // The adapter refused the plan by name — a contract violation this row's configuration caused.
            return Ended(start, RowOutcomes.Failed, e.Message, started.Elapsed, Usage.None, skipped);
        }
        finally
        {
            // The lock goes BEFORE the folder it sits in: a held file would keep the delete from finishing on Windows.
            scratchLock.Dispose();
            Remove(scratch);
            Release(homes);
        }
    }

    /// <summary>
    /// The row's lock in its scratch folder, held until the row ends: the
    /// scratch sweep keeps a <c>coai-question-*</c> folder whose lock it cannot take, because the row's budget has no upper bound and age
    /// alone would delete the copies a live row is reading. A lock that cannot be taken is said, never a reason to refuse the row.
    /// </summary>
    private IDisposable HoldTheLockOf(string scratch)
    {
        if (scratch.Length == 0)
        {
            return Stream.Null;
        }

        var hold = Runners.Files.HeldFile.Take(Path.Combine(scratch, LockName));
        if (hold is Runners.Files.Hold.Taken taken)
        {
            return taken.Stream;
        }

        log.Warning("a question row's scratch lock could not be taken in {Path}: {Hold}", scratch, hold);

        return Stream.Null;
    }

    /// <summary>The row's one-shot folder when one was reserved, else its own scratch folder — where the home and the export live.</summary>
    private static string HomeFolderOf(OneShotReservation homes, string scratch) =>
        homes is OneShotReservation.Reserved reserved ? reserved.Home.Folder : scratch;

    /// <summary>The one-shot folder given back — on an answer, a refusal and a cancellation alike.</summary>
    private static void Release(OneShotReservation homes)
    {
        if (homes is OneShotReservation.Reserved reserved)
        {
            reserved.Home.Dispose();
        }
    }

    /// <summary>
    /// A CODEX row's launch with its installed release asked first, through the codex adapter's own preparation — the
    /// stuck consultant's road, so the rule lives once: an Off row on 0.110–0.130, which
    /// refuse <c>service_tier=default</c> at config load, is sent no tier. Inside the row's deadline, so a probe that hangs
    /// is bounded like the launch. Every other runtime's launch is unchanged — a claude row's own preparation is a
    /// separate open plan, and a codex preparation never refuses.
    /// </summary>
    private async Task<ConsultantLaunch> TierProbedAsync(IConsultantRuntime runtime, ConsultantLaunch launch, CancellationToken ct) =>
        runtime is CodexConsultant codex && await codex.PrepareAsync(launch, launcher, ct) is ConsultantPreparation.Ready ready
            ? ready.Launch
            : launch;

    /// <summary>
    /// The row's launch: its prompt naming what it reads, and — for a home-keeping runtime — its home in the row's folder
    /// and an EMPTY folder beside it to stand in, so a none row's cwd never holds its own home.
    /// </summary>
    private static ConsultantLaunch Launch(RowLaunchInput input, string scratch, string homeFolder, ConsultantPlace place) =>
        new(input.Repo, input.Row.Plan.Cwd == CwdKind.Snapshot ? input.PromptNaming(new CopiedRoots(place.Roots, place.Limitations)) : input.Prompt, string.Empty, input.AnswersDir, Owning(input, homeFolder), input.SchemaFile)
        {
            Confinement = new LaunchConfinement.Planned(input.Row.Plan),
            ScratchDir = StandingFolderIn(scratch),
            Workdir = place.Workdir,
        };

    /// <summary>
    /// The empty folder a scratch-cwd row's CLI stands in: one level BELOW the row's folder, never the folder itself, which holds the
    /// row's exclusively held <see cref="LockName"/> — a CLI that reads or indexes its working folder would meet a sharing violation on
    /// Windows, and the file is noise to the model. Nothing when the row has no folder (its plan stands in a root).
    /// </summary>
    private static string StandingFolderIn(string scratch) =>
        scratch.Length == 0 ? scratch : Directory.CreateDirectory(Path.Combine(scratch, EmptyName)).FullName;

    private static ReviewerSettings Owning(RowLaunchInput input, string homeFolder) =>
        KeepsAHome(input.Row) ? input.Settings with { OwnedScratch = homeFolder } : input.Settings;

    private static bool KeepsAHome(RowAdmission.Admitted row) => row.Runtime.HomesFolder.Length > 0;

    /// <summary>A folder of the row's own: a scratch cwd, a copy of the roots, or a home — every plan but a root cwd with no home.</summary>
    private static bool NeedsAFolder(RowAdmission.Admitted row) => row.Plan.Cwd != CwdKind.Root || KeepsAHome(row);

    /// <summary>The copies a <see cref="CwdKind.Snapshot"/> plan stands in, made in the row's folder; nothing for any other plan.</summary>
    /// <param name="budget">The row's own budget (<c>COAI_CONSASK_ROW_MINUTES</c>, <see cref="RowLaunchInput.Budget"/>): the copies
    /// must be made inside it, or the row is refused before Vibe starts (the #811 checkpoint round).</param>
    private async Task<ConsultantPlace> PlaceAsync(RowAdmission.Admitted row, string scratch, TimeSpan budget, CancellationToken ct) =>
        row.Plan.Cwd == CwdKind.Snapshot ? await _places.OneShotAsync(scratch, row.Plan.SnapshotSources, budget, ct) : ConsultantPlace.Checkout;

    /// <summary>
    /// What the place skipped (a candidate git did not confirm, a folder it could not list), for the row's <c>note</c>. Each note was
    /// redacted once where it was made (<see cref="OneShotTally.Say"/>, for the log and the list alike); what is left to do here is the
    /// CUT of the joined text to one detail's limit — <see cref="Redaction.SafeText"/> is the one method that cuts with the suffix, and
    /// redacting text that is already redacted changes nothing.
    /// </summary>
    private static string PlaceNotes(ConsultantPlace place) =>
        place.Notes.Count == 0 ? string.Empty : Redaction.SafeText(string.Join("; ", place.Notes), Redaction.DetailLimit);

    /// <summary>The turns of one row: one for a CLI (a launch, or a launch and its follow-up), as many as the api row's follow-ups ask for.</summary>
    /// <param name="seed">The row's note before its first turn — what the place skipped.</param>
    private async Task<QuestionRowRecord> TurnsAsync(RowLaunchInput input, ConsultantLaunch launch, QuestionRowRecord start, Stopwatch started, string seed, CancellationToken ct)
    {
        var memory = AnsweringMemory.Start(launch.Prompt);
        var usage = Usage.None;
        var counter = new ConsultationBilled();
        var note = seed;
        ReviewerInvocation? ready = null;
        while (true)
        {
            var turn = await TurnAsync(input, launch, ready, counter, ct);
            (usage, counter) = (usage.Add(turn.Usage), turn.Counter);
            if (Unanswered(input.Row.Runtime, turn) is { } ended)
            {
                return Ended(start, ended.Status, ended.Reason, started.Elapsed, usage, note);
            }

            var answer = turn.Final.Answer!;
            if (input.Row.Runtime is not IAnsweringFollowUps followUps)
            {
                return Answered(start, input.Row.Runtime.ReadAdvice(answer), started.Elapsed, usage, note);
            }

            switch (await followUps.AfterAsync(launch, memory with { Handle = HandleOf(turn, memory), Last = turn.Invocation }, answer, ct))
            {
                case AnsweringTurn.Next { Invocation: not null } when await StoppedBeforeContinuingAsync(input, ct) is { Length: > 0 } why:
                    return Ended(start, RowOutcomes.Failed, why, started.Elapsed, usage, note);
                case AnsweringTurn.Next next:
                    // A runtime that continues its own conversation hands a ready invocation (an agy lookup); an api row's
                    // next turn is its launch built again with the longer prompt.
                    (launch, memory, note, ready) = (next.Launch, next.Memory, NoteAfter(seed, next), next.Invocation);
                    continue;
                case AnsweringTurn.Done done:
                    return Answered(start, done.Advice, started.Elapsed, usage, Joined(note, done.Note));
            }
        }
    }

    /// <summary>
    /// The row's note after a follow-up turn: what its place skipped (the <paramref name="seed"/>) stays, and the turn's own line follows it —
    /// a turn's note never replaces the seed.
    /// </summary>
    internal static string NoteAfter(string seed, AnsweringTurn.Next next) => Joined(seed, next.Note);

    /// <summary>The conversation to continue: the one this turn named, or — when a continuation's stream named none — the one it continued.</summary>
    /// <remarks>Code round 2 (gemini): an empty handle from turn 2 ended a row that asked a second time, "agy named no
    /// conversation id"; <c>ConsultationLookups.Combined</c> already kept the earlier one.</remarks>
    private static string HandleOf(RowTurn turn, AnsweringMemory memory) => turn.Handle.Length > 0 ? turn.Handle : memory.Handle;

    /// <summary>
    /// Why a ready continuation (an agy lookup) must not run — a watched root that changed since before the rows launched —
    /// or empty. The consult loop asks the same before every continuation (<c>ConsultationLookups</c>); a model in plan mode
    /// CAN write, so a row after which a root changed gets no next turn.
    /// </summary>
    private static async Task<string> StoppedBeforeContinuingAsync(RowLaunchInput input, CancellationToken ct) =>
        await input.ChangesSoFar(ct) is { Count: > 0 } changes
            ? $"it asked coai to look and was not continued, because {FilesystemSnapshot.Sentence(changes)}"
            : string.Empty;

    /// <summary>
    /// One turn through <see cref="ConsultantTurn"/>, on ONE ledger line written in <c>finally</c> over whatever launches
    /// landed — so a turn that throws (the caller's cancellation, the row's backstop) cannot drop the first launch's usage
    /// (plan round, gemini). Every runtime a row resolves to is a consultant runtime (<see cref="QuestionResolution.For"/>).
    /// </summary>
    /// <param name="ready">A continuation the runtime built (an agy lookup), launched as is; null builds <paramref name="launch"/>.</param>
    /// <param name="counter">A cumulative vendor's counter as the row's earlier turns last reported it — its report is billed only past it.</param>
    private async Task<RowTurn> TurnAsync(RowLaunchInput input, ConsultantLaunch launch, ReviewerInvocation? ready, ConsultationBilled counter, CancellationToken ct)
    {
        var consultant = input.Row.Runtime;
        // The row's system prompt is redacted from what the child says, as a reviewer's is (C2)
        // — on the follow-up too: an adapter continues `first with { … }`, which keeps it.
        // And labelled with what it runs with, from the settings the launch was built with — a codex row's tier probe is in them (E3.S1 of
        // the "round counter tail E3" plan); a ready continuation keeps its first launch's labels the same way it keeps the redaction.
        var invocation = ready ?? (RowLaunchOptions.Answering(consultant.Build(launch), input.Row.Provider, launch.Settings)
            with
        { Redact = ConsultantTurnInputs.Redacted(input.Row.Provider.SystemPrompt) });
        invocation = AsSent?.Invoke(invocation, consultant) ?? invocation;
        var clock = Stopwatch.StartNew();
        var landed = new List<ReviewerLaunch>();
        var ended = false;
        try
        {
            var turned = await ConsultantTurn.RunAsync(executor, consultant, invocation, input.ChangesSoFar, landed.Add, ct);
            ended = true;
            SaySilentFirst(input, consultant, turned);

            var bill = Bill(consultant, turned.TurnUsage, counter);

            return new RowTurn(turned.Launches, turned.ChangesBeforeFollowUp, bill.Share, turned.SurvivingHandle, invocation) { Counter = bill.Counter };
        }
        finally
        {
            if (landed.Count > 0)
            {
                Landed?.Invoke(landed[^1]);
                // A turn that THREW has only the launches that landed before it, and the last of those may have exited
                // cleanly — its own outcome would read "ok" for a turn that never answered (code round, codex).
                Record(input, invocation.Model, invocation.RanWith.VersionedBy(landed[^1].CliVersion), ended ? Outcome(landed[^1]) : Interrupted,
                    Bill(consultant, ConsultantTurn.UsageOf(consultant, landed), counter).Share, clock.Elapsed,
                    ended ? ConsultantTurnBooks.StatedResetOf(landed[^1]) : string.Empty);
            }
        }
    }

    /// <summary>
    /// This turn's share of the bill, and the vendor's counter after it: a cumulative vendor (agy) reports the whole conversation, so a
    /// continued turn is billed only past the counter as it last reported it — the consultation's own rule (<see cref="ConsultationUsage.Next"/>;
    /// never the sum of the shares, which a restart billed whole leaves inflated: E5.4 deviation 31).
    /// </summary>
    private static CumulativeShare Bill(IConsultantRuntime consultant, Usage reported, ConsultationBilled counter) =>
        consultant.UsageIsCumulative ? ConsultationUsage.Next(reported, counter, consultant.UsageCounterMayRestart) : new CumulativeShare(reported, counter);

    /// <summary>Said in the log because the record keeps no launch count: the next "why did this row take two" is answered here.</summary>
    private void SaySilentFirst(RowLaunchInput input, IConsultantRuntime consultant, ConsultantTurnResult turned)
    {
        if (!turned.FollowedUp && !turned.Breached)
        {
            return;
        }

        log.Information("question row {Row} ({Vendor}): its first launch said nothing — {What}",
            input.Row.Row.Id, consultant.Vendor, turned.FollowedUp ? "continued once in the same conversation" : "not continued, a watched root changed");
    }

    /// <summary>The ledger's word for a turn cut short before it ended — the word the other records use for the same thing.</summary>
    private const string Interrupted = "interrupted";

    /// <remarks>
    /// The vendor's reason WHOLE and redacted (<see cref="ReviewerSummaryFactory.DescribeWhole"/>, story 3.3 of
    /// the "every round is counted" plan): it was the summary's 160-character cut, unredacted — the record lost a
    /// bearer token that the ledger line beside it kept.
    /// </remarks>
    private static string Outcome(ReviewerLaunch final) =>
        final.Terminal is { } terminal ? ReviewerSummaryFactory.DescribeWhole(terminal) : "ok";

    /// <summary>The terminal outcome's sentence, and — for a failure the vendor can advise on — what a question row (not a conversation) adds to it.</summary>
    private static string WithAdvice(IConsultantRuntime runtime, ReviewerOutcome terminal)
    {
        var said = ReviewerSummaryFactory.Describe(terminal);
        var advice = terminal is ReviewerOutcome.NonZeroExit exit ? runtime.QuestionRowAdvice(exit.FailureReason) : string.Empty;

        return advice.Length > 0 ? $"{said}; {advice}" : said;
    }

    /// <summary>A turn that produced no answer, as the row's ending — or null when it answered.</summary>
    private static (string Status, string Reason)? Unanswered(IConsultantRuntime runtime, RowTurn turn) =>
        turn.Final.Terminal is ReviewerOutcome.TimedOut ? (RowOutcomes.TimedOut, "the row ran past its budget and its process was ended")
        : turn.Final.Terminal is { } terminal ? (RowOutcomes.Failed, WithAdvice(runtime, terminal))
        : string.IsNullOrWhiteSpace(turn.Final.Answer) ? (RowOutcomes.Failed, Silent(runtime, turn))
        : null;

    /// <summary>
    /// Why a clean exit said nothing — and only what happened: the adapter's reading of its refusal when a follow-up
    /// RAN; the CLI's own last word when none did, with the changed roots when they are what stopped it.
    /// </summary>
    /// <remarks>
    /// An adapter's refusal sentence (agy's "did not answer even when told the command would not come") claims a
    /// follow-up; said of a turn that was never continued it would hide the change or the spent budget that stopped it
    /// (plan round, gemini). The <c>Cure</c> sentences are never used here: they point at the stuck consultant's tab.
    /// </remarks>
    private static string Silent(IConsultantRuntime runtime, RowTurn turn)
    {
        var empty = ConsultFailures.EmptyOf(turn.Final);
        if (turn.FollowedUp)
        {
            return runtime.SilentFailure(turn.Final, empty).What(runtime.Vendor);
        }

        return turn.ChangesBeforeFollowUp.Count > 0
            ? $"{empty.What(runtime.Vendor)}; it was not continued, because {FilesystemSnapshot.Sentence(turn.ChangesBeforeFollowUp)}"
            : empty.What(runtime.Vendor);
    }

    /// <remarks>
    /// The advice is what a MODEL wrote, and it is written down — the record, the database, the reply, the card — so it
    /// passes the product's redaction first (S4b item 3), the source resolver's road: <see cref="Redaction.SafeSource"/>
    /// keeps the layout, cuts nothing, and fails closed to <see cref="Redaction.Redacted"/>.
    /// </remarks>
    private static QuestionRowRecord Answered(QuestionRowRecord start, string advice, TimeSpan elapsed, Usage usage, string note) =>
        advice.Trim().Length == 0
            ? Ended(start, RowOutcomes.Failed, "the row answered, and its answer carried no advice", elapsed, usage, note)
            : Ended(start, RowOutcomes.Answered, string.Empty, elapsed, usage, note) with { Advice = Redaction.SafeSource(advice.Trim()) };

    /// <remarks>
    /// The reason can carry a CLI's stderr (<see cref="ReviewerSummaryFactory.Describe"/> keeps its tail), so it is a
    /// written-down text like the advice: one line through <see cref="Redaction.SafeText"/>, bounded at the detail limit.
    /// </remarks>
    private static QuestionRowRecord Ended(QuestionRowRecord start, string status, string reason, TimeSpan elapsed, Usage usage, string note = "") =>
        start with
        {
            Status = status,
            Reason = Redaction.SafeText(reason, Redaction.DetailLimit),
            Seconds = Math.Round(elapsed.TotalSeconds, 1),
            TokensIn = usage.TokensIn,
            TokensOut = usage.TokensOut,
            CostUsd = usage.CostUsd,
            Note = usage.NotCaptured ? Joined(note, CostText.UsageNotCaptured) : note,
            EndedUtc = QuestionConsultStore.Stamp(DateTime.UtcNow),
        };

    private static string Joined(string one, string other) =>
        one.Length == 0 ? other : other.Length == 0 ? one : one + "; " + other;

    /// <summary>
    /// One ledger line per TURN — kind <c>question</c>, stage <c>Question</c> — so the Logs tab can total a row; its
    /// outcome is the turn's last launch's — or <see cref="Interrupted"/> when the turn was cut short — and its usage the
    /// turn's own, billed once.
    /// </summary>
    /// <remarks>The whole <see cref="Usage"/>, not its three scalars: the cached count and the not-captured / no-price
    /// markers belong on the line too (PR #692, CodeRabbit). And the reset a refused turn STATED (epic 5's code round of
    /// the "every round is counted" plan) — empty for an answer, an interrupted turn, and a refusal that named no time.</remarks>
    private void Record(RowLaunchInput input, string ranOn, LaunchOptions ranWith, string outcome, Usage usage, TimeSpan elapsed, string resetsUtc) =>
        ledger.RecordJob(
            string.Empty, input.Row.Provider.Provider, ModelRan.Of(ranOn, input.Settings.Model), Books.Role,
            outcome, elapsed, usage, Books.Kind, Books.Stage, ranWith, resetsUtc: resetsUtc);

    private void Remove(string scratch) => RemoveScratch(scratch, log);

    /// <summary>
    /// A question row's scratch removed: its Kimi homes junction-first (the row-less fallback keeps the home HERE, so this caller knows it may
    /// hold one — E5.3 decision g, judgement R6), then the shared deleter; a failure is logged, a lost link target as a warning, and a Kimi stop
    /// (a live tree) keeps the scratch for the six-hour scratch sweep, which asks the same probe.
    /// </summary>
    internal static void RemoveScratch(string scratch, Serilog.ILogger log)
    {
        if (scratch.Length > 0)
        {
            TryRemove(scratch, log);
        }
    }

    private static void TryRemove(string scratch, Serilog.ILogger log)
    {
        try
        {
            if (!KimiHomesDisposed(scratch, log))
            {
                return;
            }

            // The shared deleter: a home's read-only files go too, and a link in the folder is unlinked, never entered.
            Runners.Files.GitScratch.DeleteEvenIfReadOnly(scratch);
        }
        catch (Runners.Files.LinkTargetLostException e)
        {
            log.Warning("a question row's scratch directory at {Path} was not removed: a folder a link in it pointed at changed while the link was removed — {Reason}", scratch, e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Debug("a question row's scratch directory at {Path} could not be removed yet: {Reason}", scratch, e.Message);
        }
    }

    /// <summary>D19's order for the Kimi homes a row's scratch may hold: every <c>kh-*</c> child disposed by <see cref="Runners.Kimi.KimiHome.DisposeAllUnder"/>; a stop is a warning and keeps the scratch whole.</summary>
    private static bool KimiHomesDisposed(string scratch, Serilog.ILogger log)
    {
        var stopped = false;
        Runners.Kimi.KimiHome.DisposeAllUnder(scratch, said =>
        {
            stopped = true;
            log.Warning("a question row's scratch directory at {Path} is kept for the scratch sweep: {Reason}", scratch, said);
        });

        return !stopped;
    }
}
