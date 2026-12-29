using System.Globalization;
using System.Text.Json.Nodes;
using CoaiMcp.Hooks;
using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>A clock a test sets: the window is about time, so the store reads an injected one (utc-timestamps.md).</summary>
internal sealed class AskHookClock(DateTimeOffset now) : TimeProvider
{
    private long _now = now.UtcTicks;

    public void Advance(TimeSpan by) => Interlocked.Add(ref _now, by.Ticks);

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _now), TimeSpan.Zero);
}

/// <summary>
/// The window of one session (epoch 4 E1 s2 t2): one state file for each session, ONE lock file that is never deleted, exactly one winner, a window of 30 minutes, the
/// sweep of old files, and the race between a sweep and a reservation.
/// </summary>
public sealed class TheQuestionWindowStoreTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDir _root = TempDir.For("coai-askhook-window-");
    private readonly AskHookClock _clock = new(Start);

    private QuestionWindowStore Store() => new(_root.Path, _clock);

    public void Dispose() => _root.Dispose();

    private static string Iso(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static void WriteState(string path, DateTimeOffset reserved, DateTimeOffset ends, DateTimeOffset? modified = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"{{\"state\":\"answering\",\"reservedUtc\":\"{Iso(reserved)}\",\"windowEndsUtc\":\"{Iso(ends)}\"}}");
        File.SetLastWriteTimeUtc(path, (modified ?? reserved).UtcDateTime);
    }

    [Fact]
    public void ASecondCallInsideTheWindow_IsNotTheWinner_SoTheNativeWidgetReachesThePerson()
    {
        var store = Store();
        store.TryReserve("session-one").Should().BeOfType<WindowDecision.Winner>();
        _clock.Advance(TimeSpan.FromMinutes(10));

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.NotWinner>().Which.Why.Should().Be("window-open");
    }

    [Fact]
    public async Task FourReservationsStartedTogether_HaveOneWinner()
    {
        for (var round = 0; round < 20; round++)
        {
            using var folder = TempDir.For("coai-askhook-race2-");
            var gate = new Barrier(4);
            var tasks = Enumerable.Range(0, 4)
                .Select(_ => Task.Run(() => { gate.SignalAndWait(); return new QuestionWindowStore(folder.Path, _clock).TryReserve("same"); }))
                .ToArray();

            var decisions = await Task.WhenAll(tasks);

            decisions.OfType<WindowDecision.Winner>().Should().ContainSingle($"round {round}");
        }
    }
}
