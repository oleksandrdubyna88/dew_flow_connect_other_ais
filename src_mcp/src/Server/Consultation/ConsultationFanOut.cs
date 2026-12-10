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
/// ONE <c>cons</c> call that asks several consultants at once (E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D4 to D7, D10, D11) —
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
/// <para><b>Accepted until E1.S5:</b> every member writes its health under the FIRST consultant's caller-kind key, through the call's gate; a
/// further consultant's own key is the health story's.</para>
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
    Serilog.ILogger log)
{
    /// <summary>A configured consultant as it stands: something that can be asked, or the sentence that says why not.</summary>
    private abstract record Slot(string Name)
    {
        public sealed record Askable(string Name, ProviderSettings Row, IConsultantRuntime Runtime) : Slot(Name);

        public sealed record Refused(string Name, string Why) : Slot(Name);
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

    /// <summary>A member of a follow-up as it stands: askable (with the record it continues), or the sentence that says why not.</summary>
    private sealed record Chosen(GroupSeat Seat, Slot.Askable? Who, string Why);

    public async Task<string> AskAsync(GroupCall call, CancellationToken ct)
    {
        var slots = call.Configured.Select(choice => SlotOf(choice, call.Caller.Kind)).ToList();
        var askable = slots.OfType<Slot.Askable>().ToList();
        if (askable.Count == 0)
        {
            return refuse(NoneAskable(slots), "ConsultationFanOut.NoneAskable");
        }

        // THE CALL IS COUNTED ONCE, LAST, immediately before anything is launched (D10) — the order a call that asks one has always kept, for the reason it states.
        var counted = counter.TryTake(call.Caller.Id, settings.ConsultCallsPerSession, DateTime.UtcNow);
        if (!counted.Allowed)
        {
            return refuse(counted.CapSentence(settings.ConsultCallsPerSession), "ConsultationFanOut.CapSpent");
        }

        var gate = new CallGate();
        var watch = new TreeWatch(gate);
        var caller = call.Caller with { CounterNote = counted.Note, Take = CounterTake.Nothing, Gate = gate };
        var group = ConsultationStore.NewId();
        var (sha, branch) = await context.HeadAsync(call.Repo, ct);
        var opening = new NewConsultation.Opening(call.Repo, sha, branch, DateTime.UtcNow, call.WorkItem, settings.ConsultTurns);
        var names = askable.Select(slot => slot.Name).ToList();
        var seats = askable.Select(slot => SeatOf(slot, caller, opening, group, names)).ToList();
        // Taken ONCE and shared: every consultant is shown the same tree, every comparison is against this snapshot, and the watch is the call's.
        var start = new TurnStart(await invariant.SnapshotAsync(call.Repo, ct), await shapedTree(call.Repo, ct)) { Watch = watch };

        // Membership is durable before ANY launch, under the repository lock (D7).
        foreach (var seat in seats)
        {
            store.Write(seat.Record);
        }

        log.Information("consultation group {Group}: asking {Count} consultants ({Names}) in {Repo}", group, seats.Count, string.Join(", ", names), call.Repo);
        // In the CONFIGURED order, the order of the fences and of the rows.
        var seated = new Queue<Seat>(seats);
        var places = slots.Select<Slot, Place>(slot => slot is Slot.Refused no ? new Place.Decided(Unasked(no)) : new Place.Runs(seated.Dequeue())).ToList();

        return await RunAndReplyAsync(group, new Ask(call.Repo, call.Problem, call.Files), places, start, counted, watch, ct);
    }

    /// <summary>
    /// Runs every seat at once, gives the call back when the GROUP says so, and writes the one reply. The members come back in the order they were
    /// seated and are put into their places in the reply, whatever the order they ended in.
    /// </summary>
    private async Task<string> RunAndReplyAsync(string group, Ask ask, IReadOnlyList<Place> places, TurnStart start, CounterOutcome counted, TreeWatch watch, CancellationToken ct)
    {
        var ended = await RunAllAsync([.. places.OfType<Place.Runs>().Select(run => run.Seat)], ask, start, ct);
        var seated = new Queue<GroupMember>(ended);
        var members = places.Select(place => place is Place.Decided decided ? decided.Member : seated.Dequeue()).ToList();

        // The GROUP gives the call back, once, and only when nobody answered (D10).
        if (ConsultationGroup.GivesTheCallBack(members))
        {
            counter.GiveBack(counted.Take, DateTime.UtcNow);
        }

        var alert = watch.Seen is { Count: > 0 } seen ? FilesystemSnapshot.Sentence(seen) : string.Empty;

        return JsonSerializer.Serialize(
            ConsultationGroup.Reply(group, settings.ConsultTurns, members, alert, counted.Note), ServerJsonContext.Default.ConsultGroupAnswer);
    }

    /// <summary>Whether this id is the id of a call that asked several — the records that carry it are the group (D7).</summary>
    public bool Holds(string id) => store.OfGroup(id).Count > 0;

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

        var chosen = GroupFollowUps.Seats(found).Select(seat => Choose(seat, call)).ToList();
        if (chosen.All(one => one.Who is null))
        {
            return refuse(GroupFollowUps.NoneCanTake(call.Group, chosen.Select(one => (one.Seat.Name, one.Why))), "ConsultationFanOut.NoneCanTake");
        }

        // THE CALL IS COUNTED ONCE, LAST, as a new call is (D10): a follow-up that nobody can take above counted nothing.
        var counted = counter.TryTake(call.Caller.Id, settings.ConsultCallsPerSession, DateTime.UtcNow);
        if (!counted.Allowed)
        {
            return refuse(counted.CapSentence(settings.ConsultCallsPerSession), "ConsultationFanOut.CapSpent");
        }

        var gate = new CallGate();
        var watch = new TreeWatch(gate);
        var caller = call.Caller with { CounterNote = counted.Note, Take = CounterTake.Nothing, Gate = gate };
        var seats = chosen.Where(one => one.Who is not null).Select(one => SeatOf(one.Who!, one.Seat.Record!, caller)).ToList();
        // The tree is shaped once, for the members that are re-sent it — a vendor that keeps the conversation is not (ConsultationTurnRunner.NeedsTheTree).
        var tree = seats.Any(seat => ConsultationTurnRunner.NeedsTheTree(seat.Record)) ? await shapedTree(call.Repo, ct) : string.Empty;
        var start = new TurnStart(await invariant.SnapshotAsync(call.Repo, ct), tree) { Watch = watch };
        log.Information("consultation group {Group}: follow-up to {Count} of {Total} consultants in {Repo}", call.Group, seats.Count, chosen.Count, call.Repo);
        var seated = new Queue<Seat>(seats);
        var places = chosen.Select<Chosen, Place>(one => one.Who is null ? new Place.Decided(Skipped(one)) : new Place.Runs(seated.Dequeue())).ToList();

        return await RunAndReplyAsync(call.Group, new Ask(call.Repo, call.Problem, call.Files), places, start, counted, watch, ct);
    }

    /// <summary>A member of a follow-up: the rules of a follow-up on one conversation, asked of this one, then what it resumes on today.</summary>
    private Chosen Choose(GroupSeat seat, GroupFollowUp call)
    {
        if (GroupFollowUps.Refusal(seat, call.Caller.Id, DateTime.UtcNow, settings.ConsultIdle, call.Problem) is { } why)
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
        };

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
        new(no.Name, string.Empty, no.Name, string.Empty, ConsultantStatuses.Refused) { Reason = no.Why, Launched = false };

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
        var clock = Stopwatch.StartNew();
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
                seat.Consultant, clock.Elapsed,
                ConsultationFailedTurns.Undecided(seat.Record, seat.Consultant, [], e, ConsultationFailing.KilledAs(callerCancelled: false, deadlinePassed: false, TimeSpan.Zero)),
                string.Empty);
        }

        Settled(seat, outcome);

        return ConsultationGroup.MemberOf(seat.Who.Name, seat.Who.Row.Provider, outcome) with { Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1) };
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
