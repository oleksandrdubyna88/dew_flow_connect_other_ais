using System.Collections.Immutable;
using CoaiMcp.Core.Authors;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The authors step (E5.S4 of <c>research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E5.md</c>) over E1's real fixtures in a temp home:
/// what it records for a settled round, what it refuses to record, what it hands E4 and under which budget. The identity is always the
/// step's INJECTED environment — no test here sets a caller-identity variable on the process — and the home is always a temp folder.
/// </summary>
public sealed class RoundAuthorsStepTests : IDisposable
{
    private static readonly DateTime T0 = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly List<IDisposable> _owned = [];

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _owned.ForEach(owned => owned.Dispose());
    }

    // ---------- failures ----------

    [Fact]
    public void AReaderThatThrows_IsUnobservedReaderFailed_ThroughAnUnknownSnapshot_AndTheLogNamesOnlyTheType()
    {
        using var h = AuthorsStepHarness.Of("resumed-agent");
        var sink = new ListSink();
        var log = new Serilog.LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var round = h.Round(1);

        var snapshot = h.Step(
                peers: AuthorsStepHarness.AlwaysNoPeers,
                read: (_, _, _) => throw new InvalidOperationException("a sentence of the transcript: " + FixtureManifest.Sentinel),
                log: log)
            .For(h.SessionBefore(round), round)!;

        snapshot.Render().Should().Be("unobserved: reader failed");
        (snapshot.Reader, snapshot.Attribution, snapshot.UncoveredWrites).Should().Be((0, 0, -1));
        sink.Lines.Should().Contain(line => line.Contains("InvalidOperationException", StringComparison.Ordinal));
        sink.Lines.Should().NotContain(line => line.Contains(FixtureManifest.Sentinel, StringComparison.Ordinal), "a log line never carries what an exception quoted");
    }
}
