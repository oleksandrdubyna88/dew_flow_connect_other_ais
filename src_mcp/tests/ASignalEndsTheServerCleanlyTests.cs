using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What a serving coai-mcp does when it is asked to stop by a signal — issue #514.
/// </summary>
/// <remarks>
/// An MCP client stops a server with SIGTERM (or SIGINT/SIGHUP). With no handler the runtime left at once,
/// the <c>finally</c> that clears the run marker never ran, and the next start reported a run that "never
/// finished" — 26 of them on one Linux machine. The decision is pinned here as values; the real signal is
/// pinned by the process test in <see cref="ARunThatDiesIsRecordedTests"/>.
/// </remarks>
public sealed class ASignalEndsTheServerCleanlyTests
{
    private sealed class Recorder
    {
        public CancellationTokenSource Stopping { get; } = new();

        public int Cleared { get; private set; }

        public List<int> Exits { get; } = [];

        public ServeStop Stop(TimeSpan grace) => new(Stopping, () => Cleared++, code => Exits.Add(code), grace);
    }

    [Fact]
    public async Task AShutdownThatHangs_IsEndedAtItsDeadline_WithTheMarkerCleared()
    {
        var run = new Recorder();

        run.Stop(TimeSpan.FromMilliseconds(50)).OnSignal("SIGTERM");

        (await Polls.Until(() => run.Exits.Count == 1, TimeSpan.FromSeconds(10)))
            .Should().BeTrue("a review still running when the signal came — or a drain that hangs — must not keep the process past its deadline");
        run.Cleared.Should().BeGreaterThanOrEqualTo(1, "and the marker is gone by then");
    }
}
