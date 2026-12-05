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
    public void TheFirstCallOfASession_ReservesTheWindow_AndIsTheWinner()
    {
        var store = Store();

        var decision = store.TryReserve("session-one");

        var winner = decision.Should().BeOfType<WindowDecision.Winner>().Subject;
        winner.ReservedUtc.Should().Be(Start);
        winner.WindowEndsUtc.Should().Be(Start + TimeSpan.FromMinutes(30));
        var state = JsonNode.Parse(File.ReadAllText(store.StatePathOf("session-one")))!.AsObject();
        state["state"]!.GetValue<string>().Should().Be("answering");
        state["reservedUtc"]!.GetValue<string>().Should().Be(Iso(Start));
        state["windowEndsUtc"]!.GetValue<string>().Should().Be(Iso(Start + TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void TheWindowIsThirtyMinutes_ANamedConstant()
    {
        QuestionWindowStore.Window.Should().Be(TimeSpan.FromMinutes(30));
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
    public void ACallAfterTheEnd_ReservesANewWindow_AndIsAWinnerAgain()
    {
        var store = Store();
        store.TryReserve("session-one").Should().BeOfType<WindowDecision.Winner>();
        _clock.Advance(TimeSpan.FromMinutes(31));

        var again = store.TryReserve("session-one");

        again.Should().BeOfType<WindowDecision.Winner>().Which.WindowEndsUtc.Should().Be(Start + TimeSpan.FromMinutes(61));
    }

    [Fact]
    public void ACallJustBeforeTheEnd_IsNotAWinner_AndOneAtTheEndIs()
    {
        var store = Store();
        store.TryReserve("session-one");
        _clock.Advance(QuestionWindowStore.Window - TimeSpan.FromMilliseconds(1));
        store.TryReserve("session-one").Should().BeOfType<WindowDecision.NotWinner>();
        _clock.Advance(TimeSpan.FromMilliseconds(1));

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.Winner>();
    }

    [Fact]
    public void TwoSessions_HaveTwoWindows()
    {
        var store = Store();

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.Winner>();
        store.TryReserve("session-two").Should().BeOfType<WindowDecision.Winner>();
    }

    [Fact]
    public void TheSessionIdIsHashed_NeverAPartOfAPathAsGiven()
    {
        var store = Store();
        const string hostile = "../../escape\\and:more/..";
        store.TryReserve(hostile);

        var files = Directory.GetFiles(store.Folder, "*.json");

        files.Should().ContainSingle().Which.Should().Be(store.StatePathOf(hostile));
        Path.GetFileName(files[0]).Should().MatchRegex("^[0-9a-f]{64}\\.json$");
        Directory.GetParent(_root.Path)!.GetFiles("escape*").Should().BeEmpty();
    }

    [Fact]
    public void AReservationReservedTenMinutesAgo_IsAnOpenWindow_AndOneThirtyOneMinutesAgoIsNot()
    {
        var store = Store();
        WriteState(store.StatePathOf("ten"), Start - TimeSpan.FromMinutes(10), Start + TimeSpan.FromMinutes(20));
        WriteState(store.StatePathOf("thirty-one"), Start - TimeSpan.FromMinutes(31), Start - TimeSpan.FromMinutes(1));

        store.TryReserve("ten").Should().BeOfType<WindowDecision.NotWinner>();
        store.TryReserve("thirty-one").Should().BeOfType<WindowDecision.Winner>();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"state\":\"done\",\"reservedUtc\":\"2026-12-02T11:00:00.000Z\",\"windowEndsUtc\":\"2026-12-02T11:30:00.000Z\"}")]
    [InlineData("{\"state\":\"answering\",\"reservedUtc\":\"yesterday\",\"windowEndsUtc\":\"later\"}")]
    [InlineData("{\"state\":\"answering\",\"reservedUtc\":\"2026-12-02T11:00:00.000Z\"}")]
    [InlineData("[1,2,3]")]
    public void AFileWithUnknownContent_MakesTheCallNotTheWinner_AndIsNeverOverwritten(string content)
    {
        var store = Store();
        Directory.CreateDirectory(store.Folder);
        File.WriteAllText(store.StatePathOf("session-one"), content);

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.NotWinner>().Which.Why.Should().Be("state-unknown");

        File.ReadAllText(store.StatePathOf("session-one")).Should().Be(content);
    }

    [Fact]
    public void AFileOverTheStateSize_IsUnknownContent()
    {
        var store = Store();
        Directory.CreateDirectory(store.Folder);
        File.WriteAllText(store.StatePathOf("session-one"), new string(' ', 5000));

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.NotWinner>();
    }

    [Fact]
    public void AStateFileThatIsADirectory_MakesTheCallNotTheWinner()
    {
        var store = Store();
        Directory.CreateDirectory(store.StatePathOf("session-one"));

        store.TryReserve("session-one").Should().BeOfType<WindowDecision.NotWinner>();
    }

    [Fact]
    public void ALockThatCannotBeTakenInTwoSeconds_MakesTheCallNotTheWinner_AndMakesNoState()
    {
        var store = Store();
        Directory.CreateDirectory(store.Folder);
        using var held = HeldFile.TryHold(store.LockPath);
        held.Should().NotBeNull("the test holds the one lock of the folder");
        var started = DateTime.UtcNow;

        var decision = store.TryReserve("session-one");

        decision.Should().BeOfType<WindowDecision.NotWinner>().Which.Why.Should().Be("lock-not-taken");
        (DateTime.UtcNow - started).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(1.5)).And.BeLessThan(TimeSpan.FromSeconds(10));
        File.Exists(store.StatePathOf("session-one")).Should().BeFalse();
    }

    [Fact]
    public void TheLockFile_IsOneFileOfTheFolder_AndIsNeverDeleted_ByASweepOrAReservation()
    {
        var store = Store();
        store.TryReserve("session-one");
        File.Exists(store.LockPath).Should().BeTrue();
        WriteState(store.StatePathOf("old"), Start - TimeSpan.FromDays(9), Start - TimeSpan.FromDays(9) + TimeSpan.FromMinutes(30));

        store.Sweep().Should().Be(1);

        File.Exists(store.LockPath).Should().BeTrue("the lock must be the same lock whatever happens to a state file");
        Directory.GetFiles(store.Folder).Select(Path.GetFileName).Should().BeEquivalentTo([Path.GetFileName(store.LockPath), Path.GetFileName(store.StatePathOf("session-one"))]);
    }

    [Fact]
    public void AWinner_ReservesAFileOfLessThan300Bytes()
    {
        var store = Store();
        store.TryReserve("a-session-id-of-the-longest-kind-" + new string('x', 90));

        new FileInfo(Directory.GetFiles(store.Folder, "*.json").Single()).Length.Should().BeLessThan(300);
    }

    // ---------- the sweep ----------

    [Fact]
    public void ASweepRemovesAtMostFiftyFiles_AndTheNamedCountIsFifty()
    {
        var store = Store();
        QuestionWindowStore.SweepLimit.Should().Be(50);
        var old = Start - TimeSpan.FromDays(8);
        for (var n = 0; n < 60; n++)
        {
            WriteState(store.StatePathOf($"old-{n}"), old, old + TimeSpan.FromMinutes(30));
        }

        store.Sweep().Should().Be(50);
        Directory.GetFiles(store.Folder, "*.json").Should().HaveCount(10);
        store.Sweep().Should().Be(10);
    }

    [Fact]
    public void AWinnersCall_SweepsToo_ButNeverItsOwnFile()
    {
        var store = Store();
        var old = Start - TimeSpan.FromDays(8);
        for (var n = 0; n < 3; n++)
        {
            WriteState(store.StatePathOf($"old-{n}"), old, old + TimeSpan.FromMinutes(30));
        }

        store.TryReserve("fresh").Should().BeOfType<WindowDecision.Winner>();

        Directory.GetFiles(store.Folder, "*.json").Should().ContainSingle().Which.Should().Be(store.StatePathOf("fresh"));
    }

    [Fact]
    public void AFileOfSixDays_IsKept_AndAFileOfEightDaysWhoseWindowHasNotEnded_IsKept()
    {
        var store = Store();
        var six = Start - TimeSpan.FromDays(6);
        WriteState(store.StatePathOf("six"), six, six + TimeSpan.FromMinutes(30));
        var eight = Start - TimeSpan.FromDays(8);
        // An old file whose window has NOT ended (a clock that was stepped): the re-read under the lock keeps it.
        WriteState(store.StatePathOf("eight-open"), eight, Start + TimeSpan.FromMinutes(5), modified: eight);

        store.Sweep().Should().Be(0);

        File.Exists(store.StatePathOf("six")).Should().BeTrue();
        File.Exists(store.StatePathOf("eight-open")).Should().BeTrue();
    }

    [Fact]
    public void ASweepKeepsAFileWithUnknownContent_AndAFileThatIsNotOurs()
    {
        var store = Store();
        Directory.CreateDirectory(store.Folder);
        var weird = Path.Combine(store.Folder, "weird.json");
        File.WriteAllText(weird, "{\"hello\":1}");
        File.SetLastWriteTimeUtc(weird, (Start - TimeSpan.FromDays(30)).UtcDateTime);

        store.Sweep().Should().Be(0);

        File.Exists(weird).Should().BeTrue();
    }

    [Fact]
    public void ASweepOfAFolderThatIsNotThere_MakesNothing()
    {
        var store = Store();

        store.Sweep().Should().Be(0);

        Directory.Exists(store.Folder).Should().BeFalse();
    }

    // ---------- the race (plan gate finding 1) ----------

    [Fact]
    public async Task ASweepAndTwoReservations_StartedTogetherOnAnEndedWindow_LeaveOneWinnerAndTheReservationOnDisk_FiftyTimesInARow()
    {
        for (var round = 0; round < 50; round++)
        {
            using var folder = TempDir.For("coai-askhook-race-");
            var clock = new AskHookClock(Start);
            var old = Start - TimeSpan.FromDays(8);
            WriteState(new QuestionWindowStore(folder.Path, clock).StatePathOf("raced"), old, old + TimeSpan.FromMinutes(30));
            var gate = new Barrier(3);
            WindowDecision Reserve()
            {
                gate.SignalAndWait();

                return new QuestionWindowStore(folder.Path, clock).TryReserve("raced");
            }

            var sweep = Task.Run(() => { gate.SignalAndWait(); return new QuestionWindowStore(folder.Path, clock).Sweep(); });
            var first = Task.Run(Reserve);
            var second = Task.Run(Reserve);
            var decisions = await Task.WhenAll(first, second);
            await sweep;

            decisions.OfType<WindowDecision.Winner>().Should().ContainSingle($"round {round}: the window had ended, so exactly one of the two calls wins");
            var path = new QuestionWindowStore(folder.Path, clock).StatePathOf("raced");
            File.Exists(path).Should().BeTrue($"round {round}: the reservation of the winner is on disk after both ended");
            JsonNode.Parse(File.ReadAllText(path))!["windowEndsUtc"]!.GetValue<string>().Should().Be(Iso(Start + TimeSpan.FromMinutes(30)), $"round {round}");
        }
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
