using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Hooks;

/// <summary>What one call found in the window store: it won the reservation, or it must print nothing.</summary>
internal abstract record WindowDecision
{
    /// <summary>This call reserved the window. It is the one call of the session that may answer.</summary>
    public sealed record Winner(DateTimeOffset ReservedUtc, DateTimeOffset WindowEndsUtc) : WindowDecision;

    /// <summary>The call is not the winner: the person gets Claude Code's own widget. <see cref="Why"/> is a code word.</summary>
    public sealed record NotWinner(string Why) : WindowDecision;

    private WindowDecision() { }
}

/// <summary>
/// The window of one session (epoch 4 E1 SPEC C): coai answers at most one call of a session in 30 minutes. The state is one small file for
/// each session, <c>&lt;dataDir&gt;/ask-hook/&lt;sha256(session_id)&gt;.json</c>.
/// </summary>
/// <remarks>
/// <para><b>The atomic operation is the exclusive open of ONE lock file</b>, <c>ask-hook/window.lock</c> (<see cref="HeldFile"/>). It is never
/// deleted, so it is the same lock whatever happens to a state file. A lock on the state file itself was refused by the plan gate: the sweep
/// deletes that file, and a second process could then lock a NEW file with the same name while the first still held the old one.</para>
/// <para>Every read, every reservation and every delete of the sweep runs under that lock, for the length of one read and one write. The lock
/// is never held while rows run (the reservation is written, the lock is given back, then the rows start). A lock that cannot be had in
/// <see cref="LockWait"/>, a state file that cannot be read and a file with content this build does not know all make the call NOT the winner:
/// the hook fails open.</para>
/// <para>The residual: <see cref="HeldFile"/> is an advisory <c>flock</c> on Unix, honoured between .NET processes — every holder here is
/// one — and not across the WSL/Windows boundary, which a data folder on one side never crosses.</para>
/// <para>A reservation stays when the winner cannot answer (no majority, every row failed, the deadline): the window ends 30 minutes after
/// <c>reservedUtc</c> whatever happened, so a killed winner leaves no state without an end.</para>
/// <para>Growth (SPEC H): one file under 300 bytes for each session, and the lock file. A winner removes at most <see cref="SweepLimit"/> state
/// files older than <see cref="SweepAge"/> whose window has ended.</para>
/// </remarks>
internal sealed class QuestionWindowStore(string dataDir, TimeProvider clock)
{
    /// <summary>The window: 30 minutes from the reservation. The owner's number — a named constant, not a setting (SPEC C, I).</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(30);

    /// <summary>The longest a call waits for the lock. The lock is held for one small read and write, so a longer wait means something is wrong.</summary>
    public static readonly TimeSpan LockWait = TimeSpan.FromSeconds(2);

    /// <summary>A state file is a candidate for the sweep only when its last write is older than this.</summary>
    public static readonly TimeSpan SweepAge = TimeSpan.FromDays(7);

    /// <summary>The most state files one sweep removes.</summary>
    public const int SweepLimit = 50;

    /// <summary>The state a reservation is written with. Another word in a file is content this build does not know.</summary>
    public const string Answering = "answering";

    /// <summary>A state file never needs more than this; a bigger file is not ours.</summary>
    private const int MaxStateBytes = 1024;

    private const string FolderName = "ask-hook";

    private const string LockName = "window.lock";

    /// <summary>The folder of the state files. A call with no legal session id never makes it.</summary>
    public string Folder => Path.Combine(dataDir, FolderName);

    /// <summary>The lock file of the folder.</summary>
    public string LockPath => Path.Combine(Folder, LockName);

