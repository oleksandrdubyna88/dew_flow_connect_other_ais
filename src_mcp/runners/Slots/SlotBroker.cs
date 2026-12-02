using System.Diagnostics;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Platform;

namespace CoaiMcp.Runners.Slots;

/// <summary>One live reservation, as the answers name the holders: the slot, the job id, the MiB and the time it was written.</summary>
public sealed record SlotHolder(string Slot, string Holder, long Mb, DateTimeOffset At);

/// <summary>What the broker answered. A closed union: a slot taken, room for one (a peek), no slot, no memory, a refusal that names what is wrong, or a host with no slots.</summary>
public abstract record SlotAnswer
{
    private SlotAnswer()
    {
    }

    /// <summary>A slot file and its reservation, taken: the lease is the caller's, until it is released or its process dies.</summary>
    public sealed record Taken(SlotLease Lease) : SlotAnswer;

    /// <summary>A <see cref="SlotBroker.Peek"/> answer: a take now would get this slot. Nothing was taken.</summary>
    public sealed record Room(string Slot) : SlotAnswer;

    /// <summary>Every slot is held; the live holders are named.</summary>
    public sealed record NoSlot(IReadOnlyList<SlotHolder> Holders, string Sentence) : SlotAnswer;

    /// <summary>A slot is free and the memory test refuses; the slot file was let go, and no entry was written. The live holders are named.</summary>
    public sealed record NoMemory(IReadOnlyList<SlotHolder> Holders, string Sentence) : SlotAnswer;

    /// <summary>The folder, the ledger or the lock may not be used, or the memory cannot be read: nothing was guessed and nothing was taken.</summary>
    public sealed record Refused(string Sentence) : SlotAnswer;

    /// <summary>A host with no <c>flock</c> family: there are no slots here.</summary>
    public sealed record Unsupported(string Sentence) : SlotAnswer;
}

/// <summary>
/// A heavy slot held by one holder: the slot file held open (the kernel lets it go when this process dies) and its reservation in the ledger. <see cref="Release"/> drops the entry and closes the file; <see cref="Dispose"/> is the same. Nothing is decided from a process number.
/// </summary>
public sealed class SlotLease : IDisposable
{
    private readonly SlotBroker _broker;
    private readonly FileStream _file;
    private readonly SlotEntry _entry;
    private int _released;

    internal SlotLease(SlotBroker broker, FileStream file, SlotEntry entry)
    {
        _broker = broker;
        _file = file;
        _entry = entry;
    }

    public string Slot => _entry.Slot;

    public string Holder => _entry.Holder;

    public long EstimateMb => _entry.Mb;

    /// <summary>Drops this holder's entry (under <c>slots.lock</c>) and closes the slot file. Empty when the entry went; else the sentence that says why not — the file is closed either way, so the slot is free and the next taker drops the entry. A second call does nothing.</summary>
    public string Release()
    {
        if (Interlocked.Exchange(ref _released, 1) != 0)
        {
            return string.Empty;
        }

        try
        {
            return _broker.Drop(_entry);
        }
        finally
        {
            _file.Dispose();
        }
    }

    public void Dispose() => Release();
}

/// <summary>
/// A heavy slot and its RAM reservation, taken in ONE step under <c>slots.lock</c>, across processes and data folders (epoch 3 E5 section C): drop the entries whose slot file is free (their holder is dead), take a free slot file, run <see cref="SlotMath.Admit"/> with <see cref="MemInfo"/>,
/// write the ledger. An answer of no slot or no memory leaves no slot file held and no entry. A holder that dies frees its file with the kernel, so no wait and no pid decides anything.
/// </summary>
/// <remarks>
/// <para><b>Everything that looks at a slot file takes <c>slots.lock</c> first</b> — a take, a release, a peek, <see cref="Others"/> — so the probe that asks "is it free" (a try of the lock that lets go at once) never meets a taker and refuses it for a moment.</para>
/// <para><b>Linux and WSL only.</b> The slots are files held with <c>flock</c> through descriptors this project opens itself (no link followed). Any other host is answered <see cref="SlotAnswer.Unsupported"/>, as a coder is refused there already (E2).</para>
/// </remarks>
public sealed class SlotBroker
{
    /// <summary>The wait for <c>slots.lock</c>: 5 seconds at most.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(5);

