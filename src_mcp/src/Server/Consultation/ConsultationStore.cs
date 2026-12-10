using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// One JSON file per consultation in the data directory both halves share — the escalation channel's
/// shape: written whole under the turn, read without forbidding a writer, a torn file is nothing.
/// </summary>
/// <param name="readObserved">
/// Told the path of every record or group file this store opens — a test's way to count what a lookup costs, by reads and never by time.
/// Nothing in production passes it.
/// </param>
public sealed class ConsultationStore(
    string dataDir,
    Action<string>? warn = null,
    Action<ConsultationRecord>? projected = null,
    Action<string>? readObserved = null)
{
    /// <summary>How long a finished consultation is kept for the log and the card before its file goes.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public string Directory => Path.Combine(dataDir, "consultations");

    /// <summary>A fresh id: a GUID's 32 hex digits, which is also a safe file name.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>An id a CALLER handed us is a file name only when it is shaped like one of ours.</summary>
    /// <remarks>
    /// It takes <c>string?</c> because one of its callers reads the id off a DESERIALISED record,
    /// where a JSON file with no <c>id</c> yields null however non-nullable the property is — the
    /// state the remark on <see cref="All"/> records having met in a live run. `Regex.IsMatch(null)`
    /// throws, `All` is what `Sweep` enumerates, and so one malformed file in the directory stopped
    /// the sweep for every record behind it. (CodeRabbit, on the pull request.)
    /// </remarks>
    public static bool IsWellFormedId(string? id) => RecordFiles.IsRecordId(id);

    public string PathFor(string id) => Path.Combine(Directory, $"{id}.json");

    /// <summary>Where the group indexes live — beside the records, in a folder of their own, so a listing of the records never meets one.</summary>
    public string GroupDirectory => Path.Combine(Directory, "groups");

    /// <summary>The index of a call that asked several consultants: <c>groups/&lt;group id&gt;.json</c>.</summary>
    public string GroupPathFor(string group) => Path.Combine(GroupDirectory, $"{group}.json");

    /// <summary>
    /// The record on disk, and the projection after it.
    /// </summary>
    /// <remarks>
    /// <para>ONE place, which is why the projection hangs here rather than in the service: every
    /// state a consultation reaches is written through this method — the turns, and the sweep that
    /// flips a dead <c>asking</c> record or closes an idle one. A projection wired in the service
    /// would have recorded the turns and silently missed both sweeps, so the log would show
    /// consultations that never ended.</para>
    /// <para>The file FIRST and the projection second, never the other way round: the file is the
    /// source of truth, and the database is a view of it that is allowed to be behind.</para>
    /// </remarks>
    public void Write(ConsultationRecord record)
    {
        System.IO.Directory.CreateDirectory(Directory);
        AtomicJson.Write(PathFor(record.Id), JsonSerializer.Serialize(record, ConsultationJsonContext.Default.ConsultationRecord));
        projected?.Invoke(record);
    }

    /// <summary>The record, or null for an id nobody wrote, a torn file, or one being replaced right now.</summary>
    public ConsultationRecord? Read(string id) =>
        IsWellFormedId(id) ? ReadFile(PathFor(id)) : null;

    /// <summary>
    /// Every consultation in the directory — and nothing else that happens to be JSON in it.
    /// </summary>
    /// <remarks>
    /// <b>The NAME is the guard.</b> A consultation file is named by a consultation id; anything else
    /// in this directory is not one, whatever it deserialises to. Found by story 2's live check: the
    /// local consultant's answer schema was written here, came back as a record with a null id and no
    /// status, and the sweep would then have written and deleted files named after nothing. The schema
    /// has moved out of this directory as well — both, because a shared data directory acquires files
    /// nobody planned for, and a reader that trusts an extension will meet the next one too.
    /// </remarks>
    public IReadOnlyList<ConsultationRecord> All()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return [];
        }

        return [.. System.IO.Directory.EnumerateFiles(Directory, "*.json")
            .Where(path => IsWellFormedId(Path.GetFileNameWithoutExtension(path)))
            .Select(ReadFile)
            .OfType<ConsultationRecord>()
            .Where(record => IsWellFormedId(record.Id))];
    }

    /// <summary>
    /// Whether <paramref name="id"/> is the id of a call that asked several consultants and NOT a record's own: one existence check each, no read and no
    /// scan. A member's record is asked first — that is the road every consultation took before several were asked — and only an id no record has is
    /// looked up as a group's.
    /// </summary>
    public bool IsGroup(string id) =>
        IsWellFormedId(id) && !File.Exists(PathFor(id)) && File.Exists(GroupPathFor(id));

    /// <summary>
    /// The index of a call that asked several consultants, written BEFORE any member is launched and beside the members' records: the group id and the
    /// ids of its members' records, in the order the call named them (E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D7 — the index is the
    /// deviation the code gate of 2026-12-10 decided; the plan first said "no group file"). The caller holds the repository lock.
    /// </summary>
    public void WriteGroup(string group, IReadOnlyList<string> memberIds)
    {
        System.IO.Directory.CreateDirectory(GroupDirectory);
        AtomicJson.Write(GroupPathFor(group), JsonSerializer.Serialize(new GroupIndex(group, memberIds), ConsultationJsonContext.Default.GroupIndex));
    }

    /// <summary>
    /// The records of one call that asked several consultants, in the order the call named them — and ONLY those: the index says which, so no other
    /// record is read. A member the index names whose record is gone is not in the list (the follow-up and the close say it is missing). Empty for an id
    /// that is no call's.
    /// </summary>
    public IReadOnlyList<ConsultationRecord> OfGroup(string group)
    {
        if (!IsGroup(group) || ReadIndex(group) is not { } index)
        {
            return [];
        }

        return [.. index.Members.Select(Read).OfType<ConsultationRecord>()];
    }

    /// <summary>The index of a group, or null when there is none, or it is torn — never the whole directory's records.</summary>
    private GroupIndex? ReadIndex(string group)
    {
        var path = GroupPathFor(group);
        Observe(path);

        return RecordFiles.Read(path, ConsultationJsonContext.Default.GroupIndex);
    }

    /// <summary>
    /// What a restarted server owes the records a previous one left: an <c>asking</c> record whose pid
    /// is gone — or that has sat <c>asking</c> past a turn's deadline, whatever its pid — becomes
    /// <c>interrupted</c> when it holds a handle and <c>failed</c> otherwise; an open record idle past
    /// its budget is closed and its handle dropped; a finished one past retention is deleted. Returns
    /// how many records changed or went.
    /// </summary>
    /// <remarks>
    /// The repository LOCK, taken per record before anything is rewritten, is what keeps a SECOND server
    /// sharing this directory from ending the first one's live consultation — the pid alone was never
    /// enough, since a turn can leave its own live server's pid on a record it never settled (2026-09-26).
    /// The same lock rule <c>SessionStore.SweepOrphanedRounds</c> follows.
    /// </remarks>
    public int Sweep(Func<int, bool> isAlive, DateTime nowUtc, TimeSpan idle, TimeSpan retention)
    {
        var changed = 0;
        foreach (var record in All())
        {
            changed += SweepOne(record, isAlive, nowUtc, idle, retention) ? 1 : 0;
        }

        return changed + SweepGroupIndexes(nowUtc, retention) + SweepAnswers(nowUtc, retention);
    }

    /// <summary>
    /// A group index goes once EVERY record it names is gone — the retention of its members is its own. An index younger than the retention is never
    /// removed: a call writes its index before its records, and a sweep must not take the membership of a call that is being set up.
    /// </summary>
    private int SweepGroupIndexes(DateTime nowUtc, TimeSpan retention)
    {
        if (!System.IO.Directory.Exists(GroupDirectory))
        {
            return 0;
        }

        var removed = 0;
        foreach (var path in System.IO.Directory.EnumerateFiles(GroupDirectory, "*.json").Where(file => IsWellFormedId(Path.GetFileNameWithoutExtension(file))))
        {
            removed += IsFinished(path, nowUtc, retention) && RecordFiles.Delete(path, warn, $"group index {Path.GetFileNameWithoutExtension(path)}") ? 1 : 0;
        }

        return removed;
    }

    private bool IsFinished(string indexPath, DateTime nowUtc, TimeSpan retention) =>
        nowUtc - File.GetLastWriteTimeUtc(indexPath) > retention
        && (ReadIndex(Path.GetFileNameWithoutExtension(indexPath)) is not { } index || index.Members.All(id => !File.Exists(PathFor(id))));

    /// <summary>
    /// The prompt and answer files a launch leaves behind, once they are older than any record —
    /// <see cref="ConsultantArtefactSweep"/>, which the question consultant's store shares.
    /// </summary>
    private int SweepAnswers(DateTime nowUtc, TimeSpan retention) =>
        ConsultantArtefactSweep.Sweep(Path.Combine(Directory, "answers"), nowUtc, retention, warn);

    /// <summary>
    /// One record's sweep: expired, orphaned by a dead process, or idle past its budget — decided while
    /// HOLDING the repository's lock, on the record as it is then.
    /// </summary>
    /// <remarks>
    /// <para>The lock is what every writer of a consultation in this repository takes: a follow-up
    /// takes it, re-reads the record and only then marks it <c>asking</c>. So a held lock means somebody
    /// is deciding about this repository right now, and the sweep leaves it to the next beat — the pid
    /// alone was not enough, since a second server in another container reads a live process as gone.
    /// (CodeRabbit and codex, earlier rounds.)</para>
    /// <para>And the decision is made on a FRESH read under that lock, not on the copy the enumeration
    /// handed in. The lock used to be taken and released just to check it was free, and the write
    /// came after, from the copy: a follow-up starting in between had its <c>asking</c> overwritten by a
    /// stale close. A sweep once per start made that window rare; a sweep every minute made it worth
    /// closing (<c>research/PLAN_consult_limits_kinds_and_help.md</c>, the code round).</para>
    /// <para>Expiry is decided the same way (CodeRabbit, the pull request): a lapsed consultation past
    /// retention can be given its verdict at any moment, so its delete, too, is decided on the record as it
    /// is under the lock.</para>
    /// </remarks>
    internal bool SweepOne(ConsultationRecord record, Func<int, bool> isAlive, DateTime nowUtc, TimeSpan idle, TimeSpan retention)
    {
        var rule = new SweepRule(isAlive, nowUtc, idle, retention);
        if (StepFor(record, rule).Action == SweepAction.Keep)
        {
            return false; // the cheap look, before any lock: most records are simply in use
        }

        using var held = RepositoryLock.TryTakeAsync(dataDir, record.RepoPath, TimeSpan.Zero).GetAwaiter().GetResult();

        return held is not null && Settled(record.Id, rule);
    }

    /// <summary>What one sweep compares a record against: who is alive, the time, and the two budgets.</summary>
    private readonly record struct SweepRule(Func<int, bool> IsAlive, DateTime NowUtc, TimeSpan Idle, TimeSpan Retention);

    /// <summary>What the sweep does to one record.</summary>
    private enum SweepAction { Keep, Delete, Rewrite }

    /// <summary>The action, and for <see cref="SweepAction.Rewrite"/> the record to write.</summary>
    private readonly record struct SweepStep(SweepAction Action, ConsultationRecord Record)
    {
        public static SweepStep Keep(ConsultationRecord record) => new(SweepAction.Keep, record);
    }

    /// <summary>Under the lock: the record re-read, and its step applied — a record gone since is left alone.</summary>
    private bool Settled(string id, SweepRule rule) =>
        Read(id) is { } now && Applied(StepFor(now, rule));

    private static SweepStep StepFor(ConsultationRecord record, SweepRule rule) =>
        record.IsOver ? ExpiryOf(record, rule) : LiveStepOf(record, rule);

    /// <summary>A finished record: deleted past retention, unless it is a legacy ordered one, which is kept.</summary>
    private static SweepStep ExpiryOf(ConsultationRecord record, SweepRule rule) =>
        !IsLegacyOrderedEvidence(record)
        && rule.NowUtc - Parse(record.EndedUtc.Length > 0 ? record.EndedUtc : record.UpdatedUtc, rule.NowUtc) > rule.Retention
            ? new SweepStep(SweepAction.Delete, record)
            : SweepStep.Keep(record);

    /// <summary>A running record: orphaned when its process is dead OR it sat asking past a turn's
    /// deadline; an open one closed when it sat idle past its budget.</summary>
    private static SweepStep LiveStepOf(ConsultationRecord record, SweepRule rule) =>
        record.Status == ConsultationStatuses.Asking
            ? AskingStepOf(record, rule)
            : (IdleFor(record, rule.NowUtc) > rule.Idle ? new SweepStep(SweepAction.Rewrite, Idled(record, rule.NowUtc, rule.Idle)) : SweepStep.Keep(record));

    /// <summary>
    /// An <c>asking</c> record's step: a candidate when its process is dead, or when it has sat
    /// <c>asking</c> longer than a turn may run.
    /// </summary>
    /// <remarks>
    /// <para>A genuinely running turn is protected by the repository's LOCK — held from the first
    /// snapshot to the last write, and taken here with a zero wait before anything is rewritten — never
    /// by its pid. The pid was not enough: a second server in another container reads a live process as
    /// gone, and, worse, a turn can leave its OWN server's pid on a record it never settled while that
    /// server runs on. Found live 2026-09-26 — the answer arrived, the record write failed, the turn
    /// left <c>asking</c> naming this alive server, <c>close_consult</c> refused it as running, and the
    /// pid rule kept it for ever.</para>
    /// <para>So the pid is one signal and the turn's DEADLINE is the other: a turn is bounded, and an
    /// <c>asking</c> record that has not advanced within the idle window — which the turn's own deadline
    /// sits well inside — is one no turn is still running for. Either way the lock, not this, is what
    /// confirms nobody is working before the record is touched, so a live turn whose lock is held is
    /// left alone even when flagged here.</para>
    /// </remarks>
    private static SweepStep AskingStepOf(ConsultationRecord record, SweepRule rule)
    {
        var serverGone = !rule.IsAlive(record.RunnerPid);

        return serverGone || IdleFor(record, rule.NowUtc) > rule.Idle
            ? new SweepStep(SweepAction.Rewrite, Orphaned(record, rule.NowUtc, serverGone))
            : SweepStep.Keep(record);
    }

    private bool Applied(SweepStep step) => step.Action switch
    {
        SweepAction.Delete => Deleted(step.Record),
        SweepAction.Rewrite => Rewritten(step.Record),
        _ => false,
    };

    private bool Rewritten(ConsultationRecord record)
    {
        Write(record);

        return true;
    }

    /// <summary>
    /// A turn nobody is running any more: <c>interrupted</c> when it can be resumed, <c>failed</c> when
    /// it cannot — and the reason says which fact ended it, a dead server or a passed deadline.
    /// </summary>
    /// <remarks>
    /// The HANDLE decides the status, and that is the whole distinction: the turn may have been accepted
    /// and paid for, so a conversation the vendor can still be asked to continue is not a failure — it
    /// is one nobody read the answer to. Extracted with <see cref="Idled"/> so the sweep above reads as
    /// the three states it walks. (CodeRabbit, on the pull request.)
    /// </remarks>
    private static ConsultationRecord Orphaned(ConsultationRecord record, DateTime nowUtc, bool serverGone)
    {
        var reason = serverGone ? Died : PastDeadline;

        return record.Handle.Length > 0
            ? record with { Status = ConsultationStatuses.Interrupted, Reason = reason, UpdatedUtc = Stamp(nowUtc) }
            : record with { Status = ConsultationStatuses.Failed, Reason = reason, EndedUtc = Stamp(nowUtc), UpdatedUtc = Stamp(nowUtc) };
    }

    /// <summary>A conversation nobody came back to: closed, and its vendor handle dropped.</summary>
    private static ConsultationRecord Idled(ConsultationRecord record, DateTime nowUtc, TimeSpan idle) =>
        // Through `Lapse`, so this path and the spent-budget one in the service reach the same
        // decision rather than being two chances to leave the outcome empty. (issue #309.)
        ConsultationClosing.Lapse(record) with
        {
            Status = ConsultationStatuses.Closed,
            Reason = $"idle for {idle.TotalMinutes:0} minutes — the vendor's conversation handle was dropped",
            Handle = string.Empty,
            EndedUtc = Stamp(nowUtc),
            UpdatedUtc = Stamp(nowUtc),
        };

    private const string Died = "the server running this turn died before the answer was read";

    private const string PastDeadline = "the turn ran past its deadline without settling — its server left the record behind";

    /// <summary>
    /// Whether a record is a legacy ordered (cadence or risk) consultation closed with a verdict. The cadence is gone in v2, but
    /// these records are collected data of older builds and are never reaped (append-only); v2 writes none.
    /// </summary>
    internal static bool IsLegacyOrderedEvidence(ConsultationRecord record) =>
        record.Kind != Core.Consultation.ConsultKinds.Stuck
        && record.IsOver
        && ConsultationOutcomes.IsVerdict(record.Outcome);

    /// <summary>A record past retention, removed — its decision made by <see cref="ExpiryOf"/>.</summary>
    /// <remarks>Retried on the next sweep — but SAID (codex, code round): <see cref="RecordFiles.Delete"/>.</remarks>
    private bool Deleted(ConsultationRecord record) => RecordFiles.Delete(PathFor(record.Id), warn, $"consultation {record.Id}");

    /// <summary>Since the last turn was answered — or since it started, for a record with no stamp at all.</summary>
    public static TimeSpan IdleFor(ConsultationRecord record, DateTime nowUtc) =>
        nowUtc - Parse(record.UpdatedUtc.Length > 0 ? record.UpdatedUtc : record.StartedUtc, nowUtc);

    public static string Stamp(DateTime utc) => RecordFiles.Stamp(utc);

    private static DateTime Parse(string stamp, DateTime fallback) => RecordFiles.Parse(stamp, fallback);

    /// <summary>Torn, busy, or half-written is null: not a consultation, and the next read may find it whole.</summary>
    private ConsultationRecord? ReadFile(string path)
    {
        Observe(path);

        return RecordFiles.Read(path, ConsultationJsonContext.Default.ConsultationRecord);
    }

    /// <summary>Tells the observer of a file that is there to be read; a path with no file opens nothing, so it costs nothing to count.</summary>
    private void Observe(string path)
    {
        if (readObserved is not null && File.Exists(path))
        {
            readObserved(path);
        }
    }
}
