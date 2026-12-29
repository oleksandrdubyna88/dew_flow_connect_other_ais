using Xunit;
using FluentAssertions;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;

namespace CoaiMcp.Tests;

/// <summary>
/// A reader must not be able to kill a round, and a failed repaint must not be able to either.
/// </summary>
/// <remarks>
/// <para><b>What actually happened.</b> The gate killed six of its own code rounds with
/// <c>Access to the path is denied</c>. One of the six died on the FINAL save, after every reviewer
/// had answered — the findings were in memory and were thrown away for the sake of a file name
/// nobody was ever told.</para>
/// <para>Two causes, and the first is the one nobody looks for: <c>File.ReadAllText</c> opens with
/// <c>FileShare.Read</c>, so a READER forbids writing. Five <c>coai-mcp</c> processes were alive on
/// this machine — one per VS Code window — each polling the sessions directory, so a writer's
/// <c>File.Move</c> landed on a file somebody was reading and failed.</para>
/// <para>The second is that it failed as <c>UnauthorizedAccessException</c>, which is NOT an
/// <c>IOException</c> — so <c>LiveRound.Persist</c>'s <c>catch (IOException)</c>, written for exactly
/// this case, walked straight past it and took the round down.</para>
/// </remarks>
/// <remarks>
/// <para>In the <c>fakecli-env</c> collection so it never runs BESIDE the end-to-end fan-out. Its
/// first version spun four reader threads for three seconds; on a two-core CI runner that starved
/// the tests spawning real reviewer processes next door, and one of them died in a
/// <c>FileStream</c> constructor. The release failed on win-x64 for a fault that had nothing to do
/// with the change — a test that can only pass when it has the machine to itself is a test that
/// makes other tests lie.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class SessionSaveSurvivesReadersTests : IDisposable
{
    private readonly string _dir = TempDir.For("coai-readers-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private PersistedSession SessionFor(string repo, int rounds) =>
        new(
            new SessionState("abc12345", repo, "main", PanelConfig.Uniform(3, 2)),
            [.. Enumerable.Range(1, rounds).Select(n => new RoundRecord(
                "PlanReview", n, "proceed", 0, "all 3 reviewers answered", DateTime.UtcNow))]);

    [Fact]
    public void AFailedRepaint_DoesNotTakeTheRoundDown()
    {
        // The repaint is the one save that is allowed to be lost: the next progress event writes
        // again, and a missed frame is not a failed review. This is the catch that was too narrow.
        var asFile = Path.Combine(_dir, "not-a-dir-either");
        File.WriteAllText(asFile, "no sessions directory here either");
        var store = new SessionStore(asFile);

        var act = () => new LiveRound(store, SessionFor("C:/repo", 1), 1, [], "a subject", Noticing.None);

        act.Should().NotThrow("a round that cannot draw itself is still a round");
    }
}
