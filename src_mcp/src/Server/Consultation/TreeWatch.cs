using CoaiMcp.Core.Consultation;

namespace CoaiMcp.Server;

/// <summary>
/// The ONE gate of a call that asks several consultants: what must not interleave between its members — the comparison of the tree
/// against the call's first snapshot, and the health files' read-modify-write — happens inside it, one member at a time.
/// </summary>
/// <remarks>
/// <para>Named for what it rests on, as <c>reliability.md</c> asks of a lock: an in-process monitor (<c>lock</c> on a <see cref="Lock"/>), so it is
/// real mutual exclusion between the members of ONE call and nothing across processes. Two servers on one data directory are still covered
/// by the health files' own atomic move and newer-only rule (<see cref="ConsultHealthStore"/>); this gate does not claim to be that.</para>
/// <para><b>Nothing slow is held in it.</b> A snapshot of the checkout is taken OUTSIDE (the member awaits it, then asks the watch what to make
/// of the result); only the decision and the small health write are inside. A member never waits on another member's launch.</para>
/// </remarks>
internal sealed class CallGate
{
    private readonly Lock _gate = new();

    /// <summary>Runs <paramref name="work"/> with the gate held, and answers what it answered.</summary>
    public T Within<T>(Func<T> work)
    {
        lock (_gate)
        {
            return work();
        }
    }

    /// <summary>
    /// Runs <paramref name="work"/> through <paramref name="gate"/> when there is one — the members of a group — and plainly when there is
    /// none, which is a call that asked one consultant and whose behaviour is exactly what it was.
    /// </summary>
    public static void Serialize(CallGate? gate, Action work)
    {
        if (gate is null)
        {
            work();

            return;
        }

        gate.Within(() =>
        {
            work();

            return true;
        });
    }
}

/// <summary>
/// The tree as the CALL has watched it (E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>, D11): one sticky state that keeps the first
/// non-empty list of changes any comparison of the call saw, and hands it back for every comparison after it.
/// </summary>
/// <remarks>
/// <para><b>The rule.</b> A comparison that completes while the watch is clean and finds nothing keeps its consultant's advice. The first
/// comparison that sees a change, and every comparison after it, withhold — and name the same paths, even when the tree has been put back in
/// between and a later comparison would find nothing of its own: the change was seen, and what was seen stays seen. A consultant that ended
/// before the first change keeps its advice; one still running when it happened is withheld, because two snapshots cannot name a writer and
/// it may have read what the other wrote.</para>
/// <para><b>It decides inside the turn</b>, at both of the turn's comparisons — before a follow-up and at the final check — because the
/// answered outcome is built after the record is written, billed and reported healthy: filtering afterwards would leave withheld advice in the
/// record. A turn handed no watch compares as it always did.</para>
/// <para><b>Known limit</b>, today's and not widened here: a file created and removed again inside one launch, before any comparison, is not
/// seen, because snapshots compare states and not events (pinned by <c>AGroupWatchesTheTreeTogetherTests</c>).</para>
/// </remarks>
internal sealed class TreeWatch(CallGate gate)
{
    private IReadOnlyList<TreeChange> _first = [];

    /// <summary>The gate the watch decides in — the call's one gate, which its members' health writes go through as well.</summary>
    public CallGate Gate => gate;

    /// <summary>The first non-empty change list any comparison saw; empty while the watch is clean.</summary>
    public IReadOnlyList<TreeChange> Seen => gate.Within(() => _first);

    /// <summary>
    /// What a comparison that just finished makes of the tree: its own changes when it is the first to see any, the first change list for every
    /// comparison after that, and nothing while the tree has stayed clean.
    /// </summary>
    public IReadOnlyList<TreeChange> Observe(IReadOnlyList<TreeChange> found) =>
        gate.Within(() =>
        {
            if (_first.Count == 0 && found.Count > 0)
            {
                _first = found;
            }

            return _first;
        });
}
