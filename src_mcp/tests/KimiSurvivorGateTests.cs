using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a standing survivor marker does to the next launch (DL9 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>; S-K14, S-K18, L-N3; A3 §6): reconciled first — terminate by identity, confirm, then
/// ask every member the tri-state question — cleared only when every member is GONE, with the way out in the Busy sentence. The process control is a seam (the <c>ReaderBarrierTests</c> precedent: no
/// test machine can safely make a process that refuses to die), so every arm runs on every platform.
/// </summary>
public sealed class KimiSurvivorGateTests : IDisposable
{
    private static readonly DateTime Started = new(2026, 10, 16, 8, 0, 0, DateTimeKind.Utc);

    private readonly TempDir _dir = TempDir.For("survivor-gate-");

    private string MarkerPath => _dir.At("0123456789abcdef.survivors.json");

    public void Dispose() => _dir.Dispose();

    private static ProcessIdentity Member(int pid) => new(pid, Started);

    private static KimiSurvivorMarkerDto Running(params ProcessIdentity[] tree) =>
        new(new ReaderMarkerDto(ReaderPhases.Running, 424242, Started, DateTimeOffset.UtcNow, tree), "/owned/kimi-root", "/people/sign-in");

    private static KimiSurvivorMarkerDto Spawning() =>
        new(new ReaderMarkerDto(ReaderPhases.Spawning, 424242, Started, DateTimeOffset.UtcNow), "/owned/kimi-root", "/people/sign-in");

    private static ReconcileSeams Seams(
        Func<ProcessIdentity, bool>? terminate = null,
        Func<IReadOnlyList<ProcessIdentity>, Task<IReadOnlyList<ProcessIdentity>>>? confirmGone = null,
        Func<ProcessIdentity, Liveness>? liveness = null) =>
        new(
            terminate ?? (_ => true),
            confirmGone ?? (_ => Task.FromResult<IReadOnlyList<ProcessIdentity>>([])),
            _ => [],
            liveness ?? (_ => new Liveness.Gone("no such process")));

    private static Func<KimiPresence> NoKimiAnywhere => () => new KimiPresence.NoKimi();

    private Task<SurvivorVerdict> ReconcileAsync(ReconcileSeams seams, Func<KimiPresence>? presence = null) =>
        KimiSurvivorGate.ReconcileAsync(MarkerPath, presence ?? NoKimiAnywhere, seams);

    private string WriteBytes(int count)
    {
        var path = _dir.At($"bytes-{count}.json");
        File.WriteAllText(path, new string('a', count));

        return path;
    }

    // ---------- the marker's OWNER is asked first: a live turn's marker is never an orphan's ----------

    private const int Owner = 424242;

    private static Func<ProcessIdentity, Liveness> OwnerIs(Liveness owner, Liveness others) => member => member.Pid == Owner ? owner : others;

    [Fact]
    public async Task AMarkerWhoseOwnerShimIsAlive_IsNeverTerminated_AndIsBlockedWithAWaitSentence()
    {
        var terminated = new List<ProcessIdentity>();
        KimiSurvivorMarker.Write(MarkerPath, Running(Member(424243)));

        var verdict = await ReconcileAsync(Seams(terminate: member => { terminated.Add(member); return true; }, liveness: OwnerIs(new Liveness.Alive(), new Liveness.Alive())));

        var blocked = verdict.Should().BeOfType<SurvivorVerdict.Blocked>("a live turn's marker was reconciled as an orphan's").Subject;
        blocked.Code.Should().Be(BlockedReasons.ReaderOwnerAlive);
        terminated.Should().BeEmpty("the agent of a turn whose shim still runs was SIGKILLed by another launch");
        File.Exists(MarkerPath).Should().BeTrue();
        KimiSurvivorGate.Sentence(blocked).Should().Contain("a Kimi turn is still running under coai shim pid 424242").And.Contain("it ends when its agent does").And.Contain("the turn is given up");
    }

    // ---------- the process list as a listing: an EMPTY one is "cannot tell", never "nobody" ----------

    private static CoaiMcp.Runners.Kimi.ProcessEntry Entry(int pid, int parent, string name) => new(pid, parent, name);
}
