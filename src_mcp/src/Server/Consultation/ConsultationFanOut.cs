using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Context;

namespace CoaiMcp.Server;

/// <summary>What a call that asks several consultants is made of: who is calling, the consultants configured for it, and the question.</summary>
internal sealed record GroupCall(TurnCaller Caller, IReadOnlyList<ConsultantChoice> Configured, string Repo, string Problem, IReadOnlyList<string> Files, string WorkItem);

/// <summary>What a follow-up on a consultation's own id (the call's, not a member's) is made of: who is calling, the id, the checkout and the report.</summary>
internal sealed record GroupFollowUp(TurnCaller Caller, string Group, string Repo, string Problem, IReadOnlyList<string> Files);

/// <summary>
/// ONE <c>cons</c> call that asks several consultants at once (D4 to D7, D10, D11) —
/// each on its own conversation, all in parallel, each with its own deadline — and the one reply that tells how each of them ended.
/// </summary>
/// <remarks>
/// <para><b>The order, and why it is this one.</b> Everything below runs under the repository lock the caller already holds, which is held until
/// the last consultant has settled. (1) Each configured consultant is resolved; one that cannot be asked is refused BY NAME and the rest go on, and
/// a call in which none can be asked is refused before anything is counted. (2) The call is counted ONCE, last before anything is launched, exactly
/// as a call that asks one is (D10). (3) The head and the checkout's first snapshot and the shaped tree are taken ONCE, so every consultant is shown
/// the same tree and every comparison is against the same snapshot (D4). (4) Every member's record is written, with the group, its name and the
/// names of the whole group, BEFORE the first launch (D7): a call killed after any write leaves a membership that says who was meant to answer.
/// (5) The turns run with <see cref="Task.WhenAll{TResult}(IEnumerable{Task{TResult}})"/>, no scheduler cap — the <c>consask</c> precedent — and the caller's
/// cancellation stops them all.</para>
/// <para><b>The tree is watched by the call</b> (<see cref="TreeWatch"/>): the turn decides at its own comparisons, inside itself, because the
/// answered outcome is built after the record is written; this unit only hands every member the one watch.</para>
/// <para><b>The give-back is the group's</b> (D10). A member's failure never hands the call back by itself (its <see cref="TurnCaller.Take"/> is
/// nothing); the group gives it back ONCE, when nobody answered and every launched member failed in a way that gives it back
/// (<see cref="ConsultationGroup.GivesTheCallBack"/>). A partial call stays spent.</para>
/// <para><b>One member never ends the others.</b> A fault of one turn is that member's failure (<c>failed</c>, its record settled), and only the
/// caller's own cancellation leaves as an exception — after every record is settled.</para>
/// <para><b>A follow-up on the call's id</b> (E1.S4, D8; <see cref="FollowUpAsync"/>) reuses the same run: it picks the members that can still answer, one counter
/// take for the whole call, the same gate and watch, and the same reply with the members it could not ask listed as <c>skipped</c>.</para>
/// <para><b>Nothing a failed setup leaves behind.</b> The counter is taken before the setup (D10), so a setup that fails — an unwritable data directory, a snapshot
/// that throws — returns the take once, settles every record it had written as failed, and answers an error that names the step.</para>
/// </remarks>
internal sealed class ConsultationFanOut(
    PanelSettings settings,
    ConsultationTurnRunner turns,
    ConsultationFailedTurns failedTurns,
    ConsultationStore store,
    ConsultCallCounter counter,
    ContextAssembler context,
    FilesystemInvariant invariant,
    Func<ProviderSettings, string> vendorRefusal,
    Func<string, CancellationToken, Task<string>> shapedTree,
    Func<string, string, string> refuse,
    Serilog.ILogger log,
    TimeProvider clock,
    HelloDesk hello)
{
    /// <summary>The instant the call reads, from the injected clock — never the machine's own.</summary>
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>A configured consultant as it stands: something that can be asked, or the sentence that says why not.</summary>
    private abstract record Slot(string Name)
    {
        public sealed record Askable(string Name, ProviderSettings Row, IConsultantRuntime Runtime) : Slot(Name);

        public sealed record Refused(string Name, string Why) : Slot(Name)
        {
            /// <summary>The hello that said it does not answer, when that is why.</summary>
            public HelloState? Hello { get; init; }
        }
    }

    /// <summary>What a launched member is run from: its consultant and the record that was written for it.</summary>
    private sealed record Seat(Slot.Askable Who, TurnConsultant Consultant, ConsultationRecord Record);

    /// <summary>One place in the reply, in order: a member to run, or one already decided — refused before its launch, or skipped by a follow-up.</summary>
    private abstract record Place
    {
        public sealed record Runs(Seat Seat) : Place;

        public sealed record Decided(GroupMember Member) : Place;
    }

    /// <summary>The question every member of the call is asked.</summary>
    private sealed record Ask(string Repo, string Problem, IReadOnlyList<string> Files);

    /// <summary>What a call is made of once everything before its launch is done: the places in the reply, the one start, and the call's watch.</summary>
    private sealed record Prepared(string Group, Ask Ask, IReadOnlyList<Place> Places, TurnStart Start, TreeWatch Watch);

    /// <summary>
    /// How far the setup before a launch got: the step it is in, and every member whose record may be on disk. Only the setup's own catch reads it, to say
    /// WHAT failed and to settle what was written.
    /// </summary>
    private sealed class Progress
    {
        public string Step { get; set; } = string.Empty;

        public List<Seat> Written { get; } = [];
    }

    /// <summary>A member of a follow-up as it stands: askable (with the record it continues), or the sentence that says why not.</summary>
    private sealed record Chosen(GroupSeat Seat, Slot.Askable? Who, string Why)
    {
        /// <summary>The hello that said it does not answer, when that is why.</summary>
        public HelloState? Hello { get; init; }
    }

    /// <summary>Why this caller may ask nobody any more, or nothing: known before anybody is asked whether it answers.</summary>
    private string SpentSentence(TurnCaller caller)
    {
        var left = counter.Peek(caller.Id, settings.ConsultCallsPerSession, Now);

        return left.Allowed ? string.Empty : left.CapSentence(settings.ConsultCallsPerSession, settings.SettingsSource.Sentence());
    }

    public async Task<string> AskAsync(GroupCall call, CancellationToken ct)
    {
        if (SpentSentence(call.Caller) is { Length: > 0 } spent)
        {
            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(spent, "ConsultationFanOut.CapSpent");
        }

        var slots = (await Task.WhenAll(call.Configured.Select(choice => AnsweringAsync(SlotOf(choice, call.Caller.Kind), ct)))).ToList();
        var askable = slots.OfType<Slot.Askable>().ToList();
        if (askable.Count == 0)
        {
            call.Caller.Trace.Ended(string.Empty, [.. slots.OfType<Slot.Refused>().Select(Unasked)]);

            return refuse(NoneAskable(slots), "ConsultationFanOut.NoneAskable");
        }

        // THE CALL IS COUNTED ONCE, immediately before anything is launched (D10) — the order a call that asks one has always kept, for the reason it states.
        // What is set up between the take and the launch can fail, so the take is returned once when it does (SetUpFailed).
        var counted = counter.TryTake(call.Caller.Id, settings.ConsultCallsPerSession, Now);
        if (!counted.Allowed)
        {
            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(counted.CapSentence(settings.ConsultCallsPerSession, settings.SettingsSource.Sentence()), "ConsultationFanOut.CapSpent");
        }

        var progress = new Progress();
        Prepared prepared;
        try
        {
            prepared = await PreparedAsync(call, slots, askable, counted, progress, ct);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            SetUpFailed(progress, counted, e);
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(SetUpSentence(progress.Step, e), "ConsultationFanOut.SetUpFailed");
        }

        return await RunAndReplyAsync(prepared, counted, call.Caller.Trace, ct);
    }

    /// <summary>
    /// Everything before the first launch: the head, the one snapshot and the one shaped tree every member shares (D4), the group index and every member's
    /// record — written under the repository lock the caller holds, BEFORE any launch (D7).
    /// </summary>
    private async Task<Prepared> PreparedAsync(GroupCall call, IReadOnlyList<Slot> slots, IReadOnlyList<Slot.Askable> askable, CounterOutcome counted, Progress progress, CancellationToken ct)
    {
        var gate = new CallGate();
        var watch = new TreeWatch(gate);
        var caller = call.Caller with { CounterNote = counted.Note, Take = CounterTake.Nothing, Gate = gate };
        var group = ConsultationStore.NewId();
        progress.Step = "reading the checkout's head";
        var (sha, branch) = await context.HeadAsync(call.Repo, ct);
        var opening = new NewConsultation.Opening(call.Repo, sha, branch, Now, call.WorkItem, settings.ConsultTurns);
        var names = askable.Select(slot => slot.Name).ToList();
        var seats = askable.Select(slot => SeatOf(slot, caller, opening, group, names)).ToList();
        // Taken ONCE and shared: every consultant is shown the same tree, every comparison is against this snapshot, and the watch is the call's.
        progress.Step = "taking the checkout's first snapshot";
        var snapshot = await invariant.SnapshotAsync(call.Repo, ct);
        progress.Step = "shaping the working tree";
        var start = new TurnStart(snapshot, await shapedTree(call.Repo, ct)) { Watch = watch };

        // Membership is durable before ANY launch, under the repository lock (D7): the index first, so a call that stops after any record still has its members named.
        progress.Step = "writing the group index";
        store.WriteGroup(group, [.. seats.Select(seat => seat.Record.Id)]);
        foreach (var seat in seats)
        {
            progress.Step = $"writing the record of {seat.Who.Name}";
            progress.Written.Add(seat);
            store.Write(seat.Record);
        }

        log.Information("consultation group {Group}: asking {Count} consultants ({Names}) in {Repo}", group, seats.Count, string.Join(", ", names), call.Repo);
        // In the CONFIGURED order, the order of the fences and of the rows.
        var seated = new Queue<Seat>(seats);
        var places = slots.Select<Slot, Place>(slot => slot is Slot.Refused no ? new Place.Decided(Unasked(no)) : new Place.Runs(seated.Dequeue())).ToList();

        return new Prepared(group, new Ask(call.Repo, call.Problem, call.Files), places, start, watch);
    }

    /// <summary>
    /// A setup that failed leaves nothing behind: the take is returned ONCE, and every member whose record was written is settled as failed, so no half
    /// a group stays <c>asking</c>. Best effort for the records — the fault may be that the data directory cannot be written, and a record that stays
    /// <c>asking</c> is then swept as any other (<see cref="ConsultationStore.Sweep"/>).
    /// </summary>
    private void SetUpFailed(Progress progress, CounterOutcome counted, Exception fault)
    {
        log.Warning(fault, "consultation group: the setup failed while {Step}; the call is given back", progress.Step);
        foreach (var seat in progress.Written)
        {
            Unlaunched(seat, progress.Step);
        }

        counter.GiveBack(counted.Take, Now);
    }

    /// <summary>One member that was written and never launched, ended as failed with the step that stopped the call.</summary>
    private void Unlaunched(Seat seat, string step)
    {
        if (store.Read(seat.Record.Id) is not { Status: ConsultationStatuses.Asking } current)
        {
            return;
        }

        var stamp = ConsultationStore.Stamp(Now);
        failedTurns.Quietly(() => store.Write(current with
        {
            Status = ConsultationStatuses.Failed,
            Reason = $"the call could not be set up while {step} — nothing was launched for this consultant",
            FailureKind = ConsultFailureKinds.RecordFailed,
            FailureCure = "start a new consultation — nothing was sent to this consultant, and the call was given back",
            EndedUtc = stamp,
            UpdatedUtc = stamp,
        }));
    }

    /// <summary>What the caller reads when the setup failed: the step, the fault, and that nothing was sent or counted.</summary>
    private static string SetUpSentence(string step, Exception fault) =>
        $"the consultation could not be set up — {step} failed: {ConsultFailures.Safe(fault.Message)}. Nothing was sent to any consultant and the call was not counted";

    /// <summary>
    /// Runs every seat at once, gives the call back when the GROUP says so, and writes the one reply. The members come back in the order they were
    /// seated and are put into their places in the reply, whatever the order they ended in.
    /// </summary>
    private async Task<string> RunAndReplyAsync(Prepared prepared, CounterOutcome counted, CallTrace trace, CancellationToken ct)
    {
        trace.Asking(prepared.Group, prepared.Places.Select(place => place switch
        {
            Place.Runs { Seat: var seat } => CallTrace.Begun(seat.Who.Name, seat.Consultant.Model, seat.Record),
            Place.Decided { Member: var member } => member,
            _ => throw new InvalidOperationException("the union is closed"),
        }));
        var ended = await RunAllAsync([.. prepared.Places.OfType<Place.Runs>().Select(run => run.Seat)], prepared.Ask, prepared.Start, ct);
        var seated = new Queue<GroupMember>(ended);
        var members = prepared.Places.Select(place => place is Place.Decided decided ? decided.Member : seated.Dequeue()).ToList();

        // The GROUP gives the call back, once, and only when nobody answered (D10).
        trace.Ended(prepared.Group, members);
        if (ConsultationGroup.GivesTheCallBack(members))
        {
            counter.GiveBack(counted.Take, Now);
        }

        var alert = prepared.Watch.Seen is { Count: > 0 } seen ? FilesystemSnapshot.Sentence(seen) : string.Empty;

        return JsonSerializer.Serialize(
            ConsultationGroup.Reply(prepared.Group, settings.ConsultTurns, members, alert, counted.Note), ServerJsonContext.Default.ConsultGroupAnswer);
    }

    /// <summary>Whether this id is the id of a call that asked several — a group index carries it, and no record does (D7). One existence check each; no scan.</summary>
    public bool Holds(string id) => store.IsGroup(id);

    /// <summary>
    /// A follow-up on the consultation's own id (E1.S4, D8): the report goes, in parallel, to every member that can still answer, each on its own vendor
    /// conversation; a member that cannot is listed as <c>skipped</c> with its reason. The repeat rule and the rest are asked of each member. When none can
    /// take it the call is refused and nothing is counted; otherwise it counts ONE call, as a call that asks several always does.
    /// </summary>
    /// <remarks>Under the repository lock the caller holds, like <see cref="AskAsync"/>. A short set (a record missing) acts on the records it found.</remarks>
    public async Task<string> FollowUpAsync(GroupFollowUp call, CancellationToken ct)
    {
        var found = store.OfGroup(call.Group);
        if (found.Count == 0)
        {
            return refuse($"no consultation {call.Group} is known to this server — its records expired; start a new consultation", "ConsultationFanOut.FollowUpUnknown");
        }
        if (found[0].Caller != call.Caller.Id)
        {
            return refuse($"consultation {call.Group} belongs to another caller session — start a new consultation of your own", "ConsultationFanOut.FollowUpOtherCaller");
        }
        if (!ConsultationService.SamePath(found[0].RepoPath, call.Repo))
        {
            return refuse($"consultation {call.Group} belongs to {found[0].RepoPath}, not to {call.Repo} — a consultation is about ONE working tree; start a new consultation here", "ConsultationFanOut.FollowUpOtherRepo");
        }

        if (SpentSentence(call.Caller) is { Length: > 0 } spent)
        {
            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(spent, "ConsultationFanOut.CapSpent");
        }

        var chosen = (await Task.WhenAll(GroupFollowUps.Seats(found).Select(seat => AnsweringAsync(Choose(seat, call), ct)))).ToList();
        if (chosen.All(one => one.Who is null))
        {
            if (chosen.Exists(one => one.Hello is not null))
            {
                call.Caller.Trace.Ended(call.Group, [.. chosen.Select(Skipped)]);
            }

            return refuse(GroupFollowUps.NoneCanTake(call.Group, chosen.Select(one => (one.Seat.Name, one.Why))), "ConsultationFanOut.NoneCanTake");
        }

        // THE CALL IS COUNTED ONCE, LAST, as a new call is (D10): a follow-up that nobody can take above counted nothing. The take is returned once
        // when what is set up before the launch fails.
        var counted = counter.TryTake(call.Caller.Id, settings.ConsultCallsPerSession, Now);
        if (!counted.Allowed)
        {
            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(counted.CapSentence(settings.ConsultCallsPerSession, settings.SettingsSource.Sentence()), "ConsultationFanOut.CapSpent");
        }

        var progress = new Progress();
        Prepared prepared;
        try
        {
            prepared = await FollowUpPreparedAsync(call, chosen, counted, progress, ct);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            SetUpFailed(progress, counted, e);
            if (ct.IsCancellationRequested)
            {
                throw;
            }

            call.Caller.Trace.Ended(string.Empty, []);

            return refuse(SetUpSentence(progress.Step, e), "ConsultationFanOut.SetUpFailed");
        }

        return await RunAndReplyAsync(prepared, counted, call.Caller.Trace, ct);
    }

    /// <summary>The follow-up's own setup: the members that are asked, the tree shaped once for those re-sent it, and the one snapshot.</summary>
    private async Task<Prepared> FollowUpPreparedAsync(GroupFollowUp call, IReadOnlyList<Chosen> chosen, CounterOutcome counted, Progress progress, CancellationToken ct)
    {
        var gate = new CallGate();
        var watch = new TreeWatch(gate);
        var caller = call.Caller with { CounterNote = counted.Note, Take = CounterTake.Nothing, Gate = gate };
        var seats = chosen.Where(one => one.Who is not null).Select(one => SeatOf(one.Who!, one.Seat.Record!, caller)).ToList();
        // The tree is shaped once, for the members that are re-sent it — a vendor that keeps the conversation is not (ConsultationTurnRunner.NeedsTheTree).
        progress.Step = "shaping the working tree";
        var tree = seats.Any(seat => ConsultationTurnRunner.NeedsTheTree(seat.Record)) ? await shapedTree(call.Repo, ct) : string.Empty;
        progress.Step = "taking the checkout's first snapshot";
        var start = new TurnStart(await invariant.SnapshotAsync(call.Repo, ct), tree) { Watch = watch };
        log.Information("consultation group {Group}: follow-up to {Count} of {Total} consultants in {Repo}", call.Group, seats.Count, chosen.Count, call.Repo);
        var seated = new Queue<Seat>(seats);
        var places = chosen.Select<Chosen, Place>(one => one.Who is null ? new Place.Decided(Skipped(one)) : new Place.Runs(seated.Dequeue())).ToList();

        return new Prepared(call.Group, new Ask(call.Repo, call.Problem, call.Files), places, start, watch);
    }

    /// <summary>A member of a follow-up: the rules of a follow-up on one conversation, asked of this one, then what it resumes on today.</summary>
    private Chosen Choose(GroupSeat seat, GroupFollowUp call)
    {
        if (GroupFollowUps.Refusal(seat, call.Caller.Id, Now, settings.ConsultIdle, call.Problem) is { } why)
        {
            return new Chosen(seat, null, why);
        }

        return ConsultantResolver.Resumed(seat.Record!, settings.Consultants, settings.Providers) switch
        {
            ResolvedConsultant.Unavailable no => new Chosen(seat, null, no.Why),
            ResolvedConsultant.Definition definition => vendorRefusal(definition.Vendor) is { Length: > 0 } refused
                ? new Chosen(seat, null, refused)
                : new Chosen(seat, new Slot.Askable(seat.Name, definition.Vendor, ConsultantResolution.For(definition.Vendor.Identity())!), string.Empty),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    /// <summary>A member a follow-up did not ask: with its own id and turns when it has a record, and the reason.</summary>
    private static GroupMember Skipped(Chosen one) =>
        new(one.Seat.Name, one.Seat.Record?.Id ?? string.Empty, one.Seat.Record?.Vendor ?? string.Empty, one.Seat.Record?.Model ?? string.Empty, ConsultantStatuses.Skipped)
        {
            Turn = one.Seat.Record?.Turns.Count ?? 0,
            Reason = one.Why,
            Launched = false,
            Why = one.Hello?.Reason ?? string.Empty,
            SinceUtc = one.Hello?.SinceUtc ?? string.Empty,
            ResetUtc = one.Hello?.ResetUtc ?? string.Empty,
        };

    /// <summary>The slot, or a refused one when the hello says this consultant does not answer now.</summary>
    private async Task<Slot> AnsweringAsync(Slot slot, CancellationToken ct) =>
        slot is Slot.Askable who && await HelloOfAsync(who, ct) is { } refused
            ? new Slot.Refused(who.Name, HelloDesk.Sentence(refused)) { Hello = refused }
            : slot;

    private async Task<Chosen> AnsweringAsync(Chosen chosen, CancellationToken ct) =>
        chosen.Who is { } who && await HelloOfAsync(who, ct) is { } refused
            ? chosen with { Who = null, Why = HelloDesk.Sentence(refused), Hello = refused }
            : chosen;

    private async Task<HelloState?> HelloOfAsync(Slot.Askable who, CancellationToken ct) =>
        HelloDesk.SeatOf(who.Name, who.Row) is { } seat ? await hello.RefusedAsync(seat, ct) : null;

    /// <summary>The refusal of a call in which no configured consultant can be asked: each one by name and why.</summary>
    private static string NoneAskable(IEnumerable<Slot> slots) =>
        "none of the consultants configured for this caller can be asked — " + string.Join("; ", slots.OfType<Slot.Refused>().Select(no => $"{no.Name}: {no.Why}"))
        + ". Nothing was sent anywhere";

    /// <summary>
    /// Whether at least one of <paramref name="configured"/> could be asked right now, and when none can, the sentence a call would refuse with (E1.S5, D13): one
    /// consultant's own reason, as it always was; several, the one sentence that names each. Launches nothing.
    /// </summary>
    public ConsultPreflight Availability(IReadOnlyList<ConsultantChoice> configured, string kind)
    {
        var slots = configured.Select(choice => SlotOf(choice, kind)).ToList();

        return slots.OfType<Slot.Askable>().Any() ? new ConsultPreflight(true, string.Empty)
            : new ConsultPreflight(false, slots is [Slot.Refused only] ? only.Why : NoneAskable(slots));
    }

    private Slot SlotOf(ConsultantChoice choice, string kind)
    {
        var name = ConsultantRouting.NameOf(choice);

        return ConsultantResolver.Resolve(choice, kind, settings.Providers) switch
        {
            ResolvedConsultant.Unavailable no => new Slot.Refused(name, no.Why),
            ResolvedConsultant.Definition definition => vendorRefusal(definition.Vendor) is { Length: > 0 } why
                ? new Slot.Refused(name, why)
                : new Slot.Askable(name, definition.Vendor, ConsultantResolution.For(definition.Vendor.Identity())!),
            _ => throw new InvalidOperationException("the union is closed"),
        };
    }

    private static Seat SeatOf(Slot.Askable slot, TurnCaller caller, NewConsultation.Opening opening, string group, IReadOnlyList<string> names)
    {
        var consultant = new TurnConsultant(slot.Runtime, slot.Row, slot.Row.Model, caller);
        var record = NewConsultation.Record(consultant, opening) with { Group = group, Consultant = slot.Name, Members = names, RunnerPid = Environment.ProcessId };

        return new Seat(slot, consultant, record);
    }

    /// <summary>A member that continues the conversation it already has: its record as it stands, on the vendor frozen on it.</summary>
    private static Seat SeatOf(Slot.Askable slot, ConsultationRecord record, TurnCaller caller) =>
        new(slot, new TurnConsultant(slot.Runtime, slot.Row, slot.Row.Model, caller), record);

    /// <summary>A member that was never launched: refused by name, with no conversation of its own.</summary>
    private static GroupMember Unasked(Slot.Refused no) =>
        new(no.Name, string.Empty, no.Name, string.Empty, ConsultantStatuses.Refused)
        {
            Model = no.Hello?.Model ?? string.Empty,
            Reason = no.Why,
            Launched = false,
            Why = no.Hello?.Reason ?? string.Empty,
            SinceUtc = no.Hello?.SinceUtc ?? string.Empty,
            ResetUtc = no.Hello?.ResetUtc ?? string.Empty,
        };

    /// <summary>
    /// Runs every seat's turn at once. Only the caller's own cancellation leaves as an exception — and only after every record that is still
    /// <c>asking</c> has been settled, so no member can be left stuck by a call that was withdrawn.
    /// </summary>
    private async Task<GroupMember[]> RunAllAsync(IReadOnlyList<Seat> seats, Ask call, TurnStart start, CancellationToken ct)
    {
        try
        {
            return await Task.WhenAll(seats.Select(seat => RunOneAsync(seat, call, start, ct)));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            foreach (var seat in seats)
            {
                Withdrawn(seat);
            }

            throw;
        }
    }

    /// <summary>One member's turn, ended as a value. A fault of the turn is this member's failure, never the call's.</summary>
    private async Task<GroupMember> RunOneAsync(Seat seat, Ask call, TurnStart start, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        TurnOutcome outcome;
        try
        {
            outcome = await turns.RunAsync(seat.Consultant, seat.Record, call.Repo, call.Problem, call.Files, start, ct);
        }
        catch (Exception e) when (e is not OutOfMemoryException && !ct.IsCancellationRequested)
        {
            // A fault before the turn's own guard (a place that could not be made, a snapshot that threw): the member's record is settled as the
            // turn's catch-all settles it, and the other members go on.
            log.Warning(e, "consultation group {Group}: {Consultant} faulted before its turn ended", seat.Record.Group, seat.Who.Name);
            outcome = failedTurns.AfterTheLaunch(
                seat.Consultant, stopwatch.Elapsed,
                ConsultationFailedTurns.Undecided(seat.Record, seat.Consultant, [], e, ConsultationFailing.KilledAs(callerCancelled: false, deadlinePassed: false, TimeSpan.Zero)),
                string.Empty);
        }

        Settled(seat, outcome);

        return ConsultationGroup.MemberOf(seat.Who.Name, seat.Who.Row.Provider, outcome) with { Seconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 1) };
    }

    /// <summary>
    /// A member refused BEFORE its launch leaves its record as the group wrote it — <c>asking</c> — because the turn writes nothing for a launch that
    /// never happened. Its record is then the failure it was refused with, so nothing stays stuck.
    /// </summary>
    private void Settled(Seat seat, TurnOutcome outcome)
    {
        if (outcome is TurnOutcome.Failed failed && store.Read(seat.Record.Id) is { Status: ConsultationStatuses.Asking })
        {
            failedTurns.Quietly(() => store.Write(failed.Failure.Next));
        }
    }

    private void Withdrawn(Seat seat)
    {
        if (store.Read(seat.Record.Id) is { Status: ConsultationStatuses.Asking } current)
        {
            failedTurns.Quietly(() => store.Write(ConsultationFailing.Withdrawn(ConsultationFailedTurns.Facts(current, seat.Consultant, string.Empty, Usage.None))));
        }
    }
}
