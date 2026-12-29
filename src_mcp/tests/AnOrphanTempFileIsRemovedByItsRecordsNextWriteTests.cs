using System.Diagnostics;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// S27 of <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c> (E3): a writer killed between its temp file and the
/// move leaves that temp file behind. The owner of the clean-up is the NEXT writer of the same record: before it writes, it
/// removes this record's temp files that are older than one hour AND whose writer's pid (carried in the name,
/// <c>&lt;record&gt;.&lt;pid&gt;.&lt;guid&gt;.tmp</c>) is not alive. Age alone is scope, not proof: a writer suspended
/// after its temp file and before its move (a debugger) holds a temp older than an hour, and its move still has to land.
/// </summary>
public sealed class AnOrphanTempFileIsRemovedByItsRecordsNextWriteTests : IDisposable
{

    private readonly TempDir _dir = TempDir.For("orphan-temp-");

    public void Dispose() => _dir.Dispose();

    private string Record => _dir.At("record.json");

    /// <summary>This process is alive; every other pid is proven gone.</summary>
    private static Liveness Of(int pid) => pid == Environment.ProcessId ? new Liveness.Alive() : new Liveness.Gone("a test says so");

    private static AtomicSeams DeadWriters() => new() { LivenessOf = Of };

    [Fact]
    public void ThePausedLiveWritersAgedTempFile_IsKept_AndThatWritersMoveThenLands()
    {
        string pausedTemp = string.Empty;
        var paused = new AtomicSeams
        {
            LivenessOf = Of,
            AfterTemp = temp =>
            {
                // Writer A is suspended here — its temp file is written, its move not made — and the hour passes.
                pausedTemp = temp;
                File.SetLastWriteTimeUtc(temp, DateTime.UtcNow - TimeSpan.FromHours(2));
                AtomicFile.Write(Record, "B", default, DeadWriters());
                File.Exists(temp).Should().BeTrue("writer A's pid is alive: age is scope, not proof of death");
            },
        };

        AtomicFile.Write(Record, "A", default, paused);

        File.Exists(pausedTemp).Should().BeFalse("writer A's move consumed its temp file");
        File.ReadAllText(Record).Should().Be("A", "the paused writer's move landed after the other writer's");
    }

    [Fact]
    public void TheLivenessCheck_AnswersGoneForAnExitedProcess_AliveForThisOne_AndUnknownForNoPid()
    {
        using var finished = Process.Start(new ProcessStartInfo("dotnet", "--version") { RedirectStandardOutput = true, UseShellExecute = false })!;
        finished.WaitForExit();

        ProcessLiveness.Check(finished.Id).Should().BeOfType<Liveness.Gone>();
        ProcessLiveness.Check(Environment.ProcessId).Should().BeOfType<Liveness.Alive>();
        ProcessLiveness.Check(0).Should().BeOfType<Liveness.Unknown>("pid 0 cannot be asked about; Windows answers access denied for it");
        ProcessLiveness.Check(-5).Should().BeOfType<Liveness.Unknown>();
        ProcessLiveness.IsAlive(Environment.ProcessId).Should().BeTrue();
        ProcessLiveness.IsAlive(0).Should().BeFalse("the sweeps keep their two-state answer");
    }
}
