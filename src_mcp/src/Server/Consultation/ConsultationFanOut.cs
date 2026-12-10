using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Context;

namespace CoaiMcp.Server;

/// <summary>What a call that asks several consultants is made of: who is calling, the consultants configured for it, and the question.</summary>
internal sealed record GroupCall(TurnCaller Caller, IReadOnlyList<ConsultantChoice> Configured, string Repo, string Problem, IReadOnlyList<string> Files, string WorkItem);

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

    public async Task<string> AskAsync(GroupCall call, CancellationToken ct)
    {
        var slots = call.Configured.Select(choice => SlotOf(choice, call.Caller.Kind)).ToList();
        var askable = slots.OfType<Slot.Askable>().ToList();
        if (askable.Count == 0)
        {
            return refuse(
                "none of the consultants configured for this caller can be asked — " + string.Join("; ", slots.OfType<Slot.Refused>().Select(no => $"{no.Name}: {no.Why}"))
                + ". Nothing was sent anywhere", "ConsultationFanOut.NoneAskable");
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
        var ended = await RunAllAsync(seats, call, start, ct);
        // Back into the CONFIGURED order, the order of the fences and of the rows: the ended members came back in the order they were seated.
        var seated = new Queue<GroupMember>(ended);
        var members = slots.Select(slot => slot is Slot.Refused no ? Unasked(no) : seated.Dequeue()).ToList();

        // The GROUP gives the call back, once, and only when nobody answered (D10).
        if (ConsultationGroup.GivesTheCallBack(members))
        {
            counter.GiveBack(counted.Take, DateTime.UtcNow);
        }

        var alert = watch.Seen is { Count: > 0 } seen ? FilesystemSnapshot.Sentence(seen) : string.Empty;

        return JsonSerializer.Serialize(
            ConsultationGroup.Reply(group, settings.ConsultTurns, members, alert, counted.Note), ServerJsonContext.Default.ConsultGroupAnswer);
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

    /// <summary>A member that was never launched: refused by name, with no conversation of its own.</summary>
    private static GroupMember Unasked(Slot.Refused no) =>
        new(no.Name, string.Empty, no.Name, string.Empty, ConsultantStatuses.Refused) { Reason = no.Why, Launched = false };

    /// <summary>
    /// Runs every seat's turn at once. Only the caller's own cancellation leaves as an exception — and only after every record that is still
    /// <c>asking</c> has been settled, so no member can be left stuck by a call that was withdrawn.
    /// </summary>
    private async Task<GroupMember[]> RunAllAsync(IReadOnlyList<Seat> seats, GroupCall call, TurnStart start, CancellationToken ct)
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
    private async Task<GroupMember> RunOneAsync(Seat seat, GroupCall call, TurnStart start, CancellationToken ct)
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
