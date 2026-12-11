using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// Records how a consultation ENDED — the verb behind <c>cons_close</c> and the panel's <c>--close-consult</c> — and answers a sentence either way.
/// It takes either kind of id (E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D9): a consultant's own, which closes that one alone exactly as
/// it always did, or the id of a consultation that asked several, which records the outcome on every member that has no verdict yet.
/// </summary>
/// <remarks>
/// <para>Moved out of <see cref="ConsultationService"/> with its group arm, so the service did not grow. Its refusals go through the service's own
/// boundary (<paramref name="refuse"/>), so the census of refusal roads still has one point.</para>
/// <para><b>Under the same lock as a turn</b>, for the same reason: a close that read the record outside it could overwrite an answer being written
/// at that moment. <b>A repeat writes nothing</b> — a retry whose reply was lost must succeed, and a second <c>EndedUtc</c> would move the moment
/// the consultation ended to whenever the network failed.</para>
/// <para><b>A group is the records that carry its id</b> — there is no group file (D7). A short set (fewer records than the members name) says which are
/// missing and acts on those it found; it never takes the found ones for the whole consultation.</para>
/// </remarks>
/// <param name="callerOf">Who owns a consultation in a checkout (<c>ConsultationService.CallerOf</c>).</param>
/// <param name="clock">The instant a close is stamped with (<c>EndedUtc</c>, <c>UpdatedUtc</c>): the service's, so a test pins it. It arms no timer and nothing waits on it.</param>
/// <param name="refuse">The service's one refusal boundary: the sentence and the subject its notice is filed under.</param>
internal sealed class ConsultationCloser(
    PanelSettings settings,
    ConsultationStore store,
    Func<HomeSweepInputs> homeSweep,
    Func<string, string> callerOf,
    Func<string, string, string> refuse,
    Serilog.ILogger log,
    TimeProvider clock)
{
    private const string Site = "ConsultationCloser.CloseAsync";

    public async Task<string> CloseAsync(string repoPath, string consultationId, string outcome, string note, bool byPerson, CancellationToken ct)
    {
        var repo = repoPath.Trim();
        var id = consultationId.Trim();
        if (!ConsultationStore.IsWellFormedId(id))
        {
            return refuse($"'{id}' is not a consultation id", Site);
        }

        // WHICH consultation, before which lock. This read is outside the lock and nothing is decided from it: it answers one question — which
        // checkout does this consultation belong to — and everything below runs against the re-read under that checkout's own lock.
        var found = store.Read(id);
        var group = found is null ? store.OfGroup(id) : [];
        if (found is null && group.Count == 0)
        {
            return refuse($"no consultation {id} — it may have been swept after {ConsultationStore.Retention.TotalDays:0} days", Site);
        }

        var checkout = found?.RepoPath ?? group[0].RepoPath;
        // THE SUPPLIED PATH IS CHECKED, NEVER TRUSTED — and BEFORE any lock is taken: refusing from the record costs nothing, while refusing it
        // from behind a lock made somebody else's repository wait out this one's whole budget for a question it was never asked.
        if (!ConsultationService.SamePath(checkout, repo))
        {
            return refuse($"consultation {id} belongs to {checkout} — close it from there", Site);
        }

        // THE LOCK IS THE RECORD'S OWN, not the caller's spelling of it: two normalisers can disagree about what one path is (macOS, where /var
        // is a link), and two spellings of one checkout would then take two DIFFERENT locks and write while a turn in the same tree was running.
        using var held = await RepositoryLock.TryTakeAsync(settings.DataDir, checkout, RepositoryLock.DefaultWait, ct);
        if (held is null)
        {
            return refuse($"another consultation is running in {checkout} right now (waited {RepositoryLock.DefaultWait.TotalSeconds:0} s) — try again in a moment", Site);
        }

        // RE-READ under the lock: a turn may have answered, failed or been swept in between, and every decision below is about the record as it is NOW.
        return found is null ? CloseGroup(id, repo, outcome.Trim(), note, byPerson) : CloseOne(id, repo, outcome.Trim(), note, byPerson);
    }

    private string CloseOne(string id, string repo, string word, string note, bool byPerson)
    {
        var record = store.Read(id);
        if (record is null)
        {
            return refuse($"no consultation {id} — it may have been swept after {ConsultationStore.Retention.TotalDays:0} days", Site);
        }

        if (ConsultationClosing.Refusal(record, callerOf(repo), word, byPerson) is { } refusal)
        {
            return refuse(refusal, Site);
        }

        if (!ConsultationClosing.Writes(record, word))
        {
            // A SUCCESS, not a refusal: the reply to the first attempt was lost, and the caller is asking again with the same word.
            return Json(new CloseAnswer(id, word, Recorded: false, $"consultation {id} was already recorded as '{word}'"));
        }

        Write(record, word, note, byPerson);

        return Json(new CloseAnswer(id, word, Recorded: true, $"consultation {id} is recorded as '{word}'"));
    }

    /// <summary>The outcome on every member of a call that asked several: the table decides, this writes what it says.</summary>
    private string CloseGroup(string group, string repo, string word, string note, bool byPerson)
    {
        var records = store.OfGroup(group);
        if (records.Count == 0)
        {
            return refuse($"no consultation {group} — it may have been swept after {ConsultationStore.Retention.TotalDays:0} days", Site);
        }

        if (ConsultationClosing.OfTheCall(records[0], callerOf(repo), word, byPerson) is { } refusal)
        {
            return refuse(refusal.Replace(records[0].Id, group, StringComparison.Ordinal), Site);
        }

        var plan = ConsultationGroupClosing.Plan(GroupFollowUps.Seats(records), word);
        if (!ConsultationGroupClosing.Succeeds(plan))
        {
            return refuse(ConsultationGroupClosing.Refusal(group, word, plan), Site);
        }

        foreach (var member in plan.Where(member => member.Recorded))
        {
            Write(member.Seat.Record!, word, note, byPerson);
        }

        var written = plan.Count(member => member.Recorded);
        var said = written == 0
            ? $"consultation {group} was already recorded as '{word}'"
            : $"consultation {group} is recorded as '{word}' on {written} of {plan.Count} consultants";

        return Json(new CloseAnswer(group, word, Recorded: written > 0, said)
        {
            Consultants = [.. plan.Select(member => new ClosedMember(member.Seat.Name, member.Seat.Record?.Id, member.Recorded, member.Said))],
        });
    }

    private void Write(ConsultationRecord record, string word, string note, bool byPerson)
    {
        var nowUtc = ConsultationStore.Stamp(clock.GetUtcNow().UtcDateTime);
        store.Write(record with
        {
            Outcome = word,
            OutcomeBy = byPerson ? ConsultationSources.Person : ConsultationSources.Caller,
            Status = ConsultationStatuses.Closed,
            // The REASON is never overwritten: it says why the consultation stopped, and a close says how it ended. A record the sweep closed keeps
            // its sentence about the budget and gains a verdict beside it. Only a record that had none gets this one.
            Reason = record.Reason.Length > 0 ? record.Reason : Ended(word, note, byPerson),
            EndedUtc = record.EndedUtc.Length > 0 ? record.EndedUtc : nowUtc,
            UpdatedUtc = nowUtc,
        });

        // Its coai-owned home goes as it closes (D17, D20) — under the lock, so no turn of it is running.
        ConsultantHomeSweep.RemoveNow(homeSweep(), record.Id, problem => log.Warning("{Problem}", problem));
    }

    /// <summary>The sentence a close leaves behind when nothing had closed the consultation before.</summary>
    private static string Ended(string outcome, string note, bool byPerson) =>
        note.Trim().Length > 0
            ? $"{(byPerson ? "closed by hand" : "closed by the caller")} as {outcome}: {note.Trim()}"
            : $"{(byPerson ? "closed by hand" : "closed by the caller")} as {outcome}";

    private static string Json(CloseAnswer answer) => JsonSerializer.Serialize(answer, ServerJsonContext.Default.CloseAnswer);
}
