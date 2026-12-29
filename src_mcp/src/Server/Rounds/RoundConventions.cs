using CoaiMcp.Conventions;

namespace CoaiMcp.Server;

/// <summary>
/// The shared conventions a review round reads — every stage the same way — and what its record and reply say about them
/// (plan "conventions without pins" §2.5).
/// </summary>
internal static class RoundConventions
{
    /// <summary>
    /// The copy for this round: refreshed first when due (ConventionsCopy.ForRoundAsync), then read ONCE — everything the
    /// round hands out comes from that text.
    /// </summary>
    internal static async Task<SharedConventions> ReadAsync(
        string dataDir, Func<string, string?> environment, Runners.Processes.IProcessLauncher launcher, Serilog.ILogger log, CancellationToken ct)
    {
        var copy = new ConventionsCopy(
            dataDir, () => ConventionsSource.From(DeviceLimits.Layered(dataDir, environment)), launcher, () => DateTime.UtcNow, log);
        var shared = SharedConventions.From(await copy.ForRoundAsync(ct));
        if (shared.Said() is { Length: > 0 } said)
        {
            log.Information("round context: {SharedConventions}", said);
        }

        return shared;
    }

    /// <summary>
    /// The round's work with the revision it handed out, for its record, and the reviewer line's note: the revision changed
    /// since the session's last round that had one, or no copy was available.
    /// </summary>
    internal static RoundWork Stamped(RoundWork work, SharedConventions shared, IReadOnlyList<RoundRecord> earlier) =>
        work with
        {
            ConventionsRevision = shared.Usable ? shared.Revision : string.Empty,
            ConventionsNote = Note(shared, earlier) + work.ConventionsNote,
        };

    /// <summary>What the reply says once: a change of revision since an earlier round, or why there were no shared conventions.</summary>
    internal static string Note(SharedConventions shared, IReadOnlyList<RoundRecord> earlier)
    {
        if (!shared.Usable)
        {
            return shared.Unavailable.Length > 0 ? $"; shared conventions not available: {shared.Unavailable}" : string.Empty;
        }

        var last = earlier.LastOrDefault(r => r.ConventionsRevision.Length > 0);
        return last is not null && last.ConventionsRevision != shared.Revision
            ? $"; shared conventions changed since {last.Stage} round {last.Number}: revision {last.ConventionsRevision} → {shared.Revision}"
            : string.Empty;
    }
}
