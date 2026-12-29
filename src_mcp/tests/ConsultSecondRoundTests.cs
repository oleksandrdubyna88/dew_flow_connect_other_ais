using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>What story 1's SECOND code round found — the fixes nobody could reach without a vendor
/// that does not exist yet, and the one race the pid check does not cover.</summary>
public sealed class ConsultSecondRoundTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-consult-round2-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private ConsultationRecord Record(string status, string memory, DateTime updated, string repo = "D:/repo") =>
        new(ConsultationStore.NewId(), "caller-1", CallerIdentity.Claude, "no-session", repo, "main", "0123abc",
            "codex", "gpt-5.6", "codex", memory, 5, ConsultationStore.Stamp(DateTime.UtcNow))
        {
            Status = status,
            UpdatedUtc = ConsultationStore.Stamp(updated),
            RunnerPid = Environment.ProcessId,
        };

    [Fact]
    public async Task TheSweepLeavesAnIdleRecordALONE_WhileSomebodyHoldsThatRepositorysLock()
    {
        // The one race the pid check does not cover: another server can hold the lock, having READ an
        // open record, while this sweep closes it and clears its handle — after which that server's
        // write resurrects a consultation the sweep had ended.
        var store = new ConsultationStore(_data);
        var record = Record(ConsultationStatuses.Open, ConsultationMemories.VendorRemembers, DateTime.UtcNow.AddHours(-2));
        store.Write(record with { Handle = "0198-held" });

        using (var held = await RepositoryLock.TryTakeAsync(_data, record.RepoPath, TimeSpan.Zero, TestContext.Current.CancellationToken))
        {
            held.Should().NotBeNull("the test's own premise: the lock is taken");

            store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(0);
            store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Open);
            store.Read(record.Id)!.Handle.Should().Be("0198-held");
        }

        // Released, and the same sweep now closes it.
        store.Sweep(_ => true, DateTime.UtcNow, TimeSpan.FromMinutes(15), TimeSpan.FromDays(7)).Should().Be(1);
        store.Read(record.Id)!.Status.Should().Be(ConsultationStatuses.Closed);
    }
}