    /// <summary>The state file of a session. The id is hashed and never a part of a path as given.</summary>
    public string StatePathOf(string sessionId) =>
        Path.Combine(Folder, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sessionId))) + ".json");

    /// <summary>Reserves the window for <paramref name="sessionId"/> when none is open. Never throws for a reason of the disk.</summary>
    public WindowDecision TryReserve(string sessionId, CancellationToken ct = default)
    {
        try
        {
            return Locked(ct, () => Reserve(sessionId)) ?? new WindowDecision.NotWinner("lock-not-taken");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new WindowDecision.NotWinner("store-unusable");
        }
    }

    /// <summary>
    /// Removes state files older than <see cref="SweepAge"/> whose window has ended, at most <see cref="SweepLimit"/>. Each file is read AGAIN under the
    /// lock just before its delete, and deleted only when its window has ended — so a reservation made since the listing is never removed.
    /// </summary>
    /// <returns>How many files were removed.</returns>
    public int Sweep(CancellationToken ct = default)
    {
        try
        {
            var candidates = Directory.Exists(Folder)
                ? Directory.EnumerateFiles(Folder, "*.json").Where(IsOldFile).Take(SweepLimit).ToList()
                : [];

            return candidates.Count(file => Locked(ct, () => RemoveIfEnded(file)) is true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> under the exclusive lock of the folder, or answers null when the lock cannot be had in <see cref="LockWait"/>.
    /// The lock is for short work: never pass rows, a model or a wait into it.
    /// </summary>
    internal T? Locked<T>(CancellationToken ct, Func<T> action)
    {
        Directory.CreateDirectory(Folder);
        if (HeldFile.TakeWithin(LockPath, LockWait, ct: ct) is not Hold.Taken taken)
        {
            return default;
        }

        using (taken.Stream)
        {
            return action();
        }
    }

    private WindowDecision Reserve(string sessionId)
    {
        var path = StatePathOf(sessionId);
        var now = clock.GetUtcNow();
        switch (ReadState(path))
        {
            case StateRead.Unknown:
                return new WindowDecision.NotWinner("state-unknown");
            case StateRead.Held held when held.WindowEndsUtc > now:
                return new WindowDecision.NotWinner("window-open");
        }

        var ends = now + Window;
        AtomicFile.Write(path, StateText(now, ends));
        _ = SweepUnderLock();

        return new WindowDecision.Winner(now, ends);
    }

    /// <summary>The sweep of a winner that holds the lock already: the same removal, no second take of the lock.</summary>
    private int SweepUnderLock() =>
        Directory.Exists(Folder) ? Directory.EnumerateFiles(Folder, "*.json").Where(IsOldFile).Take(SweepLimit).Count(RemoveIfEnded) : 0;

    /// <summary>A file is a candidate for the sweep when its last write is older than <see cref="SweepAge"/> — a cheap listing filter; the state decides.</summary>
    private bool IsOldFile(string path) => File.GetLastWriteTimeUtc(path) < clock.GetUtcNow().UtcDateTime - SweepAge;

    private bool RemoveIfEnded(string path)
    {
        if (ReadState(path) is not StateRead.Held held || held.WindowEndsUtc > clock.GetUtcNow())
        {
            return false;
        }

        File.Delete(path);

        return true;
    }

    private static string StateText(DateTimeOffset reserved, DateTimeOffset ends) =>
        $"{{\"state\":\"{Answering}\",\"reservedUtc\":\"{Iso(reserved)}\",\"windowEndsUtc\":\"{Iso(ends)}\"}}";

    private static string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private abstract record StateRead
    {
        public sealed record Missing : StateRead;

        public sealed record Unknown : StateRead;

        public sealed record Held(DateTimeOffset WindowEndsUtc) : StateRead;
    }

    /// <summary>A missing file is no state; a file that is not exactly what <see cref="StateText"/> writes is unknown content, and unknown content is never overwritten.</summary>
    private static StateRead ReadState(string path)
    {
        if (!File.Exists(path))
        {
            return new StateRead.Missing();
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > MaxStateBytes)
            {
                return new StateRead.Unknown();
            }

            using var document = JsonDocument.Parse(stream);

            return Known(document.RootElement) is { } ends ? new StateRead.Held(ends) : new StateRead.Unknown();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new StateRead.Unknown();
        }
    }

    private static DateTimeOffset? Known(JsonElement root) =>
        root.ValueKind == JsonValueKind.Object
        && Text(root, "state") == Answering
        && Instant(root, "reservedUtc") is not null
        && Instant(root, "windowEndsUtc") is { } ends
            ? ends
            : null;

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateTimeOffset? Instant(JsonElement root, string name) =>
        DateTimeOffset.TryParseExact(Text(root, name), "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at)
            ? at
            : null;
}
