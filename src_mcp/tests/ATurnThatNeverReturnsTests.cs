using System.Diagnostics;
using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A consultation turn that never returns, and a record stuck at <c>asking</c> that nothing could end.
/// </summary>
/// <remarks>
/// <para>Observed live on 2026-09-26. Codex answered a risk consultation in three minutes; the server
/// wrote the answered record's <c>.tmp</c> beside the record and the atomic rename over the record
/// failed. The exception left the turn from a region nothing guarded, so the caller saw <i>An error
/// occurred invoking 'consult'</i>, the record read <c>asking</c> an hour later, <c>close_consult</c>
/// refused it as "still running a turn", and the sweep kept it because the pid it named — the
/// server's own — was alive. The cadence gate then refused the epic's code round for want of a
/// consultation nobody could end.</para>
/// <para>Every test here drives the real service over the fake CLI, with ONE seam: the launcher the
/// service is handed. A decorator of the real one can act at the moment the record has just been
/// marked <c>asking</c> — the only moment the defect can be reproduced without a race.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ATurnThatNeverReturnsTests : ConsultScenarioBase
{
    /// <summary>
    /// Makes the record's atomic replacement fail, the way something on the operator's machine did.
    /// </summary>
    /// <remarks>
    /// On Windows the record is held open without delete sharing, so the rename over it is refused —
    /// the ordinary Windows case, and the one <c>SharedRead</c>'s remarks record this data directory
    /// meeting four times. Elsewhere a rename over an open file succeeds, so the directory is made
    /// read-only instead and the temporary file cannot be created: a different door into the same
    /// unguarded region. Either way the settle write fails, and so does any write after it, which is
    /// exactly the state the live record was found in.
    /// </remarks>
    private sealed class RecordBlocker(string consultationsDir) : IDisposable
    {
        private FileStream? _held;
        private UnixFileMode? _was;

        public void Apply()
        {
            var record = Directory.EnumerateFiles(consultationsDir, "*.json").Single();
            if (OperatingSystem.IsWindows())
            {
                _held = new FileStream(record, FileMode.Open, FileAccess.Read, FileShare.Read);

                return;
            }

            _was = File.GetUnixFileMode(consultationsDir);
            File.SetUnixFileMode(consultationsDir,
                UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            // A fixture the code does not reject proves nothing: as root the mode bites nobody.
            var probe = Path.Combine(consultationsDir, "probe.tmp");
            var bites = false;
            try
            {
                File.WriteAllText(probe, "probe");
                File.Delete(probe);
            }
            catch (UnauthorizedAccessException)
            {
                bites = true;
            }

            bites.Should().BeTrue("a read-only directory must refuse the write this test relies on — is the suite running as root?");
        }

        public void Release()
        {
            _held?.Dispose();
            _held = null;
            if (_was is { } was && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(consultationsDir, was);
                _was = null;
            }
        }

        public void Dispose() => Release();
    }

    /// <summary>Moves a record's last activity into the past, as the clock would.</summary>
    private static void Backdate(ConsultationStore store, string id, TimeSpan by)
    {
        var record = store.Read(id)!;
        store.Write(record with { UpdatedUtc = ConsultationStore.Stamp(DateTime.UtcNow - by) });
    }

    /// <summary>A launch that ends only when it is told to — the shape of every wait that "bounds nothing".</summary>
    private static async Task<ProcessResult> NeverOnItsOwn(ProcessRequest request, CancellationToken ct)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);

        throw new UnreachableException("an infinite delay ends only by cancellation");
    }

    /// <summary>
    /// The live incident, reproduced: the consultant answered, the record could not be rewritten.
    /// </summary>
    [Fact]
    public async Task TheRecordWriteFailingAfterTheAnswer_IsASentence_AndTheSweepEndsTheRecord()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        using var blocker = new RecordBlocker(Path.Combine(_data, "consultations"));
        var launcher = new TurnLauncher(_launcher) { BeforeConsultant = blocker.Apply };
        var service = Service(launcher: launcher);

        var reply = await Consult(service, "the parser returns 3 where 4 is expected");
        blocker.Release();
        launcher.BeforeConsultant = null; // one-shot: the retry below writes its record normally

        // A sentence, never an exception up the stdio stack — the caller has to be able to act on it.
        launcher.ConsultantRan.Should().BeTrue("the consultant ran and answered; the failure is after it");
        reply.TryGetProperty("error", out var error).Should().BeTrue(reply.ToString());
        error.GetString().Should().Contain("could not be recorded");

        // The record is exactly as the live one was found: the settle write failed, and so did the
        // write on the failure path, so it still says `asking` — and its pid is this process, alive.
        var store = new ConsultationStore(_data);
        var record = store.All().Single();
        record.Status.Should().Be(ConsultationStatuses.Asking, "no write could land while the blocker held");
        record.RunnerPid.Should().Be(Environment.ProcessId);

        // The sweep ends it although its server is alive: nobody holds the repository's lock and the
        // turn's deadline is past — which is how the record on the operator's machine clears itself.
        Backdate(store, record.Id, TimeSpan.FromMinutes(70));
        service.SweepConsultations().Should().Be(1, "an asking record past its deadline, with its lock free, is not a running turn");
        var swept = store.Read(record.Id)!;
        swept.Status.Should().Be(ConsultationStatuses.Failed, "no handle reached the record, so nothing can be resumed");
        swept.Reason.Should().Contain("deadline");

        // And the caller can act: the failed consultation takes no outcome, a new one can be asked.
        Refusal(await Close(service, record.Id, "abandoned")).Should().Contain("failed");
        var again = await Consult(service, "the parser returns 3 where 4 is expected, once more");
        again.TryGetProperty("error", out _).Should().BeFalse(again.ToString());
        again.GetProperty("consultationId").GetString().Should().NotBe(record.Id);
    }

    /// <summary>
    /// A launch that ignores its own timeout is ended by the turn's deadline, and the record says so.
    /// </summary>
    [Fact]
    public async Task ALaunchThatNeverEnds_IsEndedByTheTurnsOwnDeadline_AndTheRecordSaysSo()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var launcher = new TurnLauncher(_launcher) { Consultant = NeverOnItsOwn };
        var service = Service(launcher: launcher, reviewerTimeout: TimeSpan.FromSeconds(1));
        var started = Stopwatch.StartNew();

        var reply = await Consult(service, "the parser returns 3 where 4 is expected").WaitAsync(TimeSpan.FromSeconds(30));

        started.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30));
        Refusal(reply).Should().Contain("deadline");
        var record = new ConsultationStore(_data).All().Single();
        record.Status.Should().Be(ConsultationStatuses.Failed, "nothing was said on the stream, so there is no handle to resume");
        record.Reason.Should().Contain("deadline");
    }

    /// <summary>How many calls this caller has been handed back in the current window — the counter file's third field.</summary>
    private int GivenBack()
    {
        var file = Directory.EnumerateFiles(Path.Combine(_data, "consultations", "callers")).Single();

        return int.Parse(File.ReadAllText(file).Split('\t')[2], System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A failure that gives its call back, and then a record write that fails: the call comes back ONCE.
    /// </summary>
    /// <remarks>
    /// Epic 2's review (two reviewers, independently): the give-back ran before the record was written, the
    /// write threw, and the catch-all classified the same turn again as <c>record-failed</c> — which gives
    /// back too, with the same take. One call refunded twice is the cap growing by a side door.
    /// </remarks>
    [Fact]
    public async Task ARefundedFailure_WhoseRecordWriteFails_IsRefundedOnce()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        using var blocker = new RecordBlocker(Path.Combine(_data, "consultations"));
        var launcher = new TurnLauncher(_launcher);
        var service = Service(launcher: launcher);
        // One answered call first, so a second refund would have a call to take back and could not hide.
        var id = (await Consult(service, "the parser returns 3 where 4 is expected")).GetProperty("consultationId").GetString()!;
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", "codex: something went wrong");
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "3");
        launcher.BeforeConsultant = blocker.Apply;

        await Consult(service, "and the lock?", id);
        blocker.Release();

        GivenBack().Should().Be(1, "one failed call, one refund — whatever happened to the record afterwards");
    }
}
