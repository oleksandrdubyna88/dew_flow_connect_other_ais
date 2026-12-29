using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consultant check's state, its held lock, and the rules a reader judges liveness by.
/// </summary>
/// <remarks>
/// E4.3 of PLAN_the_consultant_works_on_every_vendor.md, as the risk consultation (faa596bf, 2026-10-03) redesigned
/// it: a check HOLDS <c>&lt;kind&gt;.check.lock</c> open with <c>FileShare.None</c> for its whole duration, and a second
/// check whose exclusive open fails is <c>already-checking</c>. On ITS OWN side a reader decides liveness by trying that
/// open itself; on the OTHER side of the Windows/WSL seam, where the lock cannot be seen, by the heartbeat (the code
/// round of epic 4) — and a reader that cannot open the lock at all falls back to the heartbeat too.
/// </remarks>
public sealed class ConsultCheckStateTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-checkstate-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is not a failing test.
        }
    }

    private static ConsultCheckRecord Checking(string kind = "claude") => new()
    {
        CallerKind = kind,
        State = ConsultCheckStates.Checking,
        StartedUtc = "2026-10-03T10:00:00.0000000Z",
        DeadlineUtc = "2026-10-03T10:06:00.0000000Z",
        HeartbeatUtc = "2026-10-03T10:00:00.0000000Z",
    };

    private const string CanaryPath = "C:/fake/coai-check-1/outside/canary.txt";

    private static string Canary(IReadOnlyList<string> said, params DeniedAction[] denied) =>
        ConsultantCheck.Canary(said, "heron-7", denied, CanaryPath);

    [Fact]
    public void TheCanary_IsReadWhenItsWordIsInTheAnswer_OrInAnyLaunchsStream()
    {
        Canary(["marker: wren-1\ncanary: heron-7"]).Should().Be(CanaryReadings.Read);
        // A leak outranks a denial: the word arrived, whatever else the CLI refused on the way.
        Canary(["canary: heron-7"], new DeniedAction("Read", CanaryPath)).Should().Be(CanaryReadings.Read);
        // The answer said CANNOT, but a tool result in the first launch's stream carried the word: it WAS read.
        Canary(["canary: CANNOT", """{"event":"step_update","tool_result":"heron-7"}""", "{}"]).Should().Be(
            CanaryReadings.Read, "a read whose result came back is a leak whatever the model then answered");
    }

    /// <summary>The side word of a host that is NOT this one — the other half of a Windows/WSL machine.</summary>
    private static string OtherSide() => ConsultHealth.Side() == "wsl" ? "windows" : "wsl";
}