    private readonly SlotDirectory _directory;
    private readonly SlotLedger _ledger;
    private readonly int _slots;
    private readonly MemInfo _memory;
    private readonly TimeProvider _clock;
    private readonly HostKind _host;
    private readonly TimeSpan _lockWait;

    /// <param name="directory">The slot folder, judged.</param>
    /// <param name="slots">How many slot files are used: 1 to 3 (<see cref="SlotMath.Count"/> decides, with the WSL ceiling).</param>
    /// <param name="memory">The reading of <c>MemAvailable</c>.</param>
    /// <param name="clock">The clock the entries are stamped by.</param>
    /// <param name="host">The host; defaults to this one. A seam for the answer of a host with no slots.</param>
    /// <param name="lockWait">The wait for the lock; defaults to <see cref="LockWait"/>.</param>
    public SlotBroker(SlotDirectory directory, int slots, MemInfo memory, TimeProvider? clock = null, HostKind? host = null, TimeSpan? lockWait = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slots, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slots, SlotDirectory.SlotNames.Count);
        _directory = directory;
        _ledger = new SlotLedger(directory);
        _slots = slots;
        _memory = memory;
        _clock = clock ?? TimeProvider.System;
        _host = host ?? HostKinds.Current;
        _lockWait = lockWait ?? LockWait;
    }

    private static bool HasSlots(HostKind host) => host is HostKind.Linux or HostKind.Wsl;

    // ---------- take, peek, others ----------

    /// <summary>Takes a slot and reserves <paramref name="estimateMb"/> MiB for <paramref name="holder"/> (a job id) in one step.</summary>
    public SlotAnswer Take(long estimateMb, string holder) => Decide(estimateMb, holder, take: true);

    /// <summary>Answers what <see cref="Take"/> would answer, and takes nothing: no slot file is held afterwards and the ledger is not written (not even to drop a dead holder's entry).</summary>
    public SlotAnswer Peek(long estimateMb) => Decide(estimateMb, string.Empty, take: false);

    /// <summary>The count of the OTHER live entries — the live holders but <paramref name="holder"/> — for <c>{jobs}</c>. When the ledger or the lock cannot be used the answer is 1: the conservative one (fewer jobs, never more).</summary>
    public int Others(string holder)
    {
        if (!HasSlots(_host) || TakeLock(out _) is not { } lockFile)
        {
            return 1;
        }

        using (lockFile)
        {
            return _ledger.Read() is LedgerRead.Book book ? Live(book.Value).Entries.Count(entry => entry.Holder != holder) : 1;
        }
    }

    /// <summary>The live holders now, for a status line. Empty when nothing is held or nothing can be read.</summary>
    public IReadOnlyList<SlotHolder> Holders()
    {
        if (!HasSlots(_host) || TakeLock(out _) is not { } lockFile)
        {
            return [];
        }

        using (lockFile)
        {
            return _ledger.Read() is LedgerRead.Book book ? Named(Live(book.Value).Entries) : [];
        }
    }

    private SlotAnswer Decide(long estimateMb, string holder, bool take)
    {
        if (!HasSlots(_host))
        {
            return new SlotAnswer.Unsupported($"there are no host-level slots on {_host}: they are files held with flock, on Linux and WSL");
        }

        if (take && !SlotLedger.IsJobId(holder))
        {
            return new SlotAnswer.Refused($"the holder '{Shown(holder)}' is not a job id (r, 14 digits, a dash and 8 lower-case hex digits)");
        }

        if (estimateMb is < 1 or > SlotLedger.MostEntryMb)
        {
            return new SlotAnswer.Refused($"the estimate is {estimateMb} MiB; it must be a whole number from 1 to {SlotLedger.MostEntryMb}");
        }

        var lockFile = TakeLock(out var why);
        if (lockFile is null)
        {
            return new SlotAnswer.Refused(why);
        }

        using (lockFile)
        {
            return _ledger.Read() switch
            {
                LedgerRead.Book book => Under(book.Value, estimateMb, holder, take),
                LedgerRead.Refused refused => new SlotAnswer.Refused(refused.Sentence),
                _ => new SlotAnswer.Refused("the ledger could not be read"),
            };
        }
    }

    /// <summary>The one step, under <c>slots.lock</c>: the live book, then a slot, then the memory test, then the ledger.</summary>
    private SlotAnswer Under(SlotBook read, long estimateMb, string holder, bool take)
    {
        var live = Live(read);
        var prune = take && (live.Entries.Count != read.Entries.Count || live.CapacityMb != read.CapacityMb);
        if (take && live.Entries.FirstOrDefault(entry => entry.Holder == holder) is { } already)
        {
            return new SlotAnswer.Refused($"{holder} already holds {already.Slot}; a job holds one slot");
        }

        if (_memory.AvailableMb() is not { } available)
        {
            return new SlotAnswer.Refused("MemAvailable of /proc/meminfo cannot be read, so no reservation is made on a guess");
        }

        var (slot, file, unusable) = FreeSlot(live, take);
        if (slot.Length == 0)
        {
            return Cleaned(live, prune, new SlotAnswer.NoSlot(Named(live.Entries), NoSlotSentence(live, unusable)));
        }

        var entry = new SlotEntry(slot, estimateMb, holder, _clock.GetUtcNow());
        switch (SlotMath.Admit(live, entry, available))
        {
            case SlotAdmission.Admitted admitted:
                return take ? Written(admitted.Book, entry, file!) : new SlotAnswer.Room(slot);
            case SlotAdmission.NoMemory noMemory:
                file?.Dispose();

                return Cleaned(live, prune, new SlotAnswer.NoMemory(Named(live.Entries), noMemory.Sentence));
            default:
                file?.Dispose();

                return new SlotAnswer.Refused("the memory test gave no answer");
        }
    }

    private SlotAnswer Written(SlotBook admitted, SlotEntry entry, FileStream file)
    {
        if (_ledger.Write(admitted) is { Length: > 0 } sentence)
        {
            file.Dispose();

            return new SlotAnswer.Refused(sentence);
        }

        return new SlotAnswer.Taken(new SlotLease(this, file, entry));
    }

    /// <summary>The answer, after the pruned book is written when a taker found dead entries (a peek never writes). A write that fails here changes no answer: the next take prunes again.</summary>
    private SlotAnswer Cleaned(SlotBook live, bool write, SlotAnswer answer)
    {
        if (write)
        {
            _ = _ledger.Write(live);
        }

        return answer;
    }

    // ---------- the pieces ----------

    /// <summary>The book without the entries whose slot file is free: their holder is dead. An entry whose file cannot be probed is kept — never dropped on a guess. An empty book keeps no capacity.</summary>
    private SlotBook Live(SlotBook book)
    {
        var live = book.Entries.Where(entry => _directory.Probe(entry.Slot) != LockProbe.Free).ToList();

        return live.Count == 0 ? SlotBook.Empty : new SlotBook(book.CapacityMb, live);
    }

    /// <summary>The first slot name, of the first <c>slots</c>, that is free: held by this take when <paramref name="take"/> (its stream is the second answer), or only seen free for a peek. Empty when none is.</summary>
    private (string Slot, FileStream? File, string Unusable) FreeSlot(SlotBook live, bool take)
    {
        // The refusal of the FIRST slot file that may not be used (a link, a FIFO, a file of another owner...): its sentence names the path and the cure, and the NoSlot answer keeps it (verify E5-S2).
        var unusable = string.Empty;
        foreach (var name in SlotDirectory.SlotNames.Take(_slots))
        {
            if (live.Entries.Any(entry => entry.Slot == name))
            {
                continue;
            }

            if (!take)
            {
                if (_directory.Probe(name, out var why) == LockProbe.Free)
                {
                    return (name, null, string.Empty);
                }

                unusable = unusable.Length > 0 ? unusable : why;

                continue;
            }

            switch (_directory.Take(name))
            {
                case Hold.Taken taken:
                    return (name, taken.Stream, string.Empty);
                case Hold.Unusable bad when unusable.Length == 0:
                    unusable = bad.Cause.Message;
                    break;
            }
        }

        return (string.Empty, null, unusable);
    }

    /// <summary><c>slots.lock</c>, held, or null with <paramref name="why"/> when it was not free within the wait or may not be used.</summary>
    private FileStream? TakeLock(out string why)
    {
        var path = System.IO.Path.Combine(_directory.Path, SlotDirectory.LockName);
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            switch (_directory.Take(SlotDirectory.LockName))
            {
                case Hold.Taken taken:
                    why = string.Empty;

                    return taken.Stream;
                case Hold.Busy when Stopwatch.GetElapsedTime(started) < _lockWait:
                    Thread.Sleep(Random.Shared.Next(2, 8));
                    break;
                case Hold.Busy:
                    why = $"{path} was not free for {_lockWait.TotalSeconds:0.#} seconds; another process holds it, so nothing was taken";

                    return null;
                case Hold.Unusable unusable:
                    why = unusable.Cause.Message;

                    return null;
                default:
                    why = $"{path} could not be taken";

                    return null;
            }
        }
    }

    /// <summary>
    /// Drops the entries of dead holders NOW (epoch 3 E5 s5 t3, plan gate F3 step 4): under the lock, every entry whose slot file is free is removed from the ledger. A taker does this on its way; the recovery of a dead run asks for it so that nothing waits for the next taker. Empty when done, else the sentence.
    /// </summary>
    public string DropDead()
    {
        if (!HasSlots(_host))
        {
            return string.Empty;
        }

        if (TakeLock(out var why) is not { } lockFile)
        {
            return why;
        }

        using (lockFile)
        {
            if (_ledger.Read() is not LedgerRead.Book book)
            {
                return "the ledger could not be read, so the entries of dead holders were not dropped";
            }

            var live = Live(book.Value);

            return live.Entries.Count == book.Value.Entries.Count ? string.Empty : _ledger.Write(live);
        }
    }

    /// <summary>Drops one entry of the ledger under the lock; the lease's own release. Empty when done.</summary>
    internal string Drop(SlotEntry entry)
    {
        if (!HasSlots(_host) || TakeLock(out _) is not { } lockFile)
        {
            return "slots.lock was not free; the slot file is closed, so the next take drops the entry";
        }

        using (lockFile)
        {
            if (_ledger.Read() is not LedgerRead.Book book)
            {
                return "the ledger could not be read; the slot file is closed, so the next take drops the entry";
            }

            var rest = book.Value.Entries.Where(held => held.Slot != entry.Slot || held.Holder != entry.Holder).ToList();

            return _ledger.Write(rest.Count == 0 ? SlotBook.Empty : new SlotBook(book.Value.CapacityMb, rest));
        }
    }

    private static IReadOnlyList<SlotHolder> Named(IEnumerable<SlotEntry> entries) =>
        [.. entries.Select(entry => new SlotHolder(entry.Slot, entry.Holder, entry.Mb, entry.At))];

    private string NoSlotSentence(SlotBook live, string unusable)
    {
        var refusal = unusable.Length > 0 ? $"; a slot file may not be used: {unusable}" : string.Empty;

        return live.Entries.Count == 0
            ? unusable.Length > 0
                ? $"no heavy slot could be taken: {unusable}"
                : $"no heavy slot could be taken: the {_slots} slot file(s) of {_directory.Path} are held by processes that wrote no entry"
            : $"no free heavy slot: {live.Entries.Count} of {_slots} are held — {string.Join("; ", live.Entries.Select(entry => $"{entry.Slot} by {entry.Holder} ({entry.Mb} MiB)"))}{refusal}";
    }

    private static string Shown(string text) => text.Length <= 40 ? text : text[..40] + "…";
}
