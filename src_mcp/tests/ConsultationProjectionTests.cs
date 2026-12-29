using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation reaches the log, and every state it passes through updates the same row.
/// </summary>
/// <remarks>
/// <para>Real SQLite over a temp directory, no fakes, for the reason <c>RoundsDbTests</c> states: the
/// point is that the SQL runs. The projection hangs off <see cref="ConsultationStore.Write"/> rather
/// than off the service, so the sweep's own transitions — a dead <c>asking</c> record, an idle one
/// being closed — are projected too; a projection wired in the service would have recorded the turns
/// and silently missed both, leaving consultations in the log that never ended.</para>
/// </remarks>
public sealed class ConsultationProjectionTests : IDisposable
{
    private readonly string _dir = Path.Combine(TempDir.Root, "coai-consult-db-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DirectoryNotFoundException) { }
    }

    private ConsultationStore Store() => new(
        _dir,
        warn: null,
        projected: record => new Projection(_dir, _log)
            .Write(db => db.RecordConsultation(ConsultationRows.From(record)), "the consultation"));

    private static ConsultationRecord Record(string id = "b8f1c2d3e4a5b6c7d8e9f0a1b2c3d4e5") => new(
        id,
        "claude:session-1",
        "claude",
        "no-session",
        "D:/repo",
        "feat/x",
        "abc1234",
        "codex",
        "gpt-5.6-luna",
        "codex",
        ConsultationMemories.VendorRemembers,
        5,
        DateTime.UtcNow.AddMinutes(-3).ToString("O"));

    private IReadOnlyList<LoggedConsultation> Listed() => RoundsQuery.Read(_dir).Consultations;

    /// <summary>
    /// A projection that throws is a line in the log, never a failed round.
    /// </summary>
    /// <remarks>
    /// The claim that lets the consultation record and story 6's counter be written from inside the
    /// projection at all: the record files are the source of truth, and a database that is locked,
    /// full or corrupt must never take down the thing it is a view of. It was stated and not driven.
    /// (codex, story 6's plan round.)
    /// </remarks>
    [Fact]
    public void AWriterThatThrows_IsSwallowedByTheProjection()
    {
        var projection = new Projection(_dir, _log);

        var act = () => projection.Write(_ => throw new InvalidOperationException("the disk said no"), "the test");

        act.Should().NotThrow("a measurement may never be the reason a round fails");
    }
}
